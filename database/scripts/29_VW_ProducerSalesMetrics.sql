SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

-- ==============================================================================
-- VIEW: dbo.VW_ProducerSalesMetrics
-- DESCRIPTION: Exposes aggregated sales and batch metrics per producer grouped
--              by period (year/month), product category, and batch status.
-- ==============================================================================
CREATE OR ALTER VIEW dbo.VW_ProducerSalesMetrics
AS
WITH OrderPackageSummary AS (
    SELECT
        od.OrderId,
        SUM(od.Quantity) AS PackageQuantity
    FROM dbo.OrderDetail AS od
    GROUP BY
        od.OrderId
),
BatchOrderBase AS (
    SELECT
        b.ProducerId,
        b.Id AS BatchId,
        b.Status AS BatchStatus,
        bp.CategoryId,
        pc.Name AS CategoryName,
        YEAR(COALESCE(o.TransactionDate, b.PublicationDate)) AS PeriodYear,
        MONTH(COALESCE(o.TransactionDate, b.PublicationDate)) AS PeriodMonth,
        o.Id AS OrderId,
        CASE
            WHEN UPPER(LTRIM(RTRIM(COALESCE(o.PaymentStatus, N'')))) COLLATE DATABASE_DEFAULT IN (
                N'PAID',
                N'PAGADO',
                N'COMPLETED',
                N'COMPLETADO',
                N'CONFIRMED',
                N'CONFIRMADO'
            ) THEN 1
            ELSE 0
        END AS IsPaidOrder,
        ISNULL(o.TotalPaid, 0.00) AS TotalPaid,
        ISNULL(ops.PackageQuantity, 0) AS PackageQuantity
    FROM dbo.Batch AS b
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.ProductCategory AS pc
        ON pc.Id = bp.CategoryId
    LEFT JOIN dbo.[Order] AS o
        ON o.BatchId = b.Id
    LEFT JOIN OrderPackageSummary AS ops
        ON ops.OrderId = o.Id
)
SELECT
    bob.ProducerId,
    bob.PeriodYear,
    bob.PeriodMonth,
    DATEFROMPARTS(bob.PeriodYear, bob.PeriodMonth, 1) AS PeriodStartDate,
    bob.CategoryId,
    bob.CategoryName,
    bob.BatchStatus,
    CAST(
        ISNULL(SUM(CASE WHEN bob.IsPaidOrder = 1 THEN bob.TotalPaid ELSE 0.00 END), 0.00)
        AS DECIMAL(18, 2)
    ) AS ConfirmedRevenue,
    COUNT(DISTINCT CASE WHEN bob.IsPaidOrder = 1 THEN bob.OrderId END) AS PaidOrderCount,
    ISNULL(SUM(CASE WHEN bob.IsPaidOrder = 1 THEN bob.PackageQuantity ELSE 0 END), 0) AS SoldPackageCount,
    COUNT(DISTINCT bob.BatchId) AS TotalBatchCount,
    COUNT(
        DISTINCT CASE
            WHEN UPPER(LTRIM(RTRIM(bob.BatchStatus))) COLLATE DATABASE_DEFAULT = N'ACTIVE'
                THEN bob.BatchId
        END
    ) AS ActiveBatchCount,
    COUNT(
        DISTINCT CASE
            WHEN UPPER(LTRIM(RTRIM(bob.BatchStatus))) COLLATE DATABASE_DEFAULT = N'CONFIRMED'
                THEN bob.BatchId
        END
    ) AS ConfirmedBatchCount,
    COUNT(
        DISTINCT CASE
            WHEN UPPER(LTRIM(RTRIM(bob.BatchStatus))) COLLATE DATABASE_DEFAULT IN (N'CANCELLED', N'CANCELED')
                THEN bob.BatchId
        END
    ) AS CancelledBatchCount
FROM BatchOrderBase AS bob
GROUP BY
    bob.ProducerId,
    bob.PeriodYear,
    bob.PeriodMonth,
    bob.CategoryId,
    bob.CategoryName,
    bob.BatchStatus;
GO