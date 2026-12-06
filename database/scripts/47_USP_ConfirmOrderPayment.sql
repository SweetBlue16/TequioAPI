/*
===============================================================================
Purpose:
    Atomically confirms an order's Stripe Sandbox payment, transitioning both
    dbo.[Order] (PaymentStatus = 'Paid') and dbo.Payment (Status = 'Succeeded')
    while enforcing buyer ownership, idempotency, and payment intent integrity.

Author:
    Tequio Backend Team

Parameters:
    @orderId         : Unique identifier of the order to confirm.
    @buyerId         : Unique identifier of the authenticated buyer who owns
                       the order.
    @paymentIntentId : Confirmed Stripe Sandbox PaymentIntent identifier.

Business Rules Applied:
- Validates that @orderId and @buyerId are strictly positive and that
      @paymentIntentId is non-empty after trimming (error 50317).
- Acquires pessimistic locks (UPDLOCK, HOLDLOCK on dbo.[Order] and
      dbo.Payment) to serialize concurrent confirmation attempts.
- Verifies that the order exists (error 50318) and belongs to @buyerId
      (error 50319).
- Rejects confirmation if the order was already failed, cancelled, rejected,
      or refunded (error 50320), or if the PaymentIntentId mismatches the one
      associated with the order (error 50317).
- Guarantees idempotency: if the order is already marked as 'Paid', returns
      successfully without duplicating side effects.
- Supports nested transactions via savepoint USP_ConfirmOrderPayment_Save
      (28 characters).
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

CREATE OR ALTER PROCEDURE dbo.USP_ConfirmOrderPayment
    @orderId INT,
    @buyerId INT,
    @paymentIntentId NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @initialTranCount INT = @@TRANCOUNT;
    DECLARE @normalizedPaymentIntentId NVARCHAR(255) = NULLIF(LTRIM(RTRIM(@paymentIntentId)), N'');
    DECLARE @currentBuyerId INT;
    DECLARE @currentPaymentStatus NVARCHAR(50);
    DECLARE @storedOrderReference NVARCHAR(255);
    DECLARE @storedPaymentIntentId NVARCHAR(255);

    IF @orderId IS NULL
        OR @orderId <= 0
    BEGIN
        THROW 50317, N'El identificador de la orden no es válido.', 1;
    END;

    IF @buyerId IS NULL
        OR @buyerId <= 0
    BEGIN
        THROW 50317, N'No se pudo identificar al comprador de la orden.', 1;
    END;

    IF @normalizedPaymentIntentId IS NULL
    BEGIN
        THROW 50317, N'No se proporcionó el identificador de pago de Stripe.', 1;
    END;

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION USP_ConfirmOrderPayment_Save;
        END;

        SELECT
            @currentBuyerId = o.BuyerId,
            @currentPaymentStatus = UPPER(LTRIM(RTRIM(o.PaymentStatus))),
            @storedOrderReference = NULLIF(LTRIM(RTRIM(o.PaymentReference)), N'')
        FROM dbo.[Order] AS o WITH (UPDLOCK, HOLDLOCK)
        WHERE o.Id = @orderId;

        IF @currentBuyerId IS NULL
        BEGIN
            THROW 50318, N'No se encontró la orden solicitada.', 1;
        END;

        IF @currentBuyerId <> @buyerId
        BEGIN
            THROW 50319, N'No tienes permisos para confirmar el pago de esta orden.', 1;
        END;

        IF @currentPaymentStatus IN (
            N'FAILED',
            N'CANCELLED',
            N'REJECTED',
            N'REFUNDED'
        )
        BEGIN
            THROW 50320, N'La orden ya fue cancelada o rechazada y no puede confirmarse.', 1;
        END;

        SELECT TOP (1)
            @storedPaymentIntentId = NULLIF(LTRIM(RTRIM(p.PaymentIntentId)), N'')
        FROM dbo.Payment AS p WITH (UPDLOCK, HOLDLOCK)
        WHERE p.OrderId = @orderId
        ORDER BY p.Id DESC;

        IF (
            @storedOrderReference IS NOT NULL
            AND @storedOrderReference <> @normalizedPaymentIntentId
        )
            OR (
                @storedPaymentIntentId IS NOT NULL
                AND @storedPaymentIntentId <> @normalizedPaymentIntentId
            )
        BEGIN
            THROW 50317, N'El identificador de pago no corresponde con la orden solicitada.', 1;
        END;

        IF @currentPaymentStatus NOT IN (
            N'PAID',
            N'PAGADO',
            N'COMPLETED',
            N'COMPLETADO',
            N'CONFIRMED',
            N'CONFIRMADO'
        )
        BEGIN
            UPDATE dbo.[Order]
            SET
                PaymentStatus = N'Paid',
                PaymentReference = @normalizedPaymentIntentId
            WHERE Id = @orderId;

            UPDATE dbo.Payment
            SET
                PaymentIntentId = @normalizedPaymentIntentId,
                Status = N'Succeeded',
                FailureReason = NULL,
                UpdatedAt = @nowUtc
            WHERE OrderId = @orderId;
        END;

        IF @initialTranCount = 0
        BEGIN
            COMMIT TRANSACTION;
        END;

        SELECT
            @orderId AS OrderId,
            N'Paid' AS PaymentStatus,
            @normalizedPaymentIntentId AS PaymentIntentId;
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
                ROLLBACK TRANSACTION USP_ConfirmOrderPayment_Save;
            END;
        END;

        THROW;
    END CATCH;
END;
GO