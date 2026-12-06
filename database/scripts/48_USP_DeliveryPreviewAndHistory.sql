/*
===============================================================================
Purpose:
    Previews a buyer's order and closed package details for physical pickup
    without consuming the single-use delivery code, verifying code existence,
    batch and producer ownership, unused status, and confirmed payment.

Author:
    Tequio Backend Team

Parameters:
    @deliveryCode : Pickup code presented by the buyer (trimmed and uppercased).
    @producerId   : Unique identifier of the authenticated producer inspecting
                    the pickup summary.
    @batchId      : Optional batch identifier to verify that the code belongs
                    to the currently selected batch.

Business Rules Applied:
- Uses READ UNCOMMITTED isolation so pickup preview queries do not contend
      with concurrent checkout or delivery confirmation transactions.
- Reuses standard delivery validation error numbers (50310, 50311, 50312,
      50313, 50314) already mapped in SqlExceptionMapper.
- Formats BuyerFullName using COLLATE DATABASE_DEFAULT and returns two result
      sets: order/buyer summary and ordered package line items.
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

CREATE OR ALTER PROCEDURE dbo.USP_PreviewPhysicalDelivery
    @deliveryCode NVARCHAR(50),
    @producerId INT,
    @batchId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

    DECLARE @normalizedCode NVARCHAR(50) = UPPER(LTRIM(RTRIM(COALESCE(@deliveryCode, N''))));
    DECLARE @orderId INT;
    DECLARE @orderBatchId INT;
    DECLARE @buyerId INT;
    DECLARE @batchProducerId INT;
    DECLARE @paymentStatus NVARCHAR(50);
    DECLARE @deliveryStatus NVARCHAR(50);
    DECLARE @deliveryValidationDate DATETIME;
    DECLARE @totalPaid DECIMAL(18, 2);
    DECLARE @buyerFullName NVARCHAR(300);

    IF @normalizedCode = N''
    BEGIN
        THROW 50310, N'Ingresa un código de entrega válido.', 1;
    END;

    IF @producerId IS NULL
        OR @producerId <= 0
    BEGIN
        THROW 50310, N'No se pudo identificar al productor autenticado.', 1;
    END;

    SELECT
        @orderId = o.Id,
        @orderBatchId = o.BatchId,
        @buyerId = o.BuyerId,
        @batchProducerId = b.ProducerId,
        @paymentStatus = UPPER(LTRIM(RTRIM(o.PaymentStatus))),
        @deliveryStatus = UPPER(LTRIM(RTRIM(o.DeliveryStatus))),
        @deliveryValidationDate = o.DeliveryValidationDate,
        @totalPaid = CAST(o.TotalPaid AS DECIMAL(18, 2)),
        @buyerFullName = LTRIM(
            RTRIM(
                CONCAT(
                    buyer.FirstName COLLATE DATABASE_DEFAULT,
                    N' ',
                    buyer.PaternalLastName COLLATE DATABASE_DEFAULT,
                    CASE
                        WHEN NULLIF(LTRIM(RTRIM(buyer.MaternalLastName)), N'') IS NOT NULL
                            THEN CONCAT(N' ', LTRIM(RTRIM(buyer.MaternalLastName)) COLLATE DATABASE_DEFAULT)
                        ELSE N''
                    END
                )
            )
        ) COLLATE DATABASE_DEFAULT
    FROM dbo.[Order] AS o
    INNER JOIN dbo.Batch AS b
        ON b.Id = o.BatchId
    INNER JOIN dbo.[User] AS buyer
        ON buyer.Id = o.BuyerId
    WHERE UPPER(LTRIM(RTRIM(o.DeliveryCode))) = @normalizedCode;

    IF @orderId IS NULL
    BEGIN
        THROW 50311, N'El código de entrega no existe o es incorrecto.', 1;
    END;

    IF @batchProducerId <> @producerId
    BEGIN
        THROW 50312, N'No tienes permiso para validar la entrega de un lote que no te pertenece.', 1;
    END;

    IF @batchId IS NOT NULL
        AND @batchId > 0
        AND @orderBatchId <> @batchId
    BEGIN
        THROW 50311, N'El código de entrega no corresponde al lote seleccionado.', 1;
    END;

    IF @deliveryStatus = N'DELIVERED'
        OR @deliveryValidationDate IS NOT NULL
        OR EXISTS (
            SELECT 1
            FROM dbo.DeliveryValidation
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

    SELECT
        @orderId AS OrderId,
        @orderBatchId AS BatchId,
        @buyerId AS BuyerId,
        @buyerFullName AS BuyerFullName,
        @normalizedCode AS DeliveryCode,
        @totalPaid AS TotalPaid;

    SELECT
        p.PackageName,
        od.Quantity,
        od.UnitPrice,
        CAST(od.Quantity * od.UnitPrice AS DECIMAL(18, 2)) AS Subtotal
    FROM dbo.OrderDetail AS od
    INNER JOIN dbo.Package AS p
        ON p.Id = od.PackageId
    WHERE od.OrderId = @orderId
    ORDER BY
        od.Id ASC;
END;
GO

/*
===============================================================================
Purpose:
    Retrieves confirmed physical deliveries (DeliveryStatus = 'Delivered') and
    order completion counters for a specific batch owned by the authenticated
    producer.

Author:
    Tequio Backend Team

Parameters:
    @batchId    : Unique identifier of the batch whose confirmed deliveries are
                  requested.
    @producerId : Unique identifier of the authenticated producer owning the
                  batch.

Business Rules Applied:
- Uses READ UNCOMMITTED isolation for non-blocking operational queries.
- Validates positive @batchId (50704), valid @producerId (50705), batch
      existence (50706), and producer ownership (50707) matching
      USP_GetDeliveryManifest.
- Returns three result sets: order summary counters (TotalPaidOrders,
      DeliveredOrders), confirmed delivery headers ordered by validation
      timestamp descending, and package line items per delivered order.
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

CREATE OR ALTER PROCEDURE dbo.USP_GetBatchConfirmedDeliveries
    @batchId INT,
    @producerId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

    IF @batchId IS NULL
        OR @batchId <= 0
    BEGIN
        THROW 50704, N'El identificador del lote no es válido.', 1;
    END;

    IF @producerId IS NULL
        OR @producerId <= 0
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

    IF @batchOwnerId <> @producerId
    BEGIN
        THROW 50707, N'No tienes permiso para consultar el manifiesto de un lote que no te pertenece.', 1;
    END;

    SELECT
        COUNT(o.Id) AS TotalPaidOrders,
        ISNULL(
            SUM(
                CASE
                    WHEN UPPER(LTRIM(RTRIM(o.DeliveryStatus))) = N'DELIVERED' THEN 1
                    ELSE 0
                END
            ),
            0
        ) AS DeliveredOrders
    FROM dbo.[Order] AS o
    WHERE o.BatchId = @batchId
        AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
            N'PAID',
            N'PAGADO',
            N'COMPLETED',
            N'COMPLETADO',
            N'CONFIRMED',
            N'CONFIRMADO'
        );

    SELECT
        o.Id AS OrderId,
        o.BuyerId,
        LTRIM(
            RTRIM(
                CONCAT(
                    buyer.FirstName COLLATE DATABASE_DEFAULT,
                    N' ',
                    buyer.PaternalLastName COLLATE DATABASE_DEFAULT,
                    CASE
                        WHEN NULLIF(LTRIM(RTRIM(buyer.MaternalLastName)), N'') IS NOT NULL
                            THEN CONCAT(N' ', LTRIM(RTRIM(buyer.MaternalLastName)) COLLATE DATABASE_DEFAULT)
                        ELSE N''
                    END
                )
            )
        ) COLLATE DATABASE_DEFAULT AS BuyerFullName,
        CAST(o.TotalPaid AS DECIMAL(18, 2)) AS TotalPaid,
        COALESCE(o.DeliveryValidationDate, dv.ValidatedAt) AS DeliveryValidationDate
    FROM dbo.[Order] AS o
    INNER JOIN dbo.[User] AS buyer
        ON buyer.Id = o.BuyerId
    LEFT JOIN dbo.DeliveryValidation AS dv
        ON dv.OrderId = o.Id
    WHERE o.BatchId = @batchId
        AND UPPER(LTRIM(RTRIM(o.DeliveryStatus))) = N'DELIVERED'
    ORDER BY
        COALESCE(o.DeliveryValidationDate, dv.ValidatedAt) DESC,
        o.Id DESC;

    SELECT
        od.OrderId,
        p.PackageName,
        od.Quantity
    FROM dbo.OrderDetail AS od
    INNER JOIN dbo.[Order] AS o
        ON o.Id = od.OrderId
    INNER JOIN dbo.Package AS p
        ON p.Id = od.PackageId
    WHERE o.BatchId = @batchId
        AND UPPER(LTRIM(RTRIM(o.DeliveryStatus))) = N'DELIVERED'
    ORDER BY
        od.OrderId DESC,
        od.Id ASC;
END;
GO