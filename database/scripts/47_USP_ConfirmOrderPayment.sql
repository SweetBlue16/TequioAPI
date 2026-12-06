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

    IF @orderId IS NULL
        OR @orderId <= 0
    BEGIN
        THROW 50320, N'El identificador de la orden no es válido.', 1;
    END;

    IF @buyerId IS NULL
        OR @buyerId <= 0
    BEGIN
        THROW 50320, N'No se pudo identificar al comprador de la orden.', 1;
    END;

    IF @normalizedPaymentIntentId IS NULL
    BEGIN
        THROW 50320, N'No se proporcionó el identificador de pago de Stripe.', 1;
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

        DECLARE @currentBuyerId INT;
        DECLARE @currentPaymentStatus NVARCHAR(50);

        SELECT
            @currentBuyerId = o.BuyerId,
            @currentPaymentStatus = UPPER(LTRIM(RTRIM(o.PaymentStatus)))
        FROM dbo.[Order] AS o WITH (UPDLOCK, HOLDLOCK)
        WHERE o.Id = @orderId;

        IF @currentBuyerId IS NULL
        BEGIN
            THROW 50321, N'No se encontró la orden solicitada.', 1;
        END;

        IF @currentBuyerId <> @buyerId
        BEGIN
            THROW 50322, N'No tienes permisos para confirmar el pago de esta orden.', 1;
        END;

        IF @currentPaymentStatus IN (N'FAILED', N'CANCELLED', N'REJECTED', N'REFUNDED')
        BEGIN
            THROW 50323, N'La orden ya fue cancelada o rechazada y no puede confirmarse.', 1;
        END;

        IF @currentPaymentStatus <> N'PAID'
        BEGIN
            UPDATE dbo.[Order]
            SET
                PaymentStatus = N'Paid',
                PaymentReference = @normalizedPaymentIntentId
            WHERE Id = @orderId;

            UPDATE dbo.Payment WITH (UPDLOCK, HOLDLOCK)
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
            N'Paid' AS PaymentStatus;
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