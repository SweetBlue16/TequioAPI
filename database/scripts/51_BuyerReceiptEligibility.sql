-- A receipt requires a confirmed campaign and its matched, persisted successful payment.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
CREATE OR ALTER VIEW dbo.VW_EligibleBuyerReceipt
AS
SELECT o.Id AS OrderId, o.BuyerId, o.TotalPaid, o.TransactionDate, b.BatchName
FROM dbo.[Order] o
INNER JOIN dbo.Batch b ON b.Id = o.BatchId
WHERE b.Status = N'Confirmed' AND o.PaymentStatus = N'Paid'
    AND NULLIF(o.PaymentReference, N'') IS NOT NULL
    AND EXISTS (
        SELECT 1 FROM dbo.Payment p
        WHERE p.OrderId = o.Id AND p.Status = N'Succeeded' AND p.PaymentIntentId = o.PaymentReference
    );
GO
CREATE OR ALTER PROCEDURE dbo.USP_GetOrdersByBuyer
    @buyerId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF @buyerId IS NULL
        OR @buyerId <= 0
    BEGIN
        THROW 50315, N'No se pudo identificar al comprador para consultar sus órdenes.', 1;
    END;

    SELECT
        o.Id AS OrderId,
        CONVERT(bit, IIF(receipt.OrderId IS NULL, 0, 1)) AS ReceiptAvailable,
        o.BatchId,
        b.BatchName,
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
    LEFT JOIN dbo.VW_EligibleBuyerReceipt receipt ON receipt.OrderId=o.Id
    INNER JOIN dbo.Batch AS b
        ON b.Id = o.BatchId
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.[User] AS u
        ON u.Id = b.ProducerId
    INNER JOIN dbo.DeliveryPoint AS dp
        ON dp.Id = b.DeliveryPointId
    WHERE o.BuyerId = @buyerId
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
    ORDER BY
        od.OrderId DESC,
        od.Id ASC;
END;
GO