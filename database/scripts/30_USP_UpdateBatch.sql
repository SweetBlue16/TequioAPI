/*
===============================================================================
Purpose:
    Updates an active batch and synchronizes its closed packages (insert,
    update, delete) while protecting existing order commitments, then returns
    the refreshed batch detail via USP_GetBatchById.

Author:
    Tequio Backend Team

Parameters:
    @batchId         : Unique identifier of the batch to update.
    @producerId      : Unique identifier of the producer owning the batch.
    @baseProductId   : Target base product identifier.
    @deliveryPointId : Target delivery point identifier.
    @batchName       : Updated batch name (3 to 150 chars).
    @description     : Updated batch description.
    @minimumGoal     : Updated minimum unit goal (>= 1).
    @deadline        : Updated UTC deadline strictly in the future.
    @packages        : JSON array of target packages (optional packageId for
                       new items, packageName, content, price,
                       availableQuantity).

Business Rules Applied:
    - Locks batch, packages, and orders with UPDLOCK, HOLDLOCK to serialize
      edits against concurrent purchases; only active, non-expired batches
      owned by @producerId can be modified.
    - When active orders exist (not cancelled/failed), prohibits changing
      BaseProductId or DeliveryPointId, and forbids changing Price or reducing
      AvailableQuantity on packages linked to active orders.
    - Prevents deleting any package referenced in dbo.OrderDetail and requires
      remaining plus sold/reserved units to be at least 1 and cover MinimumGoal.
    - Temporarily renames modified packages to avoid transitional collisions on
      the unique index UX_Package_BatchId_NormalizedPackageName.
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

    IF @batchId IS NULL
        OR @batchId <= 0
    BEGIN
        THROW 50210, N'El identificador del lote no es válido.', 1;
    END;

    IF LEN(@normalizedBatchName) < 3
        OR LEN(@normalizedBatchName) > 150
        OR @normalizedDescription = N''
        OR @minimumGoal IS NULL
        OR @minimumGoal < 1
    BEGIN
        THROW 50201, N'El nombre (3 a 150 caracteres), la descripción y la meta mínima (>= 1) son obligatorios.', 1;
    END;

    IF @deadline IS NULL
        OR @deadline <= @nowUtc
    BEGIN
        THROW 50201, N'La fecha límite del lote debe ser posterior a la fecha actual.', 1;
    END;

    IF @packages IS NULL
        OR ISJSON(@packages, ARRAY) <> 1
    BEGIN
        THROW 50201, N'Debes incluir un arreglo JSON válido con al menos un paquete.', 1;
    END;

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
        WHERE PackageIdRaw IS NOT NULL
            AND (PackageId IS NULL OR PackageId <= 0)
    )
    BEGIN
        THROW 50221, N'Uno o más identificadores de paquete no son válidos.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM @parsedPackages
        WHERE PackageId IS NOT NULL
        GROUP BY PackageId
        HAVING COUNT(*) > 1
    )
    BEGIN
        THROW 50221, N'No se permiten identificadores de paquete duplicados en la solicitud.', 1;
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
        THROW 50201, N'Todos los paquetes deben tener nombre, contenido, precio mayor a cero y cantidad disponible mayor o igual a cero.', 1;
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

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION USP_UpdateBatch_Save;
        END;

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
            THROW 50216, N'El lote no existe o no pertenece al productor especificado.', 1;
        END;

        IF @currentStatus <> N'Active'
            OR @currentDeadline <= @nowUtc
        BEGIN
            THROW 50219, N'Solo se pueden editar lotes activos cuya fecha límite aún no haya vencido.', 1;
        END;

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
            THROW 50221, N'Uno o más paquetes indicados no pertenecen al lote.', 1;
        END;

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

        IF @hasActiveOrders = 1
        BEGIN
            IF @baseProductId <> @currentBaseProductId
                OR @deliveryPointId <> @currentDeliveryPointId
            BEGIN
                THROW 50220, N'No se puede cambiar el producto base ni el punto de entrega porque el lote ya tiene pedidos registrados.', 1;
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
        END;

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
            THROW 50222, N'No se puede eliminar un paquete que ya tiene pedidos asociados.', 1;
        END;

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
                THROW 50222, N'En paquetes con pedidos asociados no se permite cambiar el precio ni reducir el inventario disponible.', 1;
            END;
        END;

        DECLARE @totalNewAvailableQuantity BIGINT = (
            SELECT ISNULL(SUM(CONVERT(BIGINT, AvailableQuantity)), 0)
            FROM @parsedPackages
        );

        IF (@totalNewAvailableQuantity + @totalSoldOrReservedQuantity) < 1
            OR @minimumGoal > (@totalNewAvailableQuantity + @totalSoldOrReservedQuantity)
        BEGIN
            THROW 50223, N'El inventario disponible más las unidades ya vendidas/apartadas debe ser al menos 1 y cubrir la meta mínima del lote.', 1;
        END;

        UPDATE dbo.Batch
        SET
            BaseProductId = @baseProductId,
            DeliveryPointId = @deliveryPointId,
            BatchName = @normalizedBatchName,
            Description = @normalizedDescription,
            MinimumGoal = @minimumGoal,
            Deadline = @deadline
        WHERE Id = @batchId;

        DELETE p
        FROM dbo.Package AS p
        WHERE p.BatchId = @batchId
            AND NOT EXISTS (
                SELECT 1
                FROM @parsedPackages AS pp
                WHERE pp.PackageId = p.Id
            );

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

    EXEC dbo.USP_GetBatchById @batchId = @batchId;
END;
GO