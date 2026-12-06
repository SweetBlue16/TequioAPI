/*
===============================================================================
Purpose:
    Creates an active collective-buying batch and its closed packages inside a
    nested-transaction-safe block (SAVE TRANSACTION), returning the generated
    BatchId.

Author:
    Tequio Backend Team

Parameters:
    @producerId      : Unique identifier of the verified producer.
    @baseProductId   : Unique identifier of the producer's active base product.
    @deliveryPointId : Unique identifier of the active delivery point.
    @batchName       : Display name of the batch (max 150 chars).
    @description     : Detailed description of the batch.
    @minimumGoal     : Minimum unit goal to confirm the batch (>= 1).
    @deadline        : UTC deadline strictly greater than current UTC time.
    @packages        : JSON array of packages (supports packageName/name,
                       content, price, and availableQuantity/quantity).

Business Rules Applied:
    - Enforces at least one valid package with positive price and quantity,
      unique package names per batch using COLLATE Latin1_General_100_CI_AI,
      and combined stock >= @minimumGoal.
    - Locks dbo.[User], dbo.BaseProduct, and dbo.DeliveryPoint with UPDLOCK,
      HOLDLOCK to ensure the producer is verified (RoleId = 2), the base
      product is active and owned by the producer, and the delivery point is
      active at insertion time.
    - Uses savepoint USP_CreateBatch_Save when invoked inside an ambient
      transaction so only local changes roll back on failure.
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