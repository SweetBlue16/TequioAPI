/*
===============================================================================
Purpose:
    Validates batch existence and caller authorization, then returns the
    ordered delivery manifest rows from dbo.VW_BatchDeliveryManifest ready for
    operational Excel report export.

Author:
    Tequio Backend Team

Parameters:
    @batchId    : Unique identifier of the batch whose manifest is requested.
    @producerId : Optional producer identifier required when @isAdmin = 0.
    @isAdmin    : Flag indicating whether the caller has administrative access
                  to bypass producer ownership checks (defaults to 0).

Business Rules Applied:
    - Uses READ UNCOMMITTED isolation for non-blocking operational reporting.
    - Validates positive @batchId (50704), requires a valid @producerId for
      non-admin callers (50705), verifies that the batch exists (50706), and
      enforces batch ownership by @producerId unless @isAdmin = 1 (50707).
    - Orders manifest lines by BuyerFullName, OrderId, and PackageName
      ascending to facilitate physical pickup verification at delivery points.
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