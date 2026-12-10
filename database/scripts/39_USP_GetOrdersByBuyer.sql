/*
===============================================================================
Purpose:
    Retrieves a buyer's confirmed purchase order history across two result sets:
    1) paid order headers enriched with batch, base product, producer name, and
    delivery point address; 2) package line items with computed subtotals.

Author:
    Tequio Backend Team

Parameters:
    @buyerId : Unique identifier of the buyer requesting their order history.

Business Rules Applied:
- Uses READ UNCOMMITTED isolation so order history queries do not block
      active checkout or delivery validation transactions.
- Rejects null or non-positive @buyerId values with error 50315.
- Excludes unpaid, pending, or failed payment attempts so only confirmed
      purchases appear in buyer purchase history.
- Applies COLLATE DATABASE_DEFAULT across string concatenations to avoid
      collation conflicts between dbo.DeliveryPoint.City and database defaults.
- Orders headers by TransactionDate descending (with Id descending as
      tie-breaker) and line items grouped by OrderId descending, Id ascending.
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

CREATE OR ALTER PROCEDURE dbo.USP_GetOrdersByBuyer
    @buyerId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

    IF @buyerId IS NULL
        OR @buyerId <= 0
    BEGIN
        THROW 50315, N'No se pudo identificar al comprador para consultar sus órdenes.', 1;
    END;

    SELECT
        o.Id AS OrderId,
        o.BatchId,
        b.BatchName,
        b.Status AS BatchStatus,
        bp.Name AS BaseProductName,
        LTRIM(RTRIM(CONCAT(
            u.FirstName COLLATE DATABASE_DEFAULT,
            N' ',
            u.PaternalLastName COLLATE DATABASE_DEFAULT,
            N' ',
            COALESCE(u.MaternalLastName COLLATE DATABASE_DEFAULT, N'')
        ))) AS ProducerName,
        dp.Name AS DeliveryPointName,
        CONCAT(
            dp.Street COLLATE DATABASE_DEFAULT,
            N' ',
            dp.Number COLLATE DATABASE_DEFAULT,
            N', ',
            dp.Neighborhood COLLATE DATABASE_DEFAULT,
            N', ',
            dp.City COLLATE DATABASE_DEFAULT
        ) AS DeliveryPointAddress,
        o.TransactionDate,
        o.TotalPaid,
        o.PaymentStatus,
        o.PaymentReference,
        o.DeliveryCode,
        o.DeliveryStatus,
        o.DeliveryValidationDate
    FROM dbo.[Order] AS o
    INNER JOIN dbo.Batch AS b
        ON b.Id = o.BatchId
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.[User] AS u
        ON u.Id = b.ProducerId
    INNER JOIN dbo.DeliveryPoint AS dp
        ON dp.Id = b.DeliveryPointId
    WHERE o.BuyerId = @buyerId
        AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
            N'PAID',
            N'PAGADO',
            N'COMPLETED',
            N'COMPLETADO',
            N'CONFIRMED',
            N'CONFIRMADO'
        )
    ORDER BY
        o.TransactionDate DESC,
        o.Id DESC;

    SELECT
        od.Id AS OrderDetailId,
        od.OrderId,
        od.PackageId,
        p.PackageName,
        od.Quantity,
        od.UnitPrice,
        CONVERT(DECIMAL(18, 2), od.Quantity * od.UnitPrice) AS Subtotal
    FROM dbo.OrderDetail AS od
    INNER JOIN dbo.[Order] AS o
        ON o.Id = od.OrderId
    INNER JOIN dbo.Package AS p
        ON p.Id = od.PackageId
    WHERE o.BuyerId = @buyerId
        AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
            N'PAID',
            N'PAGADO',
            N'COMPLETED',
            N'COMPLETADO',
            N'CONFIRMED',
            N'CONFIRMADO'
        )
    ORDER BY
        od.OrderId DESC,
        od.Id ASC;
END;
GO