/*
===============================================================================
Purpose:
    Retrieves consolidated sales and batch KPIs along with monthly, category,
    and status breakdowns strictly isolated for a single producer to populate
    the Producer Dashboard across two result sets.

Author:
    Tequio Backend Team

Parameters:
    @producerId : Unique identifier of the authenticated producer.
    @startDate  : Optional inclusive UTC start date filter for orders and batch
                  publications.
    @endDate    : Optional inclusive UTC end date filter for orders and batch
                  publications.

Business Rules Applied:
    - Uses READ UNCOMMITTED isolation so analytical aggregations do not block
      live transactional writes.
    - Rejects null or non-positive @producerId (error 50701) and inverted date
      ranges where @startDate > @endDate (error 50702).
    - Isolates all KPIs and breakdown rows from dbo.VW_ProducerSalesMetrics to
      @producerId, counting ConfirmedRevenue, PaidOrderCount, and
      SoldPackageCount exclusively from confirmed paid orders (PAID, PAGADO,
      COMPLETED, COMPLETADO, CONFIRMED, CONFIRMADO).
    - Preserves COLLATE DATABASE_DEFAULT on status comparisons and uses
      OPTION (RECOMPILE) to avoid parameter sniffing on optional date filters.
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
    FROM dbo.VW_ProducerSalesMetrics AS v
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