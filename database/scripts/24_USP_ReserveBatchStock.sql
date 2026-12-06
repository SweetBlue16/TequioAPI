/*
===============================================================================
Purpose:
    Idempotently and atomically reserves package stock from an active batch by
    creating a Pending order and decrementing AvailableQuantity without
    counting the reservation as a paid sale yet.

Author:
    Tequio Backend Team

Parameters:
    @buyerId   : Unique identifier of the verified buyer.
    @batchId   : Unique identifier of the target batch.
    @requestId : Client-supplied GUID used to enforce request idempotency.
    @packages  : JSON array of requested packages (packageId, quantity).

Business Rules Applied:
    - Locks the buyer row first (UPDLOCK, HOLDLOCK) to serialize retries sharing
      the same RequestId; returns the existing OrderId if batch and line items
      match identically, or throws error 50206 if the reference was reused with
      different contents.
    - Locks dbo.Batch with UPDLOCK, HOLDLOCK to serialize stock deductions and
      prevent overselling across concurrent buyers.
    - Requires a verified buyer (RoleId = 1, IsVerified = 1), an active
      non-expired batch, unique valid package identifiers belonging to the
      batch, positive prices, and sufficient stock.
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

CREATE OR ALTER PROCEDURE dbo.USP_ReserveBatchStock
    @buyerId INT,
    @batchId INT,
    @requestId UNIQUEIDENTIFIER,
    @packages NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @requestId IS NULL
        OR @batchId IS NULL
        OR @batchId < 1
        OR @packages IS NULL
        OR ISJSON(@packages, ARRAY) <> 1
    BEGIN
        THROW 50204, N'Selecciona los paquetes que quieres apartar.', 1;
    END;

    DECLARE @requested TABLE (
        PackageId INT,
        Quantity INT
    );

    INSERT INTO @requested (
        PackageId,
        Quantity
    )
    SELECT
        TRY_CONVERT(INT, PackageId),
        TRY_CONVERT(INT, Quantity)
    FROM OPENJSON(@packages)
    WITH (
        PackageId NVARCHAR(32) '$.packageId',
        Quantity NVARCHAR(32) '$.quantity'
    );

    IF NOT EXISTS (
        SELECT 1
        FROM @requested
    )
        OR EXISTS (
            SELECT 1
            FROM @requested
            WHERE PackageId IS NULL
                OR PackageId <= 0
                OR Quantity IS NULL
                OR Quantity <= 0
        )
        OR EXISTS (
            SELECT 1
            FROM @requested
            GROUP BY PackageId
            HAVING COUNT(*) > 1
        )
    BEGIN
        THROW 50204, N'Las cantidades y los paquetes seleccionados deben ser válidos y únicos.', 1;
    END;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.[User] WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @buyerId
                AND RoleId = 1
                AND IsVerified = 1
        )
        BEGIN
            THROW 50205, N'Necesitas una cuenta de comprador verificada.', 1;
        END;

        DECLARE @orderId INT;
        DECLARE @existingBatchId INT;

        SELECT
            @orderId = Id,
            @existingBatchId = BatchId
        FROM dbo.[Order]
        WHERE BuyerId = @buyerId
            AND RequestId = @requestId;

        IF @orderId IS NOT NULL
        BEGIN
            IF @existingBatchId <> @batchId
                OR EXISTS (
                    SELECT PackageId, Quantity
                    FROM @requested
                    EXCEPT
                    SELECT PackageId, Quantity
                    FROM dbo.OrderDetail
                    WHERE OrderId = @orderId
                )
                OR EXISTS (
                    SELECT PackageId, Quantity
                    FROM dbo.OrderDetail
                    WHERE OrderId = @orderId
                    EXCEPT
                    SELECT PackageId, Quantity
                    FROM @requested
                )
            BEGIN
                THROW 50206, N'La referencia ya se usó con otro apartado.', 1;
            END;

            COMMIT TRANSACTION;

            SELECT @orderId AS OrderId;
            RETURN;
        END;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.Batch WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @batchId
                AND Status = N'Active'
                AND Deadline > GETUTCDATE()
        )
        BEGIN
            THROW 50207, N'El lote ya no está disponible.', 1;
        END;

        IF EXISTS (
            SELECT 1
            FROM @requested AS requested
            LEFT JOIN dbo.Package AS package
                ON package.Id = requested.PackageId
                AND package.BatchId = @batchId
            WHERE package.Id IS NULL
                OR package.AvailableQuantity < requested.Quantity
                OR package.Price <= 0
        )
        BEGIN
            THROW 50208, N'El inventario no alcanza para los paquetes solicitados.', 1;
        END;

        INSERT INTO dbo.[Order] (
            BuyerId,
            BatchId,
            TotalPaid,
            PaymentStatus,
            DeliveryStatus,
            RequestId
        )
        VALUES (
            @buyerId,
            @batchId,
            0,
            N'Pending',
            N'Pending',
            @requestId
        );

        SET @orderId = SCOPE_IDENTITY();

        INSERT INTO dbo.OrderDetail (
            OrderId,
            PackageId,
            Quantity,
            UnitPrice
        )
        SELECT
            @orderId,
            package.Id,
            requested.Quantity,
            package.Price
        FROM @requested AS requested
        INNER JOIN dbo.Package AS package
            ON package.Id = requested.PackageId;

        UPDATE package
        SET AvailableQuantity = package.AvailableQuantity - requested.Quantity
        FROM dbo.Package AS package
        INNER JOIN @requested AS requested
            ON requested.PackageId = package.Id;

        COMMIT TRANSACTION;

        SELECT @orderId AS OrderId;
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