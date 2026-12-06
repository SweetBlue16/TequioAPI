/*
===============================================================================
Purpose:
    Allows a producer to manually cancel one of their active batches provided
    it has no paid or confirmed orders yet.

Author:
    Tequio Backend Team

Parameters:
    @batchId    : Unique identifier of the batch to cancel.
    @producerId : Unique identifier of the producer requesting cancellation.

Business Rules Applied:
    - Locks the target batch row with UPDLOCK, HOLDLOCK to prevent a concurrent
      payment from completing while cancellation eligibility is evaluated.
    - Verifies batch ownership (50216), Active status (50217), and absence of
      paid or confirmed orders (50218) before setting Status to Cancelled.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_CancelBatch
    @batchId INT,
    @producerId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @error INT = 0;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @currentStatus NVARCHAR(50);

        SELECT
            @currentStatus = b.Status
        FROM dbo.Batch AS b WITH (UPDLOCK, HOLDLOCK)
        WHERE b.Id = @batchId
            AND b.ProducerId = @producerId;

        IF @currentStatus IS NULL
        BEGIN
            SET @error = 50216;
        END
        ELSE IF @currentStatus <> N'Active'
        BEGIN
            SET @error = 50217;
        END
        ELSE IF EXISTS (
            SELECT 1
            FROM dbo.[Order] AS o
            WHERE o.BatchId = @batchId
                AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
                    N'PAID',
                    N'PAGADO',
                    N'COMPLETED',
                    N'COMPLETADO',
                    N'CONFIRMED',
                    N'CONFIRMADO'
                )
        )
        BEGIN
            SET @error = 50218;
        END
        ELSE
        BEGIN
            UPDATE dbo.Batch
            SET Status = N'Cancelled'
            WHERE Id = @batchId;
        END;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
        BEGIN
            ROLLBACK TRANSACTION;
        END;

        THROW;
    END CATCH;

    IF @error = 50216
    BEGIN
        THROW 50216, N'Batch not found or does not belong to the producer.', 1;
    END;

    IF @error = 50217
    BEGIN
        THROW 50217, N'Only active batches can be cancelled.', 1;
    END;

    IF @error = 50218
    BEGIN
        THROW 50218, N'Cannot cancel a batch that already has paid or confirmed orders.', 1;
    END;
END;
GO