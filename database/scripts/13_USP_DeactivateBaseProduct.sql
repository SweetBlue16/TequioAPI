/*
===============================================================================
Purpose:
    Performs a logical deactivation (IsActive = 0) of a base product owned by a
    producer inside an atomic transaction, returning IsSuccess = 1 on success.

Author:
    Tequio Backend Team

Parameters:
    @productId  : Unique identifier of the base product to deactivate.
    @producerId : Unique identifier of the producer requesting deactivation.

Business Rules Applied:
    - Locks the target row in dbo.BaseProduct with UPDLOCK, HOLDLOCK to prevent
      concurrent batch creation or state changes during validation.
    - Verifies product existence and ownership (error 50015) and rejects
      products that are already inactive (error 50016).
    - Blocks deactivation (error 50017) if the product has any associated batch
      in Draft, Active, or Confirmed status.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_DeactivateBaseProduct
    @productId INT,
    @producerId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.BaseProduct WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @productId
                AND ProducerId = @producerId
        )
        BEGIN
            ;THROW 50015, 'Validation Error: Product does not exist or does not belong to the specified producer.', 1;
        END;

        IF EXISTS (
            SELECT 1
            FROM dbo.BaseProduct
            WHERE Id = @productId
                AND IsActive = 0
        )
        BEGIN
            ;THROW 50016, 'Validation Error: Product is already deactivated.', 1;
        END;

        IF EXISTS (
            SELECT 1
            FROM dbo.Batch
            WHERE BaseProductId = @productId
                AND Status IN ('Draft', 'Active', 'Confirmed')
        )
        BEGIN
            ;THROW 50017, 'Validation Error: Cannot deactivate product with active or confirmed batches.', 1;
        END;

        UPDATE dbo.BaseProduct
        SET IsActive = 0
        WHERE Id = @productId;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0
        BEGIN
            ROLLBACK TRANSACTION;
        END;

        THROW;
    END CATCH;

    SELECT 1 AS IsSuccess;
END;
GO