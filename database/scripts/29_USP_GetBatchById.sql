/*
===============================================================================
Purpose:
    Retrieves complete detail for a single batch across two result sets:
    1) batch header with base product, producer, delivery point, and goal
    progress; 2) ordered list of closed packages belonging to the batch.

Author:
    Tequio Backend Team

Parameters:
    @batchId : Unique identifier of the requested batch.

Business Rules Applied:
    - Validates that @batchId is positive (50210) and that the batch exists
      (50211) before emitting the result sets expected by BatchDetailResponseDto.
    - Computes SoldQuantity and GoalPercentage strictly from confirmed paid
      orders and orders packages by ascending price.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_GetBatchById
    @batchId INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();

    IF @batchId IS NULL
        OR @batchId <= 0
    BEGIN
        THROW 50210, N'El identificador del lote no es válido.', 1;
    END;

    IF NOT EXISTS (
        SELECT 1
        FROM dbo.Batch AS b
        WHERE b.Id = @batchId
    )
    BEGIN
        THROW 50211, N'El lote solicitado no existe o ya no está disponible.', 1;
    END;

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
        u.Locality AS ProducerLocality,
        dp.Id AS DeliveryPointId,
        dp.Name AS DeliveryPointName,
        dp.Street AS DeliveryPointStreet,
        dp.Number AS DeliveryPointNumber,
        dp.Neighborhood AS DeliveryPointNeighborhood,
        dp.City AS DeliveryPointCity,
        dp.ZipCode AS DeliveryPointZipCode,
        dp.[References] AS DeliveryPointReferences,
        dp.BusinessHours AS DeliveryPointBusinessHours,
        dp.Latitude AS DeliveryPointLatitude,
        dp.Longitude AS DeliveryPointLongitude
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
            SUM(p.AvailableQuantity) AS TotalAvailableQuantity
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
    WHERE b.Id = @batchId;

    SELECT
        p.Id AS PackageId,
        p.BatchId,
        p.PackageName,
        p.Content,
        p.Price,
        p.AvailableQuantity
    FROM dbo.Package AS p
    WHERE p.BatchId = @batchId
    ORDER BY
        p.Price ASC,
        p.Id ASC;
END;
GO