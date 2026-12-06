/*
===============================================================================
Purpose:
    Compensates a failed or cancelled pending order by atomically restoring
    reserved package quantities to dbo.Package and marking the order and its
    payment record as Failed/Cancelled.

Author:
    Tequio Backend Team

Parameters:
    @orderId       : Unique identifier of the pending order to revert.
    @failureReason : Optional reason describing why the payment failed or was
                     cancelled (defaults to a standard Spanish message).

Business Rules Applied:
    - Locks dbo.[Order], dbo.Package, and dbo.Payment with UPDLOCK, HOLDLOCK to
      prevent race conditions with concurrent payment confirmations or double
      reversals.
    - Rejects missing orders (50307), orders already reverted or cancelled
      (50308), and orders whose PaymentStatus or DeliveryStatus is no longer
      Pending (50309) so paid or delivered orders cannot have stock restored.
    - Supports nested transactions via savepoint USP_RevertOrderStock_Save
      (25 characters).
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

CREATE OR ALTER PROCEDURE dbo.USP_RevertOrderStock
    @orderId INT,
    @failureReason NVARCHAR(255) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @initialTranCount INT = @@TRANCOUNT;
    DECLARE @currentPaymentStatus NVARCHAR(50);
    DECLARE @currentDeliveryStatus NVARCHAR(50);
    DECLARE @normalizedReason NVARCHAR(255) = COALESCE(
        NULLIF(LTRIM(RTRIM(@failureReason)), N''),
        N'El pago fue rechazado o cancelado.'
    );

    IF @orderId IS NULL
        OR @orderId <= 0
    BEGIN
        THROW 50306, N'El identificador de la orden no es válido.', 1;
    END;

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION USP_RevertOrderStock_Save;
        END;

        SELECT
            @currentPaymentStatus = UPPER(LTRIM(RTRIM(o.PaymentStatus))),
            @currentDeliveryStatus = UPPER(LTRIM(RTRIM(o.DeliveryStatus)))
        FROM dbo.[Order] AS o WITH (UPDLOCK, HOLDLOCK)
        WHERE o.Id = @orderId;

        IF @currentPaymentStatus IS NULL
        BEGIN
            THROW 50307, N'No se encontró la orden solicitada para revertir el inventario.', 1;
        END;

        IF @currentPaymentStatus IN (N'FAILED', N'CANCELLED', N'REJECTED')
            OR @currentDeliveryStatus = N'CANCELLED'
        BEGIN
            THROW 50308, N'El inventario de esta orden ya fue revertido anteriormente.', 1;
        END;

        IF @currentPaymentStatus <> N'PENDING'
            OR @currentDeliveryStatus <> N'PENDING'
        BEGIN
            THROW 50309, N'Solo es posible revertir el inventario de órdenes con pago pendiente.', 1;
        END;

        UPDATE p
        SET
            p.AvailableQuantity = p.AvailableQuantity + od.Quantity
        FROM dbo.Package AS p WITH (UPDLOCK, HOLDLOCK)
        INNER JOIN dbo.OrderDetail AS od
            ON od.PackageId = p.Id
        WHERE od.OrderId = @orderId;

        UPDATE dbo.[Order]
        SET
            PaymentStatus = N'Failed',
            DeliveryStatus = N'Cancelled'
        WHERE Id = @orderId;

        UPDATE dbo.Payment WITH (UPDLOCK, HOLDLOCK)
        SET
            Status = N'Failed',
            FailureReason = @normalizedReason,
            UpdatedAt = @nowUtc
        WHERE OrderId = @orderId;

        IF @initialTranCount = 0
        BEGIN
            COMMIT TRANSACTION;
        END;

        SELECT
            @orderId AS OrderId,
            N'Failed' AS PaymentStatus,
            N'Cancelled' AS DeliveryStatus;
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
                ROLLBACK TRANSACTION USP_RevertOrderStock_Save;
            END;
        END;

        THROW;
    END CATCH;
END;
GO