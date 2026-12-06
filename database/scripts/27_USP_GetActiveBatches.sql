/*
===============================================================================
Purpose:
    Queries the public catalog of active, non-expired batches for buyers,
    computing goal progress, remaining inventory, and minimum package price
    with optional category, delivery point, and text search filters.

Author:
    Tequio Backend Team

Parameters:
    @categoryId      : Optional filter matching the base product's category or
                       parent category.
    @search          : Optional substring filter matched against batch name,
                       batch description, base product name, or short
                       description.
    @deliveryPointId : Optional filter by delivery point identifier.

Business Rules Applied:
    - Exposes only batches with Status = 'Active', a future UTC deadline, an
      active base product, and an active delivery point.
    - Counts SoldQuantity exclusively from orders with confirmed payment
      statuses (PAID, PAGADO, COMPLETED, COMPLETADO, CONFIRMED, CONFIRMADO).
    - Orders by soonest deadline first (Deadline ASC) and uses OPTION
      (RECOMPILE) to avoid parameter sniffing across optional filters.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_GetActiveBatches
    @categoryId INT = NULL,
    @search NVARCHAR(150) = NULL,
    @deliveryPointId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @normalizedSearch NVARCHAR(150) = NULLIF(LTRIM(RTRIM(@search)), N'');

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
        bp.ShortDescription AS BaseProductShortDescription,
        bp.ImageUrl AS BaseProductImageUrl,
        bp.MeasurementUnit,
        pc.Id AS CategoryId,
        pc.Name AS CategoryName,
        u.Id AS ProducerId,
        LTRIM(RTRIM(CONCAT(u.FirstName, N' ', u.PaternalLastName, N' ', COALESCE(u.MaternalLastName, N'')))) AS ProducerName,
        dp.Id AS DeliveryPointId,
        dp.Name AS DeliveryPointName,
        dp.City AS DeliveryPointCity,
        dp.Neighborhood AS DeliveryPointNeighborhood
    FROM dbo.Batch AS b
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.ProductCategory AS pc
        ON pc.Id = bp.CategoryId
    INNER JOIN dbo.[User] AS u
        ON u.Id = b.ProducerId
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
    WHERE b.Status = N'Active'
        AND b.Deadline > @nowUtc
        AND bp.IsActive = 1
        AND dp.IsActive = 1
        AND (
            @categoryId IS NULL
            OR bp.CategoryId = @categoryId
            OR pc.ParentCategoryId = @categoryId
        )
        AND (
            @deliveryPointId IS NULL
            OR b.DeliveryPointId = @deliveryPointId
        )
        AND (
            @normalizedSearch IS NULL
            OR b.BatchName LIKE N'%' + @normalizedSearch + N'%'
            OR b.Description LIKE N'%' + @normalizedSearch + N'%'
            OR bp.Name LIKE N'%' + @normalizedSearch + N'%'
            OR bp.ShortDescription LIKE N'%' + @normalizedSearch + N'%'
        )
    ORDER BY
        b.Deadline ASC,
        b.PublicationDate DESC
    OPTION (RECOMPILE);
END;
GO