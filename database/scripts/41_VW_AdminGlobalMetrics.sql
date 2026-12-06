/*
===============================================================================
Purpose:
    Exposes platform-wide transactional volume, order payment/delivery status
    breakdowns, batch lifecycle counts, and verified user totals by role
    grouped by calendar month and product category for the admin dashboard.

Author:
    Tequio Backend Team

Business Rules Applied:
    - Computes ConfirmedTransactionVolume and SoldPackageCount strictly from
      confirmed paid orders while separately tracking pending and
      cancelled/failed/refunded orders as well as delivered vs pending pickups.
    - Derives reporting periods from Order.TransactionDate with fallback to
      Batch.PublicationDate and pre-aggregates OrderDetail quantities per
      OrderId to prevent revenue double-counting.
    - Counts platform users across roles (1 = Buyer, 2 = Producer, 3 = Admin,
      4 = MasterAdmin) filtering strictly by IsVerified = 1, and preserves
      COLLATE DATABASE_DEFAULT on status comparisons.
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

CREATE OR ALTER VIEW dbo.VW_AdminGlobalMetrics
AS
WITH OrderPackageSummary AS (
    SELECT
        od.OrderId,
        SUM(od.Quantity) AS PackageQuantity
    FROM dbo.OrderDetail AS od
    GROUP BY
        od.OrderId
),
PlatformOrderBase AS (
    SELECT
        YEAR(COALESCE(o.TransactionDate, b.PublicationDate)) AS PeriodYear,
        MONTH(COALESCE(o.TransactionDate, b.PublicationDate)) AS PeriodMonth,
        bp.CategoryId,
        pc.ParentCategoryId,
        pc.Name AS CategoryName,
        b.Id AS BatchId,
        b.Status AS BatchStatus,
        o.Id AS OrderId,
        ISNULL(o.TotalPaid, 0.00) AS TotalPaid,
        UPPER(LTRIM(RTRIM(COALESCE(o.PaymentStatus, N'')))) COLLATE DATABASE_DEFAULT AS NormalizedPaymentStatus,
        UPPER(LTRIM(RTRIM(COALESCE(o.DeliveryStatus, N'')))) COLLATE DATABASE_DEFAULT AS NormalizedDeliveryStatus,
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
),
ActiveUserSummary AS (
    SELECT
        COUNT(CASE WHEN u.RoleId = 1 THEN 1 END) AS ActiveBuyerCount,
        COUNT(CASE WHEN u.RoleId = 2 THEN 1 END) AS ActiveProducerCount,
        COUNT(CASE WHEN u.RoleId = 3 THEN 1 END) AS ActiveAdminCount,
        COUNT(CASE WHEN u.RoleId = 4 THEN 1 END) AS ActiveMasterAdminCount,
        COUNT(u.Id) AS TotalActiveUserCount
    FROM dbo.[User] AS u
    WHERE u.IsVerified = 1
)
SELECT
    pob.PeriodYear,
    pob.PeriodMonth,
    DATEFROMPARTS(pob.PeriodYear, pob.PeriodMonth, 1) AS PeriodStartDate,
    pob.CategoryId,
    pob.ParentCategoryId,
    pob.CategoryName,
    CAST(
        ISNULL(
            SUM(
                CASE
                    WHEN pob.NormalizedPaymentStatus IN (
                        N'PAID',
                        N'PAGADO',
                        N'COMPLETED',
                        N'COMPLETADO',
                        N'CONFIRMED',
                        N'CONFIRMADO'
                    ) THEN pob.TotalPaid
                    ELSE 0.00
                END
            ),
            0.00
        )
        AS DECIMAL(18, 2)
    ) AS ConfirmedTransactionVolume,
    COUNT(DISTINCT pob.OrderId) AS TotalOrderCount,
    COUNT(
        DISTINCT CASE
            WHEN pob.NormalizedPaymentStatus IN (
                N'PAID',
                N'PAGADO',
                N'COMPLETED',
                N'COMPLETADO',
                N'CONFIRMED',
                N'CONFIRMADO'
            ) THEN pob.OrderId
        END
    ) AS PaidOrderCount,
    COUNT(
        DISTINCT CASE
            WHEN pob.NormalizedPaymentStatus IN (N'PENDING', N'PENDIENTE')
                THEN pob.OrderId
        END
    ) AS PendingPaymentOrderCount,
    COUNT(
        DISTINCT CASE
            WHEN pob.NormalizedPaymentStatus IN (
                N'CANCELLED',
                N'CANCELED',
                N'CANCELADO',
                N'FAILED',
                N'FALLIDO',
                N'REFUNDED',
                N'REEMBOLSADO'
            ) THEN pob.OrderId
        END
    ) AS CancelledOrFailedPaymentOrderCount,
    COUNT(
        DISTINCT CASE
            WHEN pob.NormalizedDeliveryStatus IN (N'DELIVERED', N'ENTREGADO', N'COMPLETED', N'COMPLETADO')
                THEN pob.OrderId
        END
    ) AS DeliveredOrderCount,
    COUNT(
        DISTINCT CASE
            WHEN pob.NormalizedDeliveryStatus IN (N'PENDING', N'PENDIENTE')
                THEN pob.OrderId
        END
    ) AS PendingDeliveryOrderCount,
    ISNULL(
        SUM(
            CASE
                WHEN pob.NormalizedPaymentStatus IN (
                    N'PAID',
                    N'PAGADO',
                    N'COMPLETED',
                    N'COMPLETADO',
                    N'CONFIRMED',
                    N'CONFIRMADO'
                ) THEN pob.PackageQuantity
                ELSE 0
            END
        ),
        0
    ) AS SoldPackageCount,
    COUNT(DISTINCT pob.BatchId) AS TotalBatchCount,
    COUNT(
        DISTINCT CASE
            WHEN UPPER(LTRIM(RTRIM(pob.BatchStatus))) COLLATE DATABASE_DEFAULT = N'ACTIVE'
                THEN pob.BatchId
        END
    ) AS ActiveBatchCount,
    COUNT(
        DISTINCT CASE
            WHEN UPPER(LTRIM(RTRIM(pob.BatchStatus))) COLLATE DATABASE_DEFAULT = N'CONFIRMED'
                THEN pob.BatchId
        END
    ) AS ConfirmedBatchCount,
    COUNT(
        DISTINCT CASE
            WHEN UPPER(LTRIM(RTRIM(pob.BatchStatus))) COLLATE DATABASE_DEFAULT IN (N'CANCELLED', N'CANCELED')
                THEN pob.BatchId
        END
    ) AS CancelledBatchCount,
    aus.ActiveBuyerCount,
    aus.ActiveProducerCount,
    aus.ActiveAdminCount,
    aus.ActiveMasterAdminCount,
    aus.TotalActiveUserCount
FROM PlatformOrderBase AS pob
CROSS JOIN ActiveUserSummary AS aus
GROUP BY
    pob.PeriodYear,
    pob.PeriodMonth,
    pob.CategoryId,
    pob.ParentCategoryId,
    pob.CategoryName,
    aus.ActiveBuyerCount,
    aus.ActiveProducerCount,
    aus.ActiveAdminCount,
    aus.ActiveMasterAdminCount,
    aus.TotalActiveUserCount;
GO