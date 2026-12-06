/*
===============================================================================
Purpose:
    Atomically creates a pending purchase order, its line items, and its
    initial payment record while reserving package inventory and generating a
    unique physical delivery code, returning OrderId, TotalPaid, and
    DeliveryCode.

Author:
    Tequio Backend Team

Parameters:
    @buyerId          : Unique identifier of the buyer placing the order.
    @batchId          : Unique identifier of the active batch being purchased.
    @packages         : Table-valued parameter (dbo.OrderPackageItemType) with
                        requested PackageId and Quantity pairs.
    @paymentReference : Optional external payment intent reference (e.g.,
                        Stripe PaymentIntentId).

Business Rules Applied:
- Aggregates duplicate PackageId entries from @packages and validates that
      all identifiers and quantities are strictly positive (error 50301).
- Acquires pessimistic locks (HOLDLOCK on dbo.[User]; UPDLOCK, HOLDLOCK on
      dbo.Batch and dbo.Package ordered by Package.Id ASC to prevent deadlocks)
      to verify buyer existence (50302), prevents producers from purchasing
      their own batches (50316), verifies active non-expired batch with active
      base product and delivery point (50303), package ownership (50304), and
      sufficient inventory (50305).
- Deducts AvailableQuantity immediately and computes TotalPaid from locked
      database prices rather than client-supplied values.
- Generates a collision-free delivery code (TQ- + 12 hex characters via
      CRYPT_GEN_RANDOM) checked against both dbo.[Order] and
      dbo.DeliveryValidation under UPDLOCK, HOLDLOCK.
- Supports nested transactions via savepoint USP_CreateOrderAtomic_Save
      (26 characters).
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

CREATE OR ALTER PROCEDURE dbo.USP_CreateOrderAtomic
    @buyerId INT,
    @batchId INT,
    @packages dbo.OrderPackageItemType READONLY,
    @paymentReference NVARCHAR(255) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @initialTranCount INT = @@TRANCOUNT;
    DECLARE @normalizedPaymentReference NVARCHAR(255) = NULLIF(LTRIM(RTRIM(@paymentReference)), N'');
    DECLARE @orderId INT;
    DECLARE @totalPaid DECIMAL(18, 2);
    DECLARE @deliveryCode NVARCHAR(50);

    IF @buyerId IS NULL
        OR @buyerId <= 0
    BEGIN
        THROW 50301, N'No se pudo identificar al comprador para registrar la orden.', 1;
    END;

    IF @batchId IS NULL
        OR @batchId <= 0
    BEGIN
        THROW 50301, N'El lote seleccionado no es válido.', 1;
    END;

    IF NOT EXISTS (
        SELECT 1
        FROM @packages
    )
    BEGIN
        THROW 50301, N'Debes seleccionar al menos un paquete para realizar tu compra.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM @packages
        WHERE PackageId IS NULL
            OR PackageId <= 0
            OR Quantity IS NULL
            OR Quantity <= 0
    )
    BEGIN
        THROW 50301, N'Todos los paquetes seleccionados deben tener una cantidad mayor a cero.', 1;
    END;

    DECLARE @requestedItems TABLE (
        PackageId INT PRIMARY KEY,
        Quantity INT NOT NULL
    );

    INSERT INTO @requestedItems (
        PackageId,
        Quantity
    )
    SELECT
        p.PackageId,
        SUM(p.Quantity)
    FROM @packages AS p
    GROUP BY
        p.PackageId;

    DECLARE @lockedPackages TABLE (
        PackageId INT PRIMARY KEY,
        Price DECIMAL(18, 2) NOT NULL,
        AvailableQuantity INT NOT NULL,
        RequestedQuantity INT NOT NULL
    );

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION USP_CreateOrderAtomic_Save;
        END;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.[User] WITH (HOLDLOCK)
            WHERE Id = @buyerId
                AND RoleId IN (1, 2)
                AND IsVerified = 1
        )
        BEGIN
            THROW 50302, N'Necesitas una cuenta verificada de comprador o productor para apartar lotes.', 1;
        END;

        IF EXISTS (
            SELECT 1
            FROM dbo.Batch AS b WITH (UPDLOCK, HOLDLOCK)
            WHERE b.Id = @batchId
                AND b.ProducerId = @buyerId
        )
        BEGIN
            THROW 50316, N'No puedes apartar paquetes de tu propio lote.', 1;
        END;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.Batch AS b WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.BaseProduct AS bp
                ON bp.Id = b.BaseProductId
            INNER JOIN dbo.DeliveryPoint AS dp
                ON dp.Id = b.DeliveryPointId
            WHERE b.Id = @batchId
                AND b.Status = N'Active'
                AND b.Deadline > @nowUtc
                AND bp.IsActive = 1
                AND dp.IsActive = 1
        )
        BEGIN
            THROW 50303, N'El lote seleccionado no existe, ya venció o dejó de estar disponible.', 1;
        END;

        INSERT INTO @lockedPackages (
            PackageId,
            Price,
            AvailableQuantity,
            RequestedQuantity
        )
        SELECT
            p.Id,
            p.Price,
            p.AvailableQuantity,
            r.Quantity
        FROM dbo.Package AS p WITH (UPDLOCK, HOLDLOCK)
        INNER JOIN @requestedItems AS r
            ON r.PackageId = p.Id
        WHERE p.BatchId = @batchId
        ORDER BY
            p.Id ASC;

        IF (
            SELECT COUNT(*)
            FROM @lockedPackages
        ) <> (
            SELECT COUNT(*)
            FROM @requestedItems
        )
        BEGIN
            THROW 50304, N'Uno o más paquetes seleccionados no pertenecen a este lote.', 1;
        END;

        IF EXISTS (
            SELECT 1
            FROM @lockedPackages
            WHERE AvailableQuantity < RequestedQuantity
        )
        BEGIN
            THROW 50305, N'No hay inventario suficiente para completar tu compra con las cantidades elegidas.', 1;
        END;

        UPDATE p
        SET
            p.AvailableQuantity = p.AvailableQuantity - lp.RequestedQuantity
        FROM dbo.Package AS p
        INNER JOIN @lockedPackages AS lp
            ON lp.PackageId = p.Id;

        SELECT
            @totalPaid = SUM(CONVERT(DECIMAL(18, 2), lp.RequestedQuantity) * lp.Price)
        FROM @lockedPackages AS lp;

        WHILE 1 = 1
        BEGIN
            SET @deliveryCode = N'TQ-' + CONVERT(NVARCHAR(12), CRYPT_GEN_RANDOM(6), 2);

            IF NOT EXISTS (
                SELECT 1
                FROM dbo.[Order] WITH (UPDLOCK, HOLDLOCK)
                WHERE DeliveryCode = @deliveryCode
            )
                AND NOT EXISTS (
                    SELECT 1
                    FROM dbo.DeliveryValidation WITH (UPDLOCK, HOLDLOCK)
                    WHERE DeliveryCode = @deliveryCode
                )
            BEGIN
                BREAK;
            END;
        END;

        INSERT INTO dbo.[Order] (
            BuyerId,
            BatchId,
            TransactionDate,
            TotalPaid,
            PaymentStatus,
            PaymentReference,
            DeliveryCode,
            DeliveryStatus,
            DeliveryValidationDate
        )
        VALUES (
            @buyerId,
            @batchId,
            @nowUtc,
            @totalPaid,
            N'Pending',
            @normalizedPaymentReference,
            @deliveryCode,
            N'Pending',
            NULL
        );

        SET @orderId = CONVERT(INT, SCOPE_IDENTITY());

        INSERT INTO dbo.OrderDetail (
            OrderId,
            PackageId,
            Quantity,
            UnitPrice
        )
        SELECT
            @orderId,
            lp.PackageId,
            lp.RequestedQuantity,
            lp.Price
        FROM @lockedPackages AS lp;

        INSERT INTO dbo.Payment (
            OrderId,
            Provider,
            PaymentIntentId,
            Amount,
            Currency,
            Status,
            FailureReason,
            CreatedAt,
            UpdatedAt
        )
        VALUES (
            @orderId,
            N'StripeSandbox',
            @normalizedPaymentReference,
            @totalPaid,
            N'MXN',
            N'Pending',
            NULL,
            @nowUtc,
            @nowUtc
        );

        IF @initialTranCount = 0
        BEGIN
            COMMIT TRANSACTION;
        END;

        SELECT
            @orderId AS OrderId,
            @totalPaid AS TotalPaid,
            @deliveryCode AS DeliveryCode;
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
                ROLLBACK TRANSACTION USP_CreateOrderAtomic_Save;
            END;
        END;

        THROW;
    END CATCH;
END;
GO