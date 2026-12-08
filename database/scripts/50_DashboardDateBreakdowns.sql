-- Apply timestamp bounds before aggregating into monthly chart buckets.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER FUNCTION dbo.UF_ProducerSalesMetrics(@startDate DATETIME, @endDate DATETIME)
RETURNS TABLE
AS RETURN (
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
    WHERE (@startDate IS NULL OR COALESCE(o.TransactionDate, b.PublicationDate) >= @startDate)
        AND (@endDate IS NULL OR COALESCE(o.TransactionDate, b.PublicationDate) <= @endDate)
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
    bob.BatchStatus
);
GO

CREATE OR ALTER VIEW dbo.VW_ProducerSalesMetrics
AS SELECT * FROM dbo.UF_ProducerSalesMetrics(NULL, NULL);
GO

CREATE OR ALTER PROCEDURE dbo.USP_GetProducerDashboard
    @producerId INT,
    @startDate DATETIME = NULL,
    @endDate DATETIME = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

    IF @producerId IS NULL
        OR @producerId <= 0
    BEGIN
        THROW 50701, N'El identificador del productor no es válido.', 1;
    END;

    IF @startDate IS NOT NULL
        AND @endDate IS NOT NULL
        AND @startDate > @endDate
    BEGIN
        THROW 50702, N'La fecha inicial no puede ser posterior a la fecha final.', 1;
    END;

    DECLARE @startPeriodDate DATE = CASE
        WHEN @startDate IS NOT NULL THEN DATEFROMPARTS(YEAR(@startDate), MONTH(@startDate), 1)
        ELSE NULL
    END;

    DECLARE @endPeriodDate DATE = CASE
        WHEN @endDate IS NOT NULL THEN DATEFROMPARTS(YEAR(@endDate), MONTH(@endDate), 1)
        ELSE NULL
    END;

    ;WITH ProducerPaidOrders AS (
        SELECT
            o.Id AS OrderId,
            o.TotalPaid,
            ISNULL(odSum.PackageQuantity, 0) AS PackageQuantity
        FROM dbo.[Order] AS o
        INNER JOIN dbo.Batch AS b
            ON b.Id = o.BatchId
        OUTER APPLY (
            SELECT
                SUM(od.Quantity) AS PackageQuantity
            FROM dbo.OrderDetail AS od
            WHERE od.OrderId = o.Id
        ) AS odSum
        WHERE b.ProducerId = @producerId
            AND UPPER(LTRIM(RTRIM(COALESCE(o.PaymentStatus, N'')))) COLLATE DATABASE_DEFAULT IN (
                N'PAID',
                N'PAGADO',
                N'COMPLETED',
                N'COMPLETADO',
                N'CONFIRMED',
                N'CONFIRMADO'
            )
            AND (@startDate IS NULL OR o.TransactionDate >= @startDate)
            AND (@endDate IS NULL OR o.TransactionDate <= @endDate)
    ),
    ProducerBatches AS (
        SELECT
            b.Id AS BatchId,
            UPPER(LTRIM(RTRIM(b.Status))) COLLATE DATABASE_DEFAULT AS NormalizedStatus
        FROM dbo.Batch AS b
        WHERE b.ProducerId = @producerId
            AND (@startDate IS NULL OR b.PublicationDate >= @startDate)
            AND (@endDate IS NULL OR b.PublicationDate <= @endDate)
    )
    SELECT
        @producerId AS ProducerId,
        CAST(ISNULL(sales.ConfirmedRevenue, 0.00) AS DECIMAL(18, 2)) AS ConfirmedRevenue,
        ISNULL(sales.PaidOrderCount, 0) AS PaidOrderCount,
        ISNULL(sales.SoldPackageCount, 0) AS SoldPackageCount,
        ISNULL(batches.TotalBatchCount, 0) AS TotalBatchCount,
        ISNULL(batches.ActiveBatchCount, 0) AS ActiveBatchCount,
        ISNULL(batches.ConfirmedBatchCount, 0) AS ConfirmedBatchCount,
        ISNULL(batches.CancelledBatchCount, 0) AS CancelledBatchCount
    FROM (
        SELECT
            SUM(ppo.TotalPaid) AS ConfirmedRevenue,
            COUNT(ppo.OrderId) AS PaidOrderCount,
            SUM(ppo.PackageQuantity) AS SoldPackageCount
        FROM ProducerPaidOrders AS ppo
    ) AS sales
    CROSS JOIN (
        SELECT
            COUNT(pb.BatchId) AS TotalBatchCount,
            COUNT(CASE WHEN pb.NormalizedStatus = N'ACTIVE' THEN 1 END) AS ActiveBatchCount,
            COUNT(CASE WHEN pb.NormalizedStatus = N'CONFIRMED' THEN 1 END) AS ConfirmedBatchCount,
            COUNT(CASE WHEN pb.NormalizedStatus IN (N'CANCELLED', N'CANCELED') THEN 1 END) AS CancelledBatchCount
        FROM ProducerBatches AS pb
    ) AS batches;

    SELECT
        v.ProducerId,
        v.PeriodYear,
        v.PeriodMonth,
        v.PeriodStartDate,
        v.CategoryId,
        v.CategoryName,
        v.BatchStatus,
        v.ConfirmedRevenue,
        v.PaidOrderCount,
        v.SoldPackageCount,
        v.TotalBatchCount,
        v.ActiveBatchCount,
        v.ConfirmedBatchCount,
        v.CancelledBatchCount
    FROM dbo.UF_ProducerSalesMetrics(@startDate, @endDate) AS v
    WHERE v.ProducerId = @producerId
        AND (@startPeriodDate IS NULL OR v.PeriodStartDate >= @startPeriodDate)
        AND (@endPeriodDate IS NULL OR v.PeriodStartDate <= @endPeriodDate)
    ORDER BY
        v.PeriodYear DESC,
        v.PeriodMonth DESC,
        v.CategoryName ASC,
        v.BatchStatus ASC
    OPTION (RECOMPILE);
END;
GO

CREATE OR ALTER FUNCTION dbo.UF_AdminGlobalMetrics(@startDate DATETIME, @endDate DATETIME)
RETURNS TABLE
AS RETURN (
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
    WHERE (@startDate IS NULL OR COALESCE(o.TransactionDate, b.PublicationDate) >= @startDate)
        AND (@endDate IS NULL OR COALESCE(o.TransactionDate, b.PublicationDate) <= @endDate)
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
    aus.TotalActiveUserCount
);
GO

CREATE OR ALTER VIEW dbo.VW_AdminGlobalMetrics
AS SELECT * FROM dbo.UF_AdminGlobalMetrics(NULL, NULL);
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
    FROM dbo.UF_AdminGlobalMetrics(@startDate, @endDate) AS v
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
