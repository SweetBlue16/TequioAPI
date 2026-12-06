/*
===============================================================================
Purpose:
    Registers a new active base product in dbo.BaseProduct for an existing
    producer and returns the generated identity value as NewProductId.

Author:
    Tequio Backend Team

Parameters:
    @producerId       : Unique identifier of the producer creating the product.
    @categoryId       : Unique identifier of the product category.
    @name             : Product display name (trimmed before storage).
    @shortDescription : Brief product description (trimmed before storage).
    @imageUrl         : Optional public URL for the product image.
    @measurementUnit  : Measurement unit (e.g., kg, L, piece; trimmed).

Business Rules Applied:
    - Verifies that @producerId belongs to an existing user with producer
      privileges (RoleId = 2), throwing error 50012 otherwise.
    - Verifies that @categoryId exists in dbo.ProductCategory, throwing error
      50013 otherwise.
    - Prevents duplicate active product names for the same producer using
      case-insensitive, trimmed comparison, throwing error 50014 on conflict.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_CreateBaseProduct
    @producerId INT,
    @categoryId INT,
    @name NVARCHAR(150),
    @shortDescription NVARCHAR(255),
    @imageUrl NVARCHAR(500) = NULL,
    @measurementUnit NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (
        SELECT 1
        FROM dbo.[User]
        WHERE Id = @producerId
            AND RoleId = 2
    )
    BEGIN
        ;THROW 50012, 'Validation Error: Producer does not exist or lacks producer privileges.', 1;
    END;

    IF NOT EXISTS (
        SELECT 1
        FROM dbo.ProductCategory
        WHERE Id = @categoryId
    )
    BEGIN
        ;THROW 50013, 'Validation Error: The specified category does not exist.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM dbo.BaseProduct
        WHERE ProducerId = @producerId
            AND LOWER(TRIM(Name)) = LOWER(TRIM(@name))
            AND IsActive = 1
    )
    BEGIN
        ;THROW 50014, 'Validation Error: An active product with the same name already exists for this producer.', 1;
    END;

    INSERT INTO dbo.BaseProduct (
        ProducerId,
        CategoryId,
        Name,
        ShortDescription,
        ImageUrl,
        MeasurementUnit,
        IsActive
    )
    VALUES (
        @producerId,
        @categoryId,
        TRIM(@name),
        TRIM(@shortDescription),
        @imageUrl,
        TRIM(@measurementUnit),
        1
    );

    SELECT SCOPE_IDENTITY() AS NewProductId;
END;
GO