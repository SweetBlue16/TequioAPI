/*
===============================================================================
Purpose:
    Retrieves a paginated list of all batches published by a specific producer
    (across all statuses) along with confirmed sales progress, goal percentage,
    and available inventory.

Author:
    Tequio Backend Team

Parameters:
    @producerId : Unique identifier of the producer owning the batches.
    @pageIndex  : 0-based page index (>= 0).
    @pageSize   : Maximum number of batches per page (1 to 100).
    @totalCount : Output parameter returning the producer's total batch count.

Business Rules Applied:
    - Enforces valid pagination bounds (@pageIndex >= 0, 1 <= @pageSize <= 100)
      throwing specific error codes (50213, 50214, 50215).
    - Computes SoldQuantity and GoalPercentage strictly from confirmed paid
      orders and sorts batches by publication date descending.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_GetBatchesByProducer
    @producerId INT,
    @pageIndex INT,
    @pageSize INT,
    @totalCount INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @pageIndex < 0
    BEGIN
        THROW 50213, N'Validation Error: Page index cannot be negative.', 1;
    END;

    IF @pageSize <= 0
    BEGIN
        THROW 50214, N'Validation Error: Page size must be greater than zero.', 1;
    END;

    IF @pageSize > 100
    BEGIN
        THROW 50215, N'Validation Error: Page size cannot exceed 100 batches.', 1;
    END;

    SELECT
        @totalCount = COUNT(b.Id)
    FROM dbo.Batch AS b
    WHERE b.ProducerId = @producerId;

    SELECT
        b.Id AS BatchId,
        b.BatchName,
        b.Description,
        b.MinimumGoal,
        ISNULL(sold.SoldQuantity, 0) AS SoldQuantity,
        CAST(
            CASE
                WHEN b.MinimumGoal IS NULL OR b.MinimumGoal <= 0 THEN 0.00
                ELSE ROUND(
                    (CAST(ISNULL(sold.SoldQuantity, 0) AS DECIMAL(18, 2)) * 100.00)
                    / NULLIF(CAST(b.MinimumGoal AS DECIMAL(18, 2)), 0.00),
                    2
                )
            END
            AS DECIMAL(10, 2)
        ) AS GoalPercentage,
        ISNULL(pkg.TotalAvailableQuantity, 0) AS TotalAvailableQuantity,
        ISNULL(pkg.PackageCount, 0) AS PackageCount,
        pkg.MinPackagePrice,
        b.Deadline,
        b.Status,
        b.PublicationDate,
        bp.Id AS BaseProductId,
        bp.Name AS BaseProductName,
        bp.ImageUrl AS BaseProductImageUrl,
        bp.MeasurementUnit,
        dp.Id AS DeliveryPointId,
        dp.Name AS DeliveryPointName,
        dp.City AS DeliveryPointCity,
        dp.Neighborhood AS DeliveryPointNeighborhood
    FROM dbo.Batch AS b
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.DeliveryPoint AS dp
        ON dp.Id = b.DeliveryPointId
    OUTER APPLY (
        SELECT
            SUM(p.AvailableQuantity) AS TotalAvailableQuantity,
            COUNT(p.Id) AS PackageCount,
            MIN(p.Price) AS MinPackagePrice
        FROM dbo.Package AS p
        WHERE p.BatchId = b.Id
    ) AS pkg
    OUTER APPLY (
        SELECT
            SUM(od.Quantity) AS SoldQuantity
        FROM dbo.[Order] AS o
        INNER JOIN dbo.OrderDetail AS od
            ON od.OrderId = o.Id
        WHERE o.BatchId = b.Id
            AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
                N'PAID',
                N'PAGADO',
                N'COMPLETED',
                N'COMPLETADO',
                N'CONFIRMED',
                N'CONFIRMADO'
            )
    ) AS sold
    WHERE b.ProducerId = @producerId
    ORDER BY
        b.PublicationDate DESC,
        b.Id DESC
    OFFSET (@pageIndex * @pageSize) ROWS
    FETCH NEXT @pageSize ROWS ONLY
    OPTION (RECOMPILE);
END;
GO