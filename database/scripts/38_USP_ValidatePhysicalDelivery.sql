/*
===============================================================================
Purpose:
    Validates a buyer's physical pickup code on behalf of the owning producer,
    recording an immutable audit entry in dbo.DeliveryValidation and marking
    the order as Delivered in a single atomic transaction.

Author:
    Tequio Backend Team

Parameters:
    @deliveryCode : Pickup code presented by the buyer (trimmed and uppercased).
    @producerId   : Unique identifier of the authenticated producer validating
                    the handover.

Business Rules Applied:
    - Locks dbo.[Order], dbo.Batch, and dbo.DeliveryValidation with UPDLOCK,
      HOLDLOCK to guarantee single-use code redemption under concurrency.
    - Verifies code existence (50311), batch ownership by @producerId (50312),
      no prior delivery validation (50313), and confirmed payment status
      (PAID, PAGADO, COMPLETED, COMPLETADO, CONFIRMED, CONFIRMADO) (50314).
    - Supports nested transactions via savepoint SaveValidateDelivery
      (20 characters).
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

CREATE OR ALTER PROCEDURE dbo.USP_ValidatePhysicalDelivery
    @deliveryCode NVARCHAR(50),
    @producerId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @initialTranCount INT = @@TRANCOUNT;
    DECLARE @normalizedCode NVARCHAR(50) = UPPER(LTRIM(RTRIM(COALESCE(@deliveryCode, N''))));
    DECLARE @orderId INT;
    DECLARE @batchId INT;
    DECLARE @buyerId INT;
    DECLARE @batchProducerId INT;
    DECLARE @paymentStatus NVARCHAR(50);
    DECLARE @deliveryStatus NVARCHAR(50);
    DECLARE @deliveryValidationDate DATETIME;

    IF @normalizedCode = N''
    BEGIN
        THROW 50310, N'Ingresa un código de entrega válido.', 1;
    END;

    IF @producerId IS NULL
        OR @producerId <= 0
    BEGIN
        THROW 50310, N'No se pudo identificar al productor autenticado.', 1;
    END;

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION SaveValidateDelivery;
        END;

        SELECT
            @orderId = o.Id,
            @batchId = o.BatchId,
            @buyerId = o.BuyerId,
            @batchProducerId = b.ProducerId,
            @paymentStatus = UPPER(LTRIM(RTRIM(o.PaymentStatus))),
            @deliveryStatus = UPPER(LTRIM(RTRIM(o.DeliveryStatus))),
            @deliveryValidationDate = o.DeliveryValidationDate
        FROM dbo.[Order] AS o WITH (UPDLOCK, HOLDLOCK)
        INNER JOIN dbo.Batch AS b WITH (UPDLOCK, HOLDLOCK)
            ON b.Id = o.BatchId
        WHERE UPPER(LTRIM(RTRIM(o.DeliveryCode))) = @normalizedCode;

        IF @orderId IS NULL
        BEGIN
            THROW 50311, N'El código de entrega no existe o es incorrecto.', 1;
        END;

        IF @batchProducerId <> @producerId
        BEGIN
            THROW 50312, N'No tienes permiso para validar la entrega de un lote que no te pertenece.', 1;
        END;

        IF @deliveryStatus = N'DELIVERED'
            OR @deliveryValidationDate IS NOT NULL
            OR EXISTS (
                SELECT 1
                FROM dbo.DeliveryValidation WITH (UPDLOCK, HOLDLOCK)
                WHERE OrderId = @orderId
                    OR DeliveryCode = @normalizedCode
            )
        BEGIN
            THROW 50313, N'Este código de entrega ya fue utilizado anteriormente.', 1;
        END;

        IF @paymentStatus NOT IN (
            N'PAID',
            N'PAGADO',
            N'COMPLETED',
            N'COMPLETADO',
            N'CONFIRMED',
            N'CONFIRMADO'
        )
        BEGIN
            THROW 50314, N'La orden asociada a este código aún no cuenta con un pago confirmado.', 1;
        END;

        INSERT INTO dbo.DeliveryValidation (
            OrderId,
            ProducerId,
            DeliveryCode,
            ValidatedAt
        )
        VALUES (
            @orderId,
            @producerId,
            @normalizedCode,
            @nowUtc
        );

        UPDATE dbo.[Order]
        SET
            DeliveryStatus = N'Delivered',
            DeliveryValidationDate = @nowUtc
        WHERE Id = @orderId;

        IF @initialTranCount = 0
        BEGIN
            COMMIT TRANSACTION;
        END;

        SELECT
            @orderId AS OrderId,
            @batchId AS BatchId,
            @buyerId AS BuyerId,
            @normalizedCode AS DeliveryCode,
            N'Delivered' AS DeliveryStatus,
            @nowUtc AS DeliveryValidationDate;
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
                ROLLBACK TRANSACTION SaveValidateDelivery;
            END;
        END;

        THROW;
    END CATCH;
END;
GO