/*
===============================================================================
Purpose:
    Exposes denormalized batch delivery manifest line items joining batch,
    base product, delivery point, producer, buyer, order, package, and
    physical delivery validation data to support operational Excel exports.

Author:
    Tequio Backend Team

Business Rules Applied:
    - Formats standardized order folios (ORD-000000), full delivery point
      addresses, and producer/buyer full names using COLLATE DATABASE_DEFAULT
      to prevent collation mismatches with DeliveryPoint.City.
    - Computes LineSubtotal per order detail row and resolves
      DeliveryValidationDate from Order.DeliveryValidationDate with fallback to
      DeliveryValidation.ValidatedAt.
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

CREATE OR ALTER VIEW dbo.VW_BatchDeliveryManifest
AS
SELECT
    b.Id AS BatchId,
    b.BatchName,
    b.Status AS BatchStatus,
    b.Deadline AS BatchDeadline,
    b.MinimumGoal AS BatchMinimumGoal,
    bp.Name AS BaseProductName,
    bp.MeasurementUnit,
    dp.Id AS DeliveryPointId,
    dp.Name AS DeliveryPointName,
    LTRIM(
        RTRIM(
            CONCAT(
                dp.Street COLLATE DATABASE_DEFAULT,
                N' ',
                dp.Number COLLATE DATABASE_DEFAULT,
                N', ',
                dp.Neighborhood COLLATE DATABASE_DEFAULT,
                N', ',
                dp.City COLLATE DATABASE_DEFAULT,
                N', CP ',
                dp.ZipCode COLLATE DATABASE_DEFAULT
            )
        )
    ) COLLATE DATABASE_DEFAULT AS DeliveryPointAddress,
    dp.City COLLATE DATABASE_DEFAULT AS DeliveryPointCity,
    dp.BusinessHours AS DeliveryPointBusinessHours,
    b.ProducerId,
    LTRIM(
        RTRIM(
            CONCAT(
                prod.FirstName COLLATE DATABASE_DEFAULT,
                N' ',
                prod.PaternalLastName COLLATE DATABASE_DEFAULT,
                CASE
                    WHEN NULLIF(LTRIM(RTRIM(prod.MaternalLastName)), N'') IS NOT NULL
                        THEN CONCAT(N' ', LTRIM(RTRIM(prod.MaternalLastName)) COLLATE DATABASE_DEFAULT)
                    ELSE N''
                END
            )
        )
    ) COLLATE DATABASE_DEFAULT AS ProducerFullName,
    prod.Email AS ProducerEmail,
    prod.PhoneNumber AS ProducerPhoneNumber,
    o.Id AS OrderId,
    CONCAT(
        N'ORD-',
        RIGHT(
            CONCAT(N'000000', CAST(o.Id AS NVARCHAR(20))) COLLATE DATABASE_DEFAULT,
            6
        )
    ) COLLATE DATABASE_DEFAULT AS OrderFolio,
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
    buyer.Email AS BuyerEmail,
    buyer.PhoneNumber AS BuyerPhoneNumber,
    o.TransactionDate,
    od.Id AS OrderDetailId,
    p.Id AS PackageId,
    p.PackageName,
    p.Content AS PackageContent,
    od.Quantity,
    od.UnitPrice,
    CAST(od.Quantity * od.UnitPrice AS DECIMAL(18, 2)) AS LineSubtotal,
    o.TotalPaid AS OrderTotalPaid,
    o.PaymentStatus,
    o.DeliveryStatus,
    o.DeliveryCode,
    COALESCE(o.DeliveryValidationDate, dv.ValidatedAt) AS DeliveryValidationDate
FROM dbo.Batch AS b
INNER JOIN dbo.BaseProduct AS bp
    ON bp.Id = b.BaseProductId
INNER JOIN dbo.DeliveryPoint AS dp
    ON dp.Id = b.DeliveryPointId
INNER JOIN dbo.[User] AS prod
    ON prod.Id = b.ProducerId
INNER JOIN dbo.[Order] AS o
    ON o.BatchId = b.Id
INNER JOIN dbo.[User] AS buyer
    ON buyer.Id = o.BuyerId
INNER JOIN dbo.OrderDetail AS od
    ON od.OrderId = o.Id
INNER JOIN dbo.Package AS p
    ON p.Id = od.PackageId
LEFT JOIN dbo.DeliveryValidation AS dv
    ON dv.OrderId = o.Id;
GO