/*
===============================================================================
Purpose:
    Retrieves platform-wide KPIs, monthly/category metric breakdowns from
    dbo.VW_AdminGlobalMetrics, and user counts grouped by role across three
    result sets to power the Administrator Dashboard.

Author:
    Tequio Backend Team

Parameters:
    @startDate  : Optional inclusive UTC start date filter for orders and batch
                  publications.
    @endDate    : Optional inclusive UTC end date filter for orders and batch
                  publications.
    @categoryId : Optional category filter matching either a direct category or
                  a parent category.

Business Rules Applied:
    - Uses READ UNCOMMITTED isolation to avoid blocking transactional traffic
      during platform-wide aggregations.
    - Rejects inverted date ranges (error 50702) and non-positive category
      identifiers (error 50703).
    - Computes ConfirmedTransactionVolume and SoldPackageCount strictly from
      confirmed paid orders while breaking down pending, failed/cancelled, and
      delivered order counts alongside verified user counts per role.
    - Preserves COLLATE DATABASE_DEFAULT on status comparisons and uses
      OPTION (RECOMPILE) for optional filter plans.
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

CREATE OR ALTER PROCEDURE dbo.USP_GetAdminDashboard
    @startDate DATETIME = NULL,
    @endDate DATETIME = NULL,
    @categoryId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

    IF @startDate IS NOT NULL
        AND @endDate IS NOT NULL
        AND @startDate > @endDate
    BEGIN
        THROW 50702, N'La fecha inicial no puede ser posterior a la fecha final.', 1;
    END;

    IF @categoryId IS NOT NULL
        AND @categoryId <= 0
    BEGIN
        THROW 50703, N'El identificador de la categoría no es válido.', 1;
    END;

    DECLARE @startPeriodDate DATE = CASE
        WHEN @startDate IS NOT NULL THEN DATEFROMPARTS(YEAR(@startDate), MONTH(@startDate), 1)
        ELSE NULL
    END;

    DECLARE @endPeriodDate DATE = CASE
        WHEN @endDate IS NOT NULL THEN DATEFROMPARTS(YEAR(@endDate), MONTH(@endDate), 1)
        ELSE NULL
    END;

    ;WITH FilteredOrders AS (
        SELECT
            o.Id AS OrderId,
            o.TotalPaid,
            UPPER(LTRIM(RTRIM(COALESCE(o.PaymentStatus, N'')))) COLLATE DATABASE_DEFAULT AS NormalizedPaymentStatus,
            UPPER(LTRIM(RTRIM(COALESCE(o.DeliveryStatus, N'')))) COLLATE DATABASE_DEFAULT AS NormalizedDeliveryStatus,
            ISNULL(odSum.PackageQuantity, 0) AS PackageQuantity
        FROM dbo.[Order] AS o
        INNER JOIN dbo.Batch AS b
            ON b.Id = o.BatchId
        INNER JOIN dbo.BaseProduct AS bp
            ON bp.Id = b.BaseProductId
        INNER JOIN dbo.ProductCategory AS pc
            ON pc.Id = bp.CategoryId
        OUTER APPLY (
            SELECT
                SUM(od.Quantity) AS PackageQuantity
            FROM dbo.OrderDetail AS od
            WHERE od.OrderId = o.Id
        ) AS odSum
        WHERE (@startDate IS NULL OR o.TransactionDate >= @startDate)
            AND (@endDate IS NULL OR o.TransactionDate <= @endDate)
            AND (
                @categoryId IS NULL
                OR bp.CategoryId = @categoryId
                OR pc.ParentCategoryId = @categoryId
            )
    ),
    FilteredBatches AS (
        SELECT
            b.Id AS BatchId,
            UPPER(LTRIM(RTRIM(b.Status))) COLLATE DATABASE_DEFAULT AS NormalizedStatus
        FROM dbo.Batch AS b
        INNER JOIN dbo.BaseProduct AS bp
            ON bp.Id = b.BaseProductId
        INNER JOIN dbo.ProductCategory AS pc
            ON pc.Id = bp.CategoryId
        WHERE (@startDate IS NULL OR b.PublicationDate >= @startDate)
            AND (@endDate IS NULL OR b.PublicationDate <= @endDate)
            AND (
                @categoryId IS NULL
                OR bp.CategoryId = @categoryId
                OR pc.ParentCategoryId = @categoryId
            )
    ),
    ActiveUsers AS (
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
        CAST(ISNULL(orders.ConfirmedTransactionVolume, 0.00) AS DECIMAL(18, 2)) AS ConfirmedTransactionVolume,
        ISNULL(orders.TotalOrderCount, 0) AS TotalOrderCount,
        ISNULL(orders.PaidOrderCount, 0) AS PaidOrderCount,
        ISNULL(orders.PendingPaymentOrderCount, 0) AS PendingPaymentOrderCount,
        ISNULL(orders.CancelledOrFailedPaymentOrderCount, 0) AS CancelledOrFailedPaymentOrderCount,
        ISNULL(orders.DeliveredOrderCount, 0) AS DeliveredOrderCount,
        ISNULL(orders.PendingDeliveryOrderCount, 0) AS PendingDeliveryOrderCount,
        ISNULL(orders.SoldPackageCount, 0) AS SoldPackageCount,
        ISNULL(batches.TotalBatchCount, 0) AS TotalBatchCount,
        ISNULL(batches.ActiveBatchCount, 0) AS ActiveBatchCount,
        ISNULL(batches.ConfirmedBatchCount, 0) AS ConfirmedBatchCount,
        ISNULL(batches.CancelledBatchCount, 0) AS CancelledBatchCount,
        users.ActiveBuyerCount,
        users.ActiveProducerCount,
        users.ActiveAdminCount,
        users.ActiveMasterAdminCount,
        users.TotalActiveUserCount
    FROM (
        SELECT
            SUM(
                CASE
                    WHEN fo.NormalizedPaymentStatus IN (
                        N'PAID',
                        N'PAGADO',
                        N'COMPLETED',
                        N'COMPLETADO',
                        N'CONFIRMED',
                        N'CONFIRMADO'
                    ) THEN fo.TotalPaid
                    ELSE 0.00
                END
            ) AS ConfirmedTransactionVolume,
            COUNT(fo.OrderId) AS TotalOrderCount,
            COUNT(
                CASE
                    WHEN fo.NormalizedPaymentStatus IN (
                        N'PAID',
                        N'PAGADO',
                        N'COMPLETED',
                        N'COMPLETADO',
                        N'CONFIRMED',
                        N'CONFIRMADO'
                    ) THEN 1
                END
            ) AS PaidOrderCount,
            COUNT(CASE WHEN fo.NormalizedPaymentStatus IN (N'PENDING', N'PENDIENTE') THEN 1 END) AS PendingPaymentOrderCount,
            COUNT(
                CASE
                    WHEN fo.NormalizedPaymentStatus IN (
                        N'CANCELLED',
                        N'CANCELED',
                        N'CANCELADO',
                        N'FAILED',
                        N'FALLIDO',
                        N'REFUNDED',
                        N'REEMBOLSADO'
                    ) THEN 1
                END
            ) AS CancelledOrFailedPaymentOrderCount,
            COUNT(
                CASE
                    WHEN fo.NormalizedDeliveryStatus IN (N'DELIVERED', N'ENTREGADO', N'COMPLETED', N'COMPLETADO')
                        THEN 1
                END
            ) AS DeliveredOrderCount,
            COUNT(CASE WHEN fo.NormalizedDeliveryStatus IN (N'PENDING', N'PENDIENTE') THEN 1 END) AS PendingDeliveryOrderCount,
            SUM(
                CASE
                    WHEN fo.NormalizedPaymentStatus IN (
                        N'PAID',
                        N'PAGADO',
                        N'COMPLETED',
                        N'COMPLETADO',
                        N'CONFIRMED',
                        N'CONFIRMADO'
                    ) THEN fo.PackageQuantity
                    ELSE 0
                END
            ) AS SoldPackageCount
        FROM FilteredOrders AS fo
    ) AS orders
    CROSS JOIN (
        SELECT
            COUNT(fb.BatchId) AS TotalBatchCount,
            COUNT(CASE WHEN fb.NormalizedStatus = N'ACTIVE' THEN 1 END) AS ActiveBatchCount,
            COUNT(CASE WHEN fb.NormalizedStatus = N'CONFIRMED' THEN 1 END) AS ConfirmedBatchCount,
            COUNT(CASE WHEN fb.NormalizedStatus IN (N'CANCELLED', N'CANCELED') THEN 1 END) AS CancelledBatchCount
        FROM FilteredBatches AS fb
    ) AS batches
    CROSS JOIN ActiveUsers AS users;

    SELECT
        v.PeriodYear,
        v.PeriodMonth,
        v.PeriodStartDate,
        v.CategoryId,
        v.CategoryName,
        v.ConfirmedTransactionVolume,
        v.TotalOrderCount,
        v.PaidOrderCount,
        v.PendingPaymentOrderCount,
        v.CancelledOrFailedPaymentOrderCount,
        v.DeliveredOrderCount,
        v.PendingDeliveryOrderCount,
        v.SoldPackageCount,
        v.TotalBatchCount,
        v.ActiveBatchCount,
        v.ConfirmedBatchCount,
        v.CancelledBatchCount
    FROM dbo.VW_AdminGlobalMetrics AS v
    WHERE (@startPeriodDate IS NULL OR v.PeriodStartDate >= @startPeriodDate)
        AND (@endPeriodDate IS NULL OR v.PeriodStartDate <= @endPeriodDate)
        AND (
            @categoryId IS NULL
            OR v.CategoryId = @categoryId
            OR v.ParentCategoryId = @categoryId
        )
    ORDER BY
        v.PeriodYear DESC,
        v.PeriodMonth DESC,
        v.CategoryName ASC
    OPTION (RECOMPILE);

    SELECT
        r.Id AS RoleId,
        r.Name AS RoleName,
        COUNT(CASE WHEN u.IsVerified = 1 THEN u.Id END) AS ActiveUserCount,
        COUNT(u.Id) AS TotalUserCount
    FROM dbo.[Role] AS r
    LEFT JOIN dbo.[User] AS u
        ON u.RoleId = r.Id
    GROUP BY
        r.Id,
        r.Name
    ORDER BY
        r.Id ASC;
END;
GO