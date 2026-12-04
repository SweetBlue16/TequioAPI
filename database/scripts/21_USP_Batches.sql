SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

CREATE OR ALTER PROCEDURE dbo.USP_CreateBatch
    @producerId INT,
    @baseProductId INT,
    @deliveryPointId INT,
    @batchName NVARCHAR(150),
    @description NVARCHAR(MAX),
    @minimumGoal INT,
    @deadline DATETIME,
    @packages NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @normalizedBatchName NVARCHAR(150) = LTRIM(RTRIM(COALESCE(@batchName, N'')));
    DECLARE @normalizedDescription NVARCHAR(MAX) = LTRIM(RTRIM(COALESCE(@description, N'')));
    DECLARE @initialTranCount INT = @@TRANCOUNT;

    IF @normalizedBatchName = N''
        OR @normalizedDescription = N''
        OR @minimumGoal IS NULL
        OR @minimumGoal < 1
    BEGIN
        THROW 50201, N'Completa el nombre, la descripción y una meta mínima válida para el lote.', 1;
    END;

    IF @deadline IS NULL
        OR @deadline <= @nowUtc
    BEGIN
        THROW 50201, N'La fecha límite del lote debe ser posterior a la fecha actual.', 1;
    END;

    IF @packages IS NULL
        OR ISJSON(@packages, ARRAY) <> 1
    BEGIN
        THROW 50201, N'Debes incluir al menos un paquete cerrado válido para publicar el lote.', 1;
    END;

    DECLARE @parsedPackages TABLE (
        PackageName NVARCHAR(150),
        Content NVARCHAR(MAX),
        Price DECIMAL(18, 2),
        AvailableQuantity INT
    );

    INSERT INTO @parsedPackages (
        PackageName,
        Content,
        Price,
        AvailableQuantity
    )
    SELECT
        LTRIM(RTRIM(COALESCE(PackageName, LegacyName, N''))),
        LTRIM(RTRIM(COALESCE(Content, N''))),
        TRY_CONVERT(DECIMAL(18, 2), Price),
        TRY_CONVERT(INT, COALESCE(AvailableQuantity, LegacyQuantity))
    FROM OPENJSON(@packages)
    WITH (
        PackageName NVARCHAR(150) N'$.packageName',
        LegacyName NVARCHAR(150) N'$.name',
        Content NVARCHAR(MAX) N'$.content',
        Price NVARCHAR(50) N'$.price',
        AvailableQuantity NVARCHAR(50) N'$.availableQuantity',
        LegacyQuantity NVARCHAR(50) N'$.quantity'
    );

    IF NOT EXISTS (
        SELECT 1
        FROM @parsedPackages
    )
    BEGIN
        THROW 50201, N'El lote debe incluir al menos un paquete cerrado válido.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM @parsedPackages
        WHERE PackageName = N''
            OR Content = N''
            OR Price IS NULL
            OR Price <= 0
            OR AvailableQuantity IS NULL
            OR AvailableQuantity <= 0
    )
    BEGIN
        THROW 50201, N'Todos los paquetes deben tener nombre, contenido, precio mayor a cero y cantidad disponible mayor a cero.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM @parsedPackages
        GROUP BY UPPER(PackageName) COLLATE Latin1_General_100_CI_AI
        HAVING COUNT(*) > 1
    )
    BEGIN
        THROW 50201, N'Cada paquete del lote debe tener un nombre diferente.', 1;
    END;

    IF (
        SELECT SUM(CONVERT(BIGINT, AvailableQuantity))
        FROM @parsedPackages
    ) < @minimumGoal
    BEGIN
        THROW 50201, N'El inventario total de los paquetes no alcanza para cubrir la meta mínima del lote.', 1;
    END;

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION USP_CreateBatch_Save;
        END;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.[User] WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @producerId
                AND RoleId = 2
                AND IsVerified = 1
        )
        BEGIN
            THROW 50202, N'Necesitas una cuenta de productor verificada para publicar lotes.', 1;
        END;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.BaseProduct WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @baseProductId
                AND ProducerId = @producerId
                AND IsActive = 1
        )
        BEGIN
            THROW 50202, N'El producto base debe estar activo y pertenecer a tu cuenta.', 1;
        END;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.DeliveryPoint WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @deliveryPointId
                AND IsActive = 1
        )
        BEGIN
            THROW 50203, N'El punto de entrega seleccionado no existe o no está activo.', 1;
        END;

        INSERT INTO dbo.Batch (
            BaseProductId,
            ProducerId,
            DeliveryPointId,
            BatchName,
            Description,
            MinimumGoal,
            Deadline,
            Status,
            PublicationDate
        )
        VALUES (
            @baseProductId,
            @producerId,
            @deliveryPointId,
            @normalizedBatchName,
            @normalizedDescription,
            @minimumGoal,
            @deadline,
            N'Active',
            @nowUtc
        );

        DECLARE @batchId INT = CONVERT(INT, SCOPE_IDENTITY());

        INSERT INTO dbo.Package (
            BatchId,
            PackageName,
            Content,
            Price,
            AvailableQuantity
        )
        SELECT
            @batchId,
            PackageName,
            Content,
            Price,
            AvailableQuantity
        FROM @parsedPackages;

        IF @initialTranCount = 0
        BEGIN
            COMMIT TRANSACTION;
        END;

        SELECT @batchId AS BatchId;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1
        BEGIN
            ROLLBACK TRANSACTION;
        END
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @initialTranCount = 0
            BEGIN
                ROLLBACK TRANSACTION;
            END
            ELSE
            BEGIN
                ROLLBACK TRANSACTION USP_CreateBatch_Save;
            END;
        END;

        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.USP_GetActiveBatches
    @categoryId INT = NULL,
    @search NVARCHAR(150) = NULL,
    @deliveryPointId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @normalizedSearch NVARCHAR(150) = NULLIF(LTRIM(RTRIM(@search)), N'');

    SELECT
        b.Id AS BatchId,
        b.BatchName,
        b.Description,
        b.MinimumGoal,
        ISNULL(sold.SoldQuantity, 0) AS SoldQuantity,
        CAST(
            CASE
                WHEN b.MinimumGoal IS NULL OR b.MinimumGoal <= 0 THEN 0.00
                ELSE ROUND(
                    (CAST(ISNULL(sold.SoldQuantity, 0) AS DECIMAL(18, 2)) * 100.00)
                    / NULLIF(CAST(b.MinimumGoal AS DECIMAL(18, 2)), 0.00),
                    2
                )
            END
            AS DECIMAL(10, 2)
        ) AS GoalPercentage,
        ISNULL(pkg.TotalAvailableQuantity, 0) AS TotalAvailableQuantity,
        ISNULL(pkg.PackageCount, 0) AS PackageCount,
        pkg.MinPackagePrice,
        b.Deadline,
        b.Status,
        b.PublicationDate,
        bp.Id AS BaseProductId,
        bp.Name AS BaseProductName,
        bp.ShortDescription AS BaseProductShortDescription,
        bp.ImageUrl AS BaseProductImageUrl,
        bp.MeasurementUnit,
        pc.Id AS CategoryId,
        pc.Name AS CategoryName,
        u.Id AS ProducerId,
        LTRIM(RTRIM(CONCAT(u.FirstName, N' ', u.PaternalLastName, N' ', COALESCE(u.MaternalLastName, N'')))) AS ProducerName,
        dp.Id AS DeliveryPointId,
        dp.Name AS DeliveryPointName,
        dp.City AS DeliveryPointCity,
        dp.Neighborhood AS DeliveryPointNeighborhood
    FROM dbo.Batch AS b
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.ProductCategory AS pc
        ON pc.Id = bp.CategoryId
    INNER JOIN dbo.[User] AS u
        ON u.Id = b.ProducerId
    INNER JOIN dbo.DeliveryPoint AS dp
        ON dp.Id = b.DeliveryPointId
    OUTER APPLY (
        SELECT
            SUM(p.AvailableQuantity) AS TotalAvailableQuantity,
            COUNT(p.Id) AS PackageCount,
            MIN(p.Price) AS MinPackagePrice
        FROM dbo.Package AS p
        WHERE p.BatchId = b.Id
    ) AS pkg
    OUTER APPLY (
        SELECT
            SUM(od.Quantity) AS SoldQuantity
        FROM dbo.[Order] AS o
        INNER JOIN dbo.OrderDetail AS od
            ON od.OrderId = o.Id
        WHERE o.BatchId = b.Id
            AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
                N'PAID',
                N'PAGADO',
                N'COMPLETED',
                N'COMPLETADO',
                N'CONFIRMED',
                N'CONFIRMADO'
            )
    ) AS sold
    WHERE b.Status = N'Active'
        AND b.Deadline > @nowUtc
        AND bp.IsActive = 1
        AND dp.IsActive = 1
        AND (
            @categoryId IS NULL
            OR bp.CategoryId = @categoryId
            OR pc.ParentCategoryId = @categoryId
        )
        AND (
            @deliveryPointId IS NULL
            OR b.DeliveryPointId = @deliveryPointId
        )
        AND (
            @normalizedSearch IS NULL
            OR b.BatchName LIKE N'%' + @normalizedSearch + N'%'
            OR b.Description LIKE N'%' + @normalizedSearch + N'%'
            OR bp.Name LIKE N'%' + @normalizedSearch + N'%'
            OR bp.ShortDescription LIKE N'%' + @normalizedSearch + N'%'
        )
    ORDER BY
        b.Deadline ASC,
        b.PublicationDate DESC
    OPTION (RECOMPILE);
END;
GO

CREATE OR ALTER PROCEDURE dbo.USP_GetBatchesByProducer
    @producerId INT,
    @pageIndex INT,
    @pageSize INT,
    @totalCount INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    -- Validate pagination parameters
    IF @pageIndex < 0
    BEGIN
        ;THROW 50213, N'Validation Error: Page index cannot be negative.', 1;
    END

    IF @pageSize <= 0
    BEGIN
        ;THROW 50214, N'Validation Error: Page size must be greater than zero.', 1;
    END

    IF @pageSize > 100
    BEGIN
        ;THROW 50215, N'Validation Error: Page size cannot exceed 100 batches.', 1;
    END

    -- 1. Count total batches for the producer
    SELECT
        @totalCount = COUNT(b.Id)
    FROM dbo.Batch AS b
    WHERE b.ProducerId = @producerId;

    -- 2. Paginated query to retrieve batches for the producer
    SELECT
        b.Id AS BatchId,
        b.BatchName,
        b.Description,
        b.MinimumGoal,
        ISNULL(sold.SoldQuantity, 0) AS SoldQuantity,
        CAST(
            CASE
                WHEN b.MinimumGoal IS NULL OR b.MinimumGoal <= 0 THEN 0.00
                ELSE ROUND(
                    (CAST(ISNULL(sold.SoldQuantity, 0) AS DECIMAL(18, 2)) * 100.00)
                    / NULLIF(CAST(b.MinimumGoal AS DECIMAL(18, 2)), 0.00),
                    2
                )
            END
            AS DECIMAL(10, 2)
        ) AS GoalPercentage,
        ISNULL(pkg.TotalAvailableQuantity, 0) AS TotalAvailableQuantity,
        ISNULL(pkg.PackageCount, 0) AS PackageCount,
        pkg.MinPackagePrice,
        b.Deadline,
        b.Status,
        b.PublicationDate,
        bp.Id AS BaseProductId,
        bp.Name AS BaseProductName,
        bp.ImageUrl AS BaseProductImageUrl,
        bp.MeasurementUnit,
        dp.Id AS DeliveryPointId,
        dp.Name AS DeliveryPointName,
        dp.City AS DeliveryPointCity,
        dp.Neighborhood AS DeliveryPointNeighborhood
    FROM dbo.Batch AS b
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.DeliveryPoint AS dp
        ON dp.Id = b.DeliveryPointId
    OUTER APPLY (
        SELECT
            SUM(p.AvailableQuantity) AS TotalAvailableQuantity,
            COUNT(p.Id) AS PackageCount,
            MIN(p.Price) AS MinPackagePrice
        FROM dbo.Package AS p
        WHERE p.BatchId = b.Id
    ) AS pkg
    OUTER APPLY (
        SELECT
            SUM(od.Quantity) AS SoldQuantity
        FROM dbo.[Order] AS o
        INNER JOIN dbo.OrderDetail AS od
            ON od.OrderId = o.Id
        WHERE o.BatchId = b.Id
            AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
                N'PAID',
                N'PAGADO',
                N'COMPLETED',
                N'COMPLETADO',
                N'CONFIRMED',
                N'CONFIRMADO'
            )
    ) AS sold
    WHERE b.ProducerId = @producerId
    ORDER BY
        b.PublicationDate DESC,
        b.Id DESC
    OFFSET (@pageIndex * @pageSize) ROWS
    FETCH NEXT @pageSize ROWS ONLY
    OPTION (RECOMPILE);
END;
GO

CREATE OR ALTER PROCEDURE dbo.USP_GetBatchById
    @batchId INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();

    IF @batchId IS NULL
        OR @batchId <= 0
    BEGIN
        THROW 50210, N'El identificador del lote no es válido.', 1;
    END;

    IF NOT EXISTS (
        SELECT 1
        FROM dbo.Batch AS b
        WHERE b.Id = @batchId
    )
    BEGIN
        THROW 50211, N'El lote solicitado no existe o ya no está disponible.', 1;
    END;

    SELECT
        b.Id AS BatchId,
        b.BatchName,
        b.Description,
        b.MinimumGoal,
        ISNULL(sold.SoldQuantity, 0) AS SoldQuantity,
        CAST(
            CASE
                WHEN b.MinimumGoal IS NULL OR b.MinimumGoal <= 0 THEN 0.00
                ELSE ROUND(
                    (CAST(ISNULL(sold.SoldQuantity, 0) AS DECIMAL(18, 2)) * 100.00)
                    / NULLIF(CAST(b.MinimumGoal AS DECIMAL(18, 2)), 0.00),
                    2
                )
            END
            AS DECIMAL(10, 2)
        ) AS GoalPercentage,
        ISNULL(pkg.TotalAvailableQuantity, 0) AS TotalAvailableQuantity,
        b.Deadline,
        b.Status,
        b.PublicationDate,
        bp.Id AS BaseProductId,
        bp.Name AS BaseProductName,
        bp.ShortDescription AS BaseProductShortDescription,
        bp.ImageUrl AS BaseProductImageUrl,
        bp.MeasurementUnit,
        pc.Id AS CategoryId,
        pc.Name AS CategoryName,
        u.Id AS ProducerId,
        LTRIM(RTRIM(CONCAT(u.FirstName, N' ', u.PaternalLastName, N' ', COALESCE(u.MaternalLastName, N'')))) AS ProducerName,
        u.Locality AS ProducerLocality,
        dp.Id AS DeliveryPointId,
        dp.Name AS DeliveryPointName,
        dp.Street AS DeliveryPointStreet,
        dp.Number AS DeliveryPointNumber,
        dp.Neighborhood AS DeliveryPointNeighborhood,
        dp.City AS DeliveryPointCity,
        dp.ZipCode AS DeliveryPointZipCode,
        dp.[References] AS DeliveryPointReferences,
        dp.BusinessHours AS DeliveryPointBusinessHours,
        dp.Latitude AS DeliveryPointLatitude,
        dp.Longitude AS DeliveryPointLongitude
    FROM dbo.Batch AS b
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.ProductCategory AS pc
        ON pc.Id = bp.CategoryId
    INNER JOIN dbo.[User] AS u
        ON u.Id = b.ProducerId
    INNER JOIN dbo.DeliveryPoint AS dp
        ON dp.Id = b.DeliveryPointId
    OUTER APPLY (
        SELECT
            SUM(p.AvailableQuantity) AS TotalAvailableQuantity
        FROM dbo.Package AS p
        WHERE p.BatchId = b.Id
    ) AS pkg
    OUTER APPLY (
        SELECT
            SUM(od.Quantity) AS SoldQuantity
        FROM dbo.[Order] AS o
        INNER JOIN dbo.OrderDetail AS od
            ON od.OrderId = o.Id
        WHERE o.BatchId = b.Id
            AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
                N'PAID',
                N'PAGADO',
                N'COMPLETED',
                N'COMPLETADO',
                N'CONFIRMED',
                N'CONFIRMADO'
            )
    ) AS sold
    WHERE b.Id = @batchId;

    SELECT
        p.Id AS PackageId,
        p.BatchId,
        p.PackageName,
        p.Content,
        p.Price,
        p.AvailableQuantity
    FROM dbo.Package AS p
    WHERE p.BatchId = @batchId
    ORDER BY
        p.Price ASC,
        p.Id ASC;
END;
GO

CREATE OR ALTER PROCEDURE dbo.USP_UpdateBatch
    @batchId INT,
    @producerId INT,
    @baseProductId INT,
    @deliveryPointId INT,
    @batchName NVARCHAR(150),
    @description NVARCHAR(MAX),
    @minimumGoal INT,
    @deadline DATETIME,
    @packages NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @normalizedBatchName NVARCHAR(150) = LTRIM(RTRIM(COALESCE(@batchName, N'')));
    DECLARE @normalizedDescription NVARCHAR(MAX) = LTRIM(RTRIM(COALESCE(@description, N'')));
    DECLARE @initialTranCount INT = @@TRANCOUNT;

    -- 1. Basic parameter and campaign validations 
    IF @batchId IS NULL OR @batchId <= 0
    BEGIN
        ;THROW 50210, N'El identificador del lote no es válido.', 1;
    END;

    IF LEN(@normalizedBatchName) < 3
        OR LEN(@normalizedBatchName) > 150
        OR @normalizedDescription = N''
        OR @minimumGoal IS NULL
        OR @minimumGoal < 1
    BEGIN
        ;THROW 50201, N'El nombre (3 a 150 caracteres), la descripción y la meta mínima (>= 1) son obligatorios.', 1;
    END;

    IF @deadline IS NULL OR @deadline <= @nowUtc
    BEGIN
        ;THROW 50201, N'La fecha límite del lote debe ser posterior a la fecha actual.', 1;
    END;

    IF @packages IS NULL OR ISJSON(@packages, ARRAY) <> 1
    BEGIN
        ;THROW 50201, N'Debes incluir un arreglo JSON válido con al menos un paquete.', 1;
    END;

    -- 2. Parsing and structural validation of packages
    DECLARE @parsedPackages TABLE (
        RowNum INT IDENTITY(1, 1) PRIMARY KEY,
        PackageIdRaw NVARCHAR(50) NULL,
        PackageId INT NULL,
        PackageName NVARCHAR(150) NOT NULL,
        Content NVARCHAR(MAX) NOT NULL,
        Price DECIMAL(18, 2) NULL,
        AvailableQuantity INT NULL
    );

    INSERT INTO @parsedPackages (
        PackageIdRaw,
        PackageId,
        PackageName,
        Content,
        Price,
        AvailableQuantity
    )
    SELECT
        NULLIF(LTRIM(RTRIM(PackageIdRaw)), N''),
        TRY_CONVERT(INT, NULLIF(LTRIM(RTRIM(PackageIdRaw)), N'')),
        LTRIM(RTRIM(COALESCE(PackageName, N''))),
        LTRIM(RTRIM(COALESCE(Content, N''))),
        TRY_CONVERT(DECIMAL(18, 2), Price),
        TRY_CONVERT(INT, AvailableQuantity)
    FROM OPENJSON(@packages)
    WITH (
        PackageIdRaw NVARCHAR(50) N'$.packageId',
        PackageName NVARCHAR(150) N'$.packageName',
        Content NVARCHAR(MAX) N'$.content',
        Price NVARCHAR(50) N'$.price',
        AvailableQuantity NVARCHAR(50) N'$.availableQuantity'
    );

    IF NOT EXISTS (SELECT 1 FROM @parsedPackages)
    BEGIN
        ;THROW 50201, N'El lote debe incluir al menos un paquete cerrado válido.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM @parsedPackages
        WHERE (PackageIdRaw IS NOT NULL AND (PackageId IS NULL OR PackageId <= 0))
    )
    BEGIN
        ;THROW 50221, N'Uno o más identificadores de paquete no son válidos.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM @parsedPackages
        WHERE PackageId IS NOT NULL
        GROUP BY PackageId
        HAVING COUNT(*) > 1
    )
    BEGIN
        ;THROW 50221, N'No se permiten identificadores de paquete duplicados en la solicitud.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM @parsedPackages
        WHERE PackageName = N''
            OR Content = N''
            OR Price IS NULL
            OR Price <= 0
            OR AvailableQuantity IS NULL
            OR AvailableQuantity < 0
    )
    BEGIN
        ;THROW 50201, N'Todos los paquetes deben tener nombre, contenido, precio mayor a cero y cantidad disponible mayor o igual a cero.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM @parsedPackages
        GROUP BY UPPER(PackageName) COLLATE Latin1_General_100_CI_AI
        HAVING COUNT(*) > 1
    )
    BEGIN
        ;THROW 50201, N'Cada paquete del lote debe tener un nombre diferente.', 1;
    END;

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION USP_UpdateBatch_Save;
        END;

        -- 3. Block the batch and validate ownership, status, and deadline
        DECLARE @currentBaseProductId INT;
        DECLARE @currentDeliveryPointId INT;
        DECLARE @currentStatus NVARCHAR(50);
        DECLARE @currentDeadline DATETIME;

        SELECT
            @currentBaseProductId = b.BaseProductId,
            @currentDeliveryPointId = b.DeliveryPointId,
            @currentStatus = b.Status,
            @currentDeadline = b.Deadline
        FROM dbo.Batch AS b WITH (UPDLOCK, HOLDLOCK)
        WHERE b.Id = @batchId
            AND b.ProducerId = @producerId;

        IF @currentStatus IS NULL
        BEGIN
            ;THROW 50216, N'El lote no existe o no pertenece al productor especificado.', 1;
        END;

        IF @currentStatus <> N'Active' OR @currentDeadline <= @nowUtc
        BEGIN
            ;THROW 50219, N'Solo se pueden editar lotes activos cuya fecha límite aún no haya vencido.', 1;
        END;

        -- 4. Verify that all provided packageIds belong to the batch
        IF EXISTS (
            SELECT 1
            FROM @parsedPackages AS pp
            WHERE pp.PackageId IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1
                    FROM dbo.Package AS p WITH (UPDLOCK, HOLDLOCK)
                    WHERE p.Id = pp.PackageId
                        AND p.BatchId = @batchId
                )
        )
        BEGIN
            ;THROW 50221, N'Uno o más paquetes indicados no pertenecen al lote.', 1;
        END;

        -- 5. Verify if the batch has active orders/reservations (not cancelled/failed)
        DECLARE @hasActiveOrders BIT = 0;
        DECLARE @totalSoldOrReservedQuantity BIGINT = 0;

        IF EXISTS (
            SELECT 1
            FROM dbo.[Order] AS o WITH (UPDLOCK, HOLDLOCK)
            WHERE o.BatchId = @batchId
                AND UPPER(LTRIM(RTRIM(COALESCE(o.PaymentStatus, N'')))) NOT IN (
                    N'CANCELLED',
                    N'CANCELED',
                    N'CANCELADO',
                    N'FAILED',
                    N'FALLIDO'
                )
        )
        BEGIN
            SET @hasActiveOrders = 1;

            SELECT
                @totalSoldOrReservedQuantity = ISNULL(SUM(CONVERT(BIGINT, od.Quantity)), 0)
            FROM dbo.[Order] AS o
            INNER JOIN dbo.OrderDetail AS od
                ON od.OrderId = o.Id
            WHERE o.BatchId = @batchId
                AND UPPER(LTRIM(RTRIM(COALESCE(o.PaymentStatus, N'')))) NOT IN (
                    N'CANCELLED',
                    N'CANCELED',
                    N'CANCELADO',
                    N'FAILED',
                    N'FALLIDO'
                );
        END;

        -- 6. Validate base product and delivery point according to existing orders
        IF @hasActiveOrders = 1
        BEGIN
            IF @baseProductId <> @currentBaseProductId
                OR @deliveryPointId <> @currentDeliveryPointId
            BEGIN
                ;THROW 50220, N'No se puede cambiar el producto base ni el punto de entrega porque el lote ya tiene pedidos registrados.', 1;
            END;
        END
        ELSE
        BEGIN
            IF NOT EXISTS (
                SELECT 1
                FROM dbo.BaseProduct WITH (UPDLOCK, HOLDLOCK)
                WHERE Id = @baseProductId
                    AND ProducerId = @producerId
                    AND IsActive = 1
            )
            BEGIN
                ;THROW 50202, N'El producto base debe estar activo y pertenecer a tu cuenta.', 1;
            END;

            IF NOT EXISTS (
                SELECT 1
                FROM dbo.DeliveryPoint WITH (UPDLOCK, HOLDLOCK)
                WHERE Id = @deliveryPointId
                    AND IsActive = 1
            )
            BEGIN
                ;THROW 50203, N'El punto de entrega seleccionado no existe o no está activo.', 1;
            END;
        END;

        -- 7. Protect referenced packages in dbo.OrderDetail 
        -- 7a. Do not allow packages with existing order details to be deleted 
        IF EXISTS (
            SELECT 1
            FROM dbo.Package AS p WITH (UPDLOCK, HOLDLOCK)
            WHERE p.BatchId = @batchId
                AND NOT EXISTS (
                    SELECT 1
                    FROM @parsedPackages AS pp
                    WHERE pp.PackageId = p.Id
                )
                AND EXISTS (
                    SELECT 1
                    FROM dbo.OrderDetail AS od
                    WHERE od.PackageId = p.Id
                )
        )
        BEGIN
            ;THROW 50222, N'No se puede eliminar un paquete que ya tiene pedidos asociados.', 1;
        END;

        -- 7b. For packages with active orders: do not modify Price or reduce AvailableQuantity
        IF @hasActiveOrders = 1
        BEGIN
            IF EXISTS (
                SELECT 1
                FROM @parsedPackages AS pp
                INNER JOIN dbo.Package AS p
                    ON p.Id = pp.PackageId
                    AND p.BatchId = @batchId
                WHERE EXISTS (
                    SELECT 1
                    FROM dbo.OrderDetail AS od
                    INNER JOIN dbo.[Order] AS o
                        ON o.Id = od.OrderId
                    WHERE od.PackageId = p.Id
                        AND UPPER(LTRIM(RTRIM(COALESCE(o.PaymentStatus, N'')))) NOT IN (
                            N'CANCELLED',
                            N'CANCELED',
                            N'CANCELADO',
                            N'FAILED',
                            N'FALLIDO'
                        )
                )
                AND (
                    pp.Price <> p.Price
                    OR pp.AvailableQuantity < p.AvailableQuantity
                )
            )
            BEGIN
                ;THROW 50222, N'En paquetes con pedidos asociados no se permite cambiar el precio ni reducir el inventario disponible.', 1;
            END;
        END;

        -- 8. Validate minimum goal and remaining inventory (at least 1 reamining unit or sold)
        DECLARE @totalNewAvailableQuantity BIGINT = (
            SELECT ISNULL(SUM(CONVERT(BIGINT, AvailableQuantity)), 0)
            FROM @parsedPackages
        );

        IF (@totalNewAvailableQuantity + @totalSoldOrReservedQuantity) < 1
            OR @minimumGoal > (@totalNewAvailableQuantity + @totalSoldOrReservedQuantity)
        BEGIN
            ;THROW 50223, N'El inventario disponible más las unidades ya vendidas/apartadas debe ser al menos 1 y cubrir la meta mínima del lote.', 1;
        END;

        -- 9. Update batch
        UPDATE dbo.Batch
        SET
            BaseProductId = @baseProductId,
            DeliveryPointId = @deliveryPointId,
            BatchName = @normalizedBatchName,
            Description = @normalizedDescription,
            MinimumGoal = @minimumGoal,
            Deadline = @deadline
        WHERE Id = @batchId;

        -- 10. Synch packages (DELETE -> temporary rename -> UPDATE -> INSERT)
        DELETE p
        FROM dbo.Package AS p
        WHERE p.BatchId = @batchId
            AND NOT EXISTS (
                SELECT 1
                FROM @parsedPackages AS pp
                WHERE pp.PackageId = p.Id
            );

        -- Prevent transitional collision on UX_Package_BatchId_NormalizedPackageName while updating package names to new values
        UPDATE p
        SET
            p.PackageName = CONCAT(N'__tmp_', CAST(p.Id AS NVARCHAR(20)), N'_', CONVERT(NVARCHAR(36), NEWID()))
        FROM dbo.Package AS p
        INNER JOIN @parsedPackages AS pp
            ON pp.PackageId = p.Id
        WHERE p.BatchId = @batchId
            AND UPPER(LTRIM(RTRIM(p.PackageName))) COLLATE Latin1_General_100_CI_AI
                <> UPPER(pp.PackageName) COLLATE Latin1_General_100_CI_AI;

        UPDATE p
        SET
            p.PackageName = pp.PackageName,
            p.Content = pp.Content,
            p.Price = pp.Price,
            p.AvailableQuantity = pp.AvailableQuantity
        FROM dbo.Package AS p
        INNER JOIN @parsedPackages AS pp
            ON pp.PackageId = p.Id
        WHERE p.BatchId = @batchId;

        INSERT INTO dbo.Package (
            BatchId,
            PackageName,
            Content,
            Price,
            AvailableQuantity
        )
        SELECT
            @batchId,
            pp.PackageName,
            pp.Content,
            pp.Price,
            pp.AvailableQuantity
        FROM @parsedPackages AS pp
        WHERE pp.PackageId IS NULL;

        IF @initialTranCount = 0
        BEGIN
            COMMIT TRANSACTION;
        END;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1
        BEGIN
            ROLLBACK TRANSACTION;
        END
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @initialTranCount = 0
            BEGIN
                ROLLBACK TRANSACTION;
            END
            ELSE
            BEGIN
                ROLLBACK TRANSACTION USP_UpdateBatch_Save;
            END;
        END;

        THROW;
    END CATCH;

    -- 11. Return updated batch details (2 result sets for BatchDetailResponseDto)
    EXEC dbo.USP_GetBatchById @batchId = @batchId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.USP_EvaluateBatchClosing
    @batchId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @initialTranCount INT = @@TRANCOUNT;

    IF @batchId IS NOT NULL
        AND @batchId <= 0
    BEGIN
        THROW 50212, N'El identificador del lote para evaluar cierre no es válido.', 1;
    END;

    DECLARE @lockedBatches TABLE (
        BatchId INT PRIMARY KEY,
        BatchName NVARCHAR(150),
        MinimumGoal INT,
        Deadline DATETIME,
        CurrentStatus NVARCHAR(50)
    );

    DECLARE @closingDecisions TABLE (
        BatchId INT PRIMARY KEY,
        BatchName NVARCHAR(150),
        PreviousStatus NVARCHAR(50),
        NewStatus NVARCHAR(50),
        MinimumGoal INT,
        SoldQuantity INT,
        TotalAvailableQuantity INT
    );

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION USP_EvaluateBatchClosing_Save;
        END;

        IF @batchId IS NOT NULL
            AND NOT EXISTS (
                SELECT 1
                FROM dbo.Batch WITH (UPDLOCK, HOLDLOCK)
                WHERE Id = @batchId
            )
        BEGIN
            THROW 50212, N'No se encontró el lote especificado para evaluar su cierre.', 1;
        END;

        INSERT INTO @lockedBatches (
            BatchId,
            BatchName,
            MinimumGoal,
            Deadline,
            CurrentStatus
        )
        SELECT
            b.Id,
            b.BatchName,
            b.MinimumGoal,
            b.Deadline,
            b.Status
        FROM dbo.Batch AS b WITH (UPDLOCK, HOLDLOCK)
        WHERE b.Status = N'Active'
            AND (
                @batchId IS NULL
                OR b.Id = @batchId
            );

        ;WITH PackageStock AS (
            SELECT
                lb.BatchId,
                ISNULL(SUM(p.AvailableQuantity), 0) AS TotalAvailableQuantity
            FROM @lockedBatches AS lb
            LEFT JOIN dbo.Package AS p WITH (UPDLOCK, HOLDLOCK)
                ON p.BatchId = lb.BatchId
            GROUP BY
                lb.BatchId
        ),
        PaidSales AS (
            SELECT
                lb.BatchId,
                ISNULL(SUM(od.Quantity), 0) AS SoldQuantity
            FROM @lockedBatches AS lb
            LEFT JOIN dbo.[Order] AS o WITH (UPDLOCK, HOLDLOCK)
                ON o.BatchId = lb.BatchId
                AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
                    N'PAID',
                    N'PAGADO',
                    N'COMPLETED',
                    N'COMPLETADO',
                    N'CONFIRMED',
                    N'CONFIRMADO'
                )
            LEFT JOIN dbo.OrderDetail AS od
                ON od.OrderId = o.Id
            GROUP BY
                lb.BatchId
        )
        INSERT INTO @closingDecisions (
            BatchId,
            BatchName,
            PreviousStatus,
            NewStatus,
            MinimumGoal,
            SoldQuantity,
            TotalAvailableQuantity
        )
        SELECT
            lb.BatchId,
            lb.BatchName,
            lb.CurrentStatus,
            CASE
                WHEN ps.SoldQuantity >= lb.MinimumGoal
                    AND (lb.Deadline <= @nowUtc OR st.TotalAvailableQuantity <= 0)
                    THEN N'Confirmed'
                WHEN lb.Deadline <= @nowUtc
                    AND ps.SoldQuantity < lb.MinimumGoal
                    THEN N'Cancelled'
                ELSE NULL
            END AS NewStatus,
            lb.MinimumGoal,
            ps.SoldQuantity,
            st.TotalAvailableQuantity
        FROM @lockedBatches AS lb
        INNER JOIN PackageStock AS st
            ON st.BatchId = lb.BatchId
        INNER JOIN PaidSales AS ps
            ON ps.BatchId = lb.BatchId;

        UPDATE b
        SET
            b.Status = cd.NewStatus
        FROM dbo.Batch AS b
        INNER JOIN @closingDecisions AS cd
            ON cd.BatchId = b.Id
        WHERE cd.NewStatus IS NOT NULL;

        IF @initialTranCount = 0
        BEGIN
            COMMIT TRANSACTION;
        END;

        SELECT
            cd.BatchId,
            cd.BatchName,
            cd.PreviousStatus,
            cd.NewStatus,
            cd.MinimumGoal,
            cd.SoldQuantity,
            cd.TotalAvailableQuantity,
            @nowUtc AS EvaluatedAtUtc
        FROM @closingDecisions AS cd
        WHERE cd.NewStatus IS NOT NULL
        ORDER BY
            cd.BatchId ASC;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1
        BEGIN
            ROLLBACK TRANSACTION;
        END
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @initialTranCount = 0
            BEGIN
                ROLLBACK TRANSACTION;
            END
            ELSE
            BEGIN
                ROLLBACK TRANSACTION USP_EvaluateBatchClosing_Save;
            END;
        END;

        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.USP_CancelBatch
    @batchId INT,
    @producerId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @error INT = 0;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @currentStatus NVARCHAR(50);

        SELECT
            @currentStatus = b.Status
        FROM dbo.Batch AS b WITH (UPDLOCK, HOLDLOCK)
        WHERE b.Id = @batchId
            AND b.ProducerId = @producerId;

        IF @currentStatus IS NULL
            SET @error = 50216;
        ELSE IF @currentStatus <> N'Active'
            SET @error = 50217;
        ELSE IF EXISTS (
            SELECT 1
            FROM dbo.[Order] AS o
            WHERE o.BatchId = @batchId
                AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
                    N'PAID',
                    N'PAGADO',
                    N'COMPLETED',
                    N'COMPLETADO',
                    N'CONFIRMED',
                    N'CONFIRMADO'
                )
        )
            SET @error = 50218;
        ELSE
        BEGIN
            UPDATE dbo.Batch
            SET Status = N'Cancelled'
            WHERE Id = @batchId;
        END;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH;

    IF @error = 50216
        THROW 50216, N'Batch not found or does not belong to the producer.', 1;

    IF @error = 50217
        THROW 50217, N'Only active batches can be cancelled.', 1;

    IF @error = 50218
        THROW 50218, N'Cannot cancel a batch that already has paid or confirmed orders.', 1;
END;
GO
