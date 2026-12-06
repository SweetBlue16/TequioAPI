/*
===============================================================================
Purpose:
    Retrieves a paginated list of registered delivery points along with the
    total record count to support administrative and operational catalog views.

Author:
    Tequio Backend Team

Parameters:
    @pageIndex  : 1-based page number to retrieve (defaults to 1).
    @pageSize   : Maximum number of records per page (1 to 100, defaults to 10).
    @totalCount : Output parameter returning the total number of records in
                  dbo.DeliveryPoint.

Business Rules Applied:
    - Rejects out-of-range pagination values (@pageIndex < 1, @pageSize < 1,
      or @pageSize > 100) with error 50101 to prevent unbounded queries.
    - Orders results by Id descending so the most recently registered delivery
      points appear first.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_ListDeliveryPoint
    @pageIndex INT = 1,
    @pageSize INT = 10,
    @totalCount INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @pageIndex < 1
        OR @pageSize < 1
        OR @pageSize > 100
    BEGIN
        THROW 50101, N'Paginación inválida.', 1;
    END;

    SELECT @totalCount = COUNT(*)
    FROM dbo.DeliveryPoint;

    SELECT
        Id,
        Name,
        Street,
        Number,
        Neighborhood,
        ZipCode,
        City,
        [References],
        BusinessHours,
        Latitude,
        Longitude,
        IsActive,
        MunicipalityId
    FROM dbo.DeliveryPoint
    ORDER BY Id DESC
    OFFSET (CONVERT(BIGINT, @pageIndex) - 1) * @pageSize ROWS
    FETCH NEXT @pageSize ROWS ONLY;
END;
GO