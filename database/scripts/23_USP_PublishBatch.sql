/*
===============================================================================
Purpose:
    Publishes a new collective-buying batch along with its closed packages in a
    single atomic transaction after validating producer, base product, and
    delivery point eligibility.

Author:
    Tequio Backend Team

Parameters:
    @producerId      : Unique identifier of the verified producer owning the
                       batch.
    @productId       : Unique identifier of the active base product.
    @deliveryPointId : Unique identifier of the active delivery point.
    @name            : Display name of the batch.
    @description     : Full description of the batch.
    @minimumGoal     : Minimum unit goal required to confirm the batch (>= 1).
    @deadline        : UTC closing deadline strictly in the future.
    @packages        : JSON array of closed packages (name, content, price,
                       quantity).

Business Rules Applied:
    - Requires a future UTC deadline, positive package prices and quantities,
      and total package inventory greater than or equal to @minimumGoal.
    - Acquires pessimistic locks (UPDLOCK, HOLDLOCK) on dbo.[User],
      dbo.BaseProduct, and dbo.DeliveryPoint to guarantee a verified producer
      (RoleId = 2, IsVerified = 1), an active owned product, and an active
      delivery point during publication.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

CREATE OR ALTER PROCEDURE dbo.USP_PublishBatch
    @producerId INT,
    @productId INT,
    @deliveryPointId INT,
    @name NVARCHAR(150),
    @description NVARCHAR(MAX),
    @minimumGoal INT,
    @deadline DATETIME,
    @packages NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @packages IS NULL
        OR ISJSON(@packages, ARRAY) <> 1
        OR COALESCE(TRIM(@name), N'') = N''
        OR COALESCE(TRIM(@description), N'') = N''
        OR @minimumGoal IS NULL
        OR @minimumGoal < 1
        OR @deadline IS NULL
        OR @deadline <= GETUTCDATE()
    BEGIN
        THROW 50201, N'Completa los datos, la meta y la fecha del lote.', 1;
    END;

    DECLARE @items TABLE (
        Name NVARCHAR(150),
        Content NVARCHAR(MAX),
        Price DECIMAL(18, 2),
        Quantity INT
    );

    INSERT INTO @items (
        Name,
        Content,
        Price,
        Quantity
    )
    SELECT
        TRIM(Name),
        TRIM(Content),
        TRY_CONVERT(DECIMAL(18, 2), Price),
        TRY_CONVERT(INT, Quantity)
    FROM OPENJSON(@packages)
    WITH (
        Name NVARCHAR(150) '$.name',
        Content NVARCHAR(MAX) '$.content',
        Price NVARCHAR(50) '$.price',
        Quantity NVARCHAR(50) '$.quantity'
    );

    IF NOT EXISTS (
        SELECT 1
        FROM @items
    )
        OR EXISTS (
            SELECT 1
            FROM @items
            WHERE COALESCE(Name, N'') = N''
                OR COALESCE(Content, N'') = N''
                OR Price IS NULL
                OR Price <= 0
                OR Quantity IS NULL
                OR Quantity <= 0
        )
        OR (
            SELECT SUM(CONVERT(BIGINT, Quantity))
            FROM @items
        ) < @minimumGoal
    BEGIN
        THROW 50201, N'Agrega paquetes cerrados válidos y comprueba el inventario de la meta.', 1;
    END;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.[User] WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @producerId
                AND RoleId = 2
                AND IsVerified = 1
        )
        BEGIN
            THROW 50202, N'Necesitas una cuenta de productor verificada.', 1;
        END;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.BaseProduct WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @productId
                AND ProducerId = @producerId
                AND IsActive = 1
        )
        BEGIN
            THROW 50202, N'El producto debe estar activo y pertenecer a tu cuenta.', 1;
        END;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.DeliveryPoint WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @deliveryPointId
                AND IsActive = 1
        )
        BEGIN
            THROW 50203, N'Selecciona un punto de entrega activo.', 1;
        END;

        INSERT INTO dbo.Batch (
            BaseProductId,
            ProducerId,
            DeliveryPointId,
            BatchName,
            Description,
            MinimumGoal,
            Deadline,
            Status
        )
        VALUES (
            @productId,
            @producerId,
            @deliveryPointId,
            TRIM(@name),
            TRIM(@description),
            @minimumGoal,
            @deadline,
            N'Active'
        );

        DECLARE @batchId INT = SCOPE_IDENTITY();

        INSERT INTO dbo.Package (
            BatchId,
            PackageName,
            Content,
            Price,
            AvailableQuantity
        )
        SELECT
            @batchId,
            Name,
            Content,
            Price,
            Quantity
        FROM @items;

        COMMIT TRANSACTION;

        SELECT @batchId AS BatchId;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0
        BEGIN
            ROLLBACK TRANSACTION;
        END;

        THROW;
    END CATCH;
END;
GO