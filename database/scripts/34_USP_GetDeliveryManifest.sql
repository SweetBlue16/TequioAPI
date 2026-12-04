SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

-- ==============================================================================
-- PROCEDURE: dbo.USP_GetDeliveryManifest
-- DESCRIPTION: Validates batch existence and ownership (unless admin) and
--              returns ordered delivery manifest rows ready for Excel export.
-- ==============================================================================
CREATE OR ALTER PROCEDURE dbo.USP_GetDeliveryManifest
    @batchId INT,
    @producerId INT = NULL,
    @isAdmin BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

    IF @batchId IS NULL
        OR @batchId <= 0
    BEGIN
        THROW 50704, N'El identificador del lote no es válido.', 1;
    END;

    IF ISNULL(@isAdmin, 0) = 0
        AND (@producerId IS NULL OR @producerId <= 0)
    BEGIN
        THROW 50705, N'El identificador del productor es obligatorio para consultar el manifiesto.', 1;
    END;

    DECLARE @batchOwnerId INT;

    SELECT
        @batchOwnerId = b.ProducerId
    FROM dbo.Batch AS b
    WHERE b.Id = @batchId;

    IF @batchOwnerId IS NULL
    BEGIN
        THROW 50706, N'El lote solicitado no existe.', 1;
    END;

    IF ISNULL(@isAdmin, 0) = 0
        AND @batchOwnerId <> @producerId
    BEGIN
        THROW 50707, N'No tienes permiso para consultar el manifiesto de un lote que no te pertenece.', 1;
    END;

    SELECT
        m.BatchId,
        m.BatchName,
        m.BatchStatus,
        m.BatchDeadline,
        m.BatchMinimumGoal,
        m.BaseProductName,
        m.MeasurementUnit,
        m.DeliveryPointId,
        m.DeliveryPointName,
        m.DeliveryPointAddress,
        m.DeliveryPointCity,
        m.DeliveryPointBusinessHours,
        m.ProducerId,
        m.ProducerFullName,
        m.ProducerEmail,
        m.ProducerPhoneNumber,
        m.OrderId,
        m.OrderFolio,
        m.BuyerId,
        m.BuyerFullName,
        m.BuyerEmail,
        m.BuyerPhoneNumber,
        m.TransactionDate,
        m.OrderDetailId,
        m.PackageId,
        m.PackageName,
        m.PackageContent,
        m.Quantity,
        m.UnitPrice,
        m.LineSubtotal,
        m.OrderTotalPaid,
        m.PaymentStatus,
        m.DeliveryStatus,
        m.DeliveryCode,
        m.DeliveryValidationDate
    FROM dbo.VW_BatchDeliveryManifest AS m
    WHERE m.BatchId = @batchId
    ORDER BY
        m.BuyerFullName ASC,
        m.OrderId ASC,
        m.PackageName ASC;
END;
GO