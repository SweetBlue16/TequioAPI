SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> 'TequioDB' OR NOT EXISTS (SELECT 1 FROM dbo.[User] WHERE Email='master@dashboard.invalid')
    THROW 51000, N'Se requiere la base efímera del runner de dashboards.', 1;
BEGIN TRANSACTION;
DECLARE @hash nvarchar(255) = (SELECT PasswordHash FROM dbo.[User] WHERE Email='master@dashboard.invalid');
INSERT dbo.[User](RoleId, Email, PasswordHash, FirstName, PaternalLastName, BirthDate, IsVerified)
SELECT roleId, email, @hash, N'Prueba', N'Dashboard', '19900101', 1
FROM (VALUES (2,'a@dashboard.invalid'),(2,'b@dashboard.invalid'),(1,'buyer@dashboard.invalid'),(3,'admin@dashboard.invalid')) AS fixture(roleId,email);

DECLARE @buyer int = (SELECT Id FROM dbo.[User] WHERE Email='buyer@dashboard.invalid');
DECLARE @points table (Id int);
INSERT @points EXEC dbo.USP_CreateDeliveryPoint @name=N'Punto de prueba',@street=N'Calle Uno',@number=N'1',
    @neighborhood=N'Centro',@zipCode=N'91000',@city=N'Xalapa',@businessHours=N'09–17',@latitude=19.53,@longitude=-96.92;
DECLARE @point int = (SELECT Id FROM @points);
DECLARE @results table (ProducerId int, BatchId int);
DECLARE @n int = 1;
WHILE @n <= 2
BEGIN
    DECLARE @producer int = (SELECT Id FROM dbo.[User] WHERE Email=IIF(@n=1,'a@dashboard.invalid','b@dashboard.invalid'));
    DECLARE @category int = (SELECT MIN(Id) FROM dbo.ProductCategory WHERE Id >= @n);
    INSERT dbo.BaseProduct(ProducerId,CategoryId,Name,ShortDescription,MeasurementUnit)
        VALUES(@producer,@category,CONCAT(N'Producto ',@n),N'Descripción de prueba',N'kg');
    DECLARE @product int=SCOPE_IDENTITY();
    INSERT dbo.Batch(BaseProductId,ProducerId,DeliveryPointId,BatchName,Description,MinimumGoal,PublicationDate,Deadline,Status)
        VALUES(@product,@producer,@point,CONCAT(N'Lote ',@n),N'Prueba',1,'20310601','20310618',N'Confirmed');
    DECLARE @batch int=SCOPE_IDENTITY(), @price decimal(18,2)=IIF(@n=1,10,25), @quantity int=@n+1;
    INSERT dbo.Package(BatchId,PackageName,Content,Price,AvailableQuantity) VALUES(@batch,N'Paquete',N'Un kilogramo',@price,3);
    DECLARE @package int=SCOPE_IDENTITY();
    INSERT dbo.[Order](BuyerId,BatchId,TransactionDate,TotalPaid,PaymentStatus,DeliveryStatus,DeliveryCode)
        VALUES(@buyer,@batch,'20310615',@quantity*@price,N'Paid',N'Pending',CONCAT('TEST',@n));
    DECLARE @order int=SCOPE_IDENTITY();
    INSERT dbo.OrderDetail(OrderId,PackageId,Quantity,UnitPrice) VALUES(@order,@package,@quantity,@price);
    INSERT @results VALUES(@producer,@batch);
    SET @n+=1;
END;
-- Two open catalog entries allow a genuine combined category and pickup filter.
DECLARE @secondPoint table(Id int);
INSERT @secondPoint EXEC dbo.USP_CreateDeliveryPoint @name=N'Punto alternativo',@street=N'Calle Dos',@number=N'2',
    @neighborhood=N'Centro',@zipCode=N'91000',@city=N'Xalapa',@businessHours=N'09–17',@latitude=19.54,@longitude=-96.93;
DECLARE @open table(Id int);
INSERT dbo.Batch(BaseProductId,ProducerId,DeliveryPointId,BatchName,Description,MinimumGoal,Deadline,Status)
OUTPUT inserted.Id INTO @open
SELECT b.BaseProductId,b.ProducerId,sites.Id,CONCAT(N'Sierra QA ',sites.Id),N'Catálogo',1,DATEADD(day,7,GETUTCDATE()),N'Active'
FROM dbo.Batch b CROSS JOIN (SELECT @point AS Id UNION ALL SELECT Id FROM @secondPoint) sites
WHERE b.Id=(SELECT MIN(BatchId) FROM @results);
INSERT dbo.Package(BatchId,PackageName,Content,Price,AvailableQuantity)
SELECT Id,N'Bolsa',N'Un kilo',10,5 FROM @open;
COMMIT;
SELECT ProducerId,BatchId FROM @results ORDER BY ProducerId;
