/*
===============================================================================
Purpose:
    Retrieves a paginated list of active base products owned by a specific
    producer along with the total active product count for catalog management.

Author:
    Tequio Backend Team

Parameters:
    @producerId : Unique identifier of the producer owning the products.
    @pageIndex  : 0-based page index (>= 0).
    @pageSize   : Maximum number of products per page (1 to 100).
    @totalCount : Output parameter returning the producer's total active
                  base product count.

Business Rules Applied:
    - Rejects invalid pagination bounds with distinct error codes: 50006 for
      negative @pageIndex, 50007 for @pageSize <= 0, and 50008 for
      @pageSize > 100.
    - Filters strictly by ProducerId = @producerId and IsActive = 1 so
      soft-deleted products are excluded from both the count and the page.
    - Orders results deterministically by Id ascending for stable pagination.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_GetProductsFromProducer
    @producerId INT,
    @pageIndex INT,
    @pageSize INT,
    @totalCount INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @pageIndex < 0
    BEGIN
        ;THROW 50006, 'Validation Error: Page index cannot be negative.', 1;
    END;

    IF @pageSize <= 0
    BEGIN
        ;THROW 50007, 'Validation Error: Page size must be greater than zero.', 1;
    END;

    IF @pageSize > 100
    BEGIN
        ;THROW 50008, 'Validation Error: Page size cannot exceed 100 products.', 1;
    END;

    SELECT
        @totalCount = COUNT(Id)
    FROM dbo.BaseProduct
    WHERE ProducerId = @producerId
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
    WHERE ProducerId = @producerId
        AND IsActive = 1
    ORDER BY Id ASC
    OFFSET (@pageIndex * @pageSize) ROWS
    FETCH NEXT @pageSize ROWS ONLY;
END;
GO