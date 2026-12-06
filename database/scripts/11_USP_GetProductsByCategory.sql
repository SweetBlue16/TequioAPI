/*
===============================================================================
Purpose:
    Retrieves a paginated list of active base products belonging to a specific
    product category along with the total matching count for catalog browsing.

Author:
    Tequio Backend Team

Parameters:
    @categoryId : Unique identifier of the target product category.
    @pageIndex  : 0-based page index (>= 0).
    @pageSize   : Maximum number of products per page (1 to 100).
    @totalCount : Output parameter returning the total number of active
                  products in the requested category.

Business Rules Applied:
    - Rejects invalid pagination bounds with distinct error codes: 50009 for
      negative @pageIndex, 50010 for @pageSize <= 0, and 50011 for
      @pageSize > 100.
    - Exposes only active catalog items (IsActive = 1) in both the total count
      and the paginated result set.
    - Orders results deterministically by Id ascending for stable pagination.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_GetProductsByCategory
    @categoryId INT,
    @pageIndex INT,
    @pageSize INT,
    @totalCount INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @pageIndex < 0
    BEGIN
        ;THROW 50009, 'Validation Error: Page index cannot be negative.', 1;
    END;

    IF @pageSize <= 0
    BEGIN
        ;THROW 50010, 'Validation Error: Page size must be greater than zero.', 1;
    END;

    IF @pageSize > 100
    BEGIN
        ;THROW 50011, 'Validation Error: Page size cannot exceed 100 products.', 1;
    END;

    SELECT
        @totalCount = COUNT(Id)
    FROM dbo.BaseProduct
    WHERE CategoryId = @categoryId
        AND IsActive = 1;

    SELECT
        Id,
        ProducerId,
        CategoryId,
        Name,
        ShortDescription,
        ImageUrl,
        MeasurementUnit,
        IsActive
    FROM dbo.BaseProduct
    WHERE CategoryId = @categoryId
        AND IsActive = 1
    ORDER BY Id ASC
    OFFSET (@pageIndex * @pageSize) ROWS
    FETCH NEXT @pageSize ROWS ONLY;
END;
GO