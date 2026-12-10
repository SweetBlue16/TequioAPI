/*
===============================================================================
Purpose:
    Retrieves filtered confirmed sales order history isolated by producer (or
    globally for administrators) formatted with standardized order folios and
    full participant names to feed PDF sales report generation.

Author:
    Tequio Backend Team

Parameters:
    @startDate  : Optional inclusive UTC start date filter on TransactionDate.
    @endDate    : Optional inclusive UTC end date filter on TransactionDate.
    @producerId : Optional producer identifier required when @isAdmin = 0.
    @isAdmin    : Flag granting global visibility across all producers when set
                  to 1 (defaults to 0).

Business Rules Applied:
- Uses READ UNCOMMITTED isolation so report generation does not contend
      with active checkout transactions.
- Rejects inverted date ranges (error 50702) and requires a positive
      @producerId for non-admin callers (error 50701) to prevent cross-producer
      data leakage.
- Includes only orders with confirmed payment status so failed or abandoned
      payment intents do not inflate sold packages or revenue totals.
- Formats order folios (ORD-000000) and participant full names using
      COLLATE DATABASE_DEFAULT, orders rows by TransactionDate descending, and
      uses OPTION (RECOMPILE) for optional date/scope filters.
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

CREATE OR ALTER PROCEDURE dbo.USP_GetSalesReport
    @startDate DATETIME = NULL,
    @endDate DATETIME = NULL,
    @producerId INT = NULL,
    @isAdmin BIT = 0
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

    IF ISNULL(@isAdmin, 0) = 0
        AND (@producerId IS NULL OR @producerId <= 0)
    BEGIN
        THROW 50701, N'El identificador del productor no es válido.', 1;
    END;

    SELECT
        o.Id AS OrderId,
        CONCAT(
            N'ORD-',
            RIGHT(
                CONCAT(N'000000', CAST(o.Id AS NVARCHAR(20))) COLLATE DATABASE_DEFAULT,
                6
            )
        ) COLLATE DATABASE_DEFAULT AS OrderFolio,
        o.TransactionDate,
        b.Id AS BatchId,
        b.BatchName,
        bp.Name AS BaseProductName,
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
        dp.Name AS DeliveryPointName,
        ISNULL(odSum.PackageCount, 0) AS PackageCount,
        CAST(o.TotalPaid AS DECIMAL(18, 2)) AS TotalPaid,
        o.PaymentStatus,
        o.DeliveryStatus
    FROM dbo.[Order] AS o
    INNER JOIN dbo.Batch AS b
        ON b.Id = o.BatchId
    INNER JOIN dbo.BaseProduct AS bp
        ON bp.Id = b.BaseProductId
    INNER JOIN dbo.DeliveryPoint AS dp
        ON dp.Id = b.DeliveryPointId
    INNER JOIN dbo.[User] AS prod
        ON prod.Id = b.ProducerId
    INNER JOIN dbo.[User] AS buyer
        ON buyer.Id = o.BuyerId
    OUTER APPLY (
        SELECT
            SUM(od.Quantity) AS PackageCount
        FROM dbo.OrderDetail AS od
        WHERE od.OrderId = o.Id
    ) AS odSum
    WHERE (ISNULL(@isAdmin, 0) = 1 OR b.ProducerId = @producerId)
        AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
            N'PAID',
            N'PAGADO',
            N'COMPLETED',
            N'COMPLETADO',
            N'CONFIRMED',
            N'CONFIRMADO'
        )
        AND (@startDate IS NULL OR o.TransactionDate >= @startDate)
        AND (@endDate IS NULL OR o.TransactionDate <= @endDate)
    ORDER BY
        o.TransactionDate DESC,
        o.Id DESC
    OPTION (RECOMPILE);
END;
GO