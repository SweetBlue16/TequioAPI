/*
===============================================================================
Purpose:
    Atomically evaluates closing conditions for one or all active batches based
    on deadline, remaining stock, and paid units, transitioning eligible
    batches to Confirmed or Cancelled and returning the updated rows.

Author:
    Tequio Backend Team

Parameters:
    @batchId : Optional identifier of a single batch to evaluate; when NULL,
               evaluates all batches currently in Active status.

Business Rules Applied:
    - Locks active batches, their packages, and confirmed orders with UPDLOCK,
      HOLDLOCK to prevent concurrent purchases or edits during closing.
    - Transitions a batch to Confirmed when confirmed paid units reach
      MinimumGoal and either the deadline has passed or available stock is 0.
    - Transitions a batch to Cancelled when the deadline has passed without
      reaching MinimumGoal.
    - Supports nested transactions via savepoint USP_EvaluateBatchClosing_Save
      (29 characters).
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

CREATE OR ALTER PROCEDURE dbo.USP_EvaluateBatchClosing
    @batchId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @nowUtc DATETIME = GETUTCDATE();
    DECLARE @initialTranCount INT = @@TRANCOUNT;

    IF @batchId IS NOT NULL
        AND @batchId <= 0
    BEGIN
        THROW 50212, N'El identificador del lote para evaluar cierre no es válido.', 1;
    END;

    DECLARE @lockedBatches TABLE (
        BatchId INT PRIMARY KEY,
        BatchName NVARCHAR(150),
        MinimumGoal INT,
        Deadline DATETIME,
        CurrentStatus NVARCHAR(50)
    );

    DECLARE @closingDecisions TABLE (
        BatchId INT PRIMARY KEY,
        BatchName NVARCHAR(150),
        PreviousStatus NVARCHAR(50),
        NewStatus NVARCHAR(50),
        MinimumGoal INT,
        SoldQuantity INT,
        TotalAvailableQuantity INT
    );

    BEGIN TRY
        IF @initialTranCount = 0
        BEGIN
            BEGIN TRANSACTION;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION USP_EvaluateBatchClosing_Save;
        END;

        IF @batchId IS NOT NULL
            AND NOT EXISTS (
                SELECT 1
                FROM dbo.Batch WITH (UPDLOCK, HOLDLOCK)
                WHERE Id = @batchId
            )
        BEGIN
            THROW 50212, N'No se encontró el lote especificado para evaluar su cierre.', 1;
        END;

        INSERT INTO @lockedBatches (
            BatchId,
            BatchName,
            MinimumGoal,
            Deadline,
            CurrentStatus
        )
        SELECT
            b.Id,
            b.BatchName,
            b.MinimumGoal,
            b.Deadline,
            b.Status
        FROM dbo.Batch AS b WITH (UPDLOCK, HOLDLOCK)
        WHERE b.Status = N'Active'
            AND (
                @batchId IS NULL
                OR b.Id = @batchId
            );

        ;WITH PackageStock AS (
            SELECT
                lb.BatchId,
                ISNULL(SUM(p.AvailableQuantity), 0) AS TotalAvailableQuantity
            FROM @lockedBatches AS lb
            LEFT JOIN dbo.Package AS p WITH (UPDLOCK, HOLDLOCK)
                ON p.BatchId = lb.BatchId
            GROUP BY
                lb.BatchId
        ),
        PaidSales AS (
            SELECT
                lb.BatchId,
                ISNULL(SUM(od.Quantity), 0) AS SoldQuantity
            FROM @lockedBatches AS lb
            LEFT JOIN dbo.[Order] AS o WITH (UPDLOCK, HOLDLOCK)
                ON o.BatchId = lb.BatchId
                AND UPPER(LTRIM(RTRIM(o.PaymentStatus))) IN (
                    N'PAID',
                    N'PAGADO',
                    N'COMPLETED',
                    N'COMPLETADO',
                    N'CONFIRMED',
                    N'CONFIRMADO'
                )
            LEFT JOIN dbo.OrderDetail AS od
                ON od.OrderId = o.Id
            GROUP BY
                lb.BatchId
        )
        INSERT INTO @closingDecisions (
            BatchId,
            BatchName,
            PreviousStatus,
            NewStatus,
            MinimumGoal,
            SoldQuantity,
            TotalAvailableQuantity
        )
        SELECT
            lb.BatchId,
            lb.BatchName,
            lb.CurrentStatus,
            CASE
                WHEN ps.SoldQuantity >= lb.MinimumGoal
                    AND (lb.Deadline <= @nowUtc OR st.TotalAvailableQuantity <= 0)
                    THEN N'Confirmed'
                WHEN lb.Deadline <= @nowUtc
                    AND ps.SoldQuantity < lb.MinimumGoal
                    THEN N'Cancelled'
                ELSE NULL
            END AS NewStatus,
            lb.MinimumGoal,
            ps.SoldQuantity,
            st.TotalAvailableQuantity
        FROM @lockedBatches AS lb
        INNER JOIN PackageStock AS st
            ON st.BatchId = lb.BatchId
        INNER JOIN PaidSales AS ps
            ON ps.BatchId = lb.BatchId;

        UPDATE b
        SET
            b.Status = cd.NewStatus
        FROM dbo.Batch AS b
        INNER JOIN @closingDecisions AS cd
            ON cd.BatchId = b.Id
        WHERE cd.NewStatus IS NOT NULL;

        IF @initialTranCount = 0
        BEGIN
            COMMIT TRANSACTION;
        END;

        SELECT
            cd.BatchId,
            cd.BatchName,
            cd.PreviousStatus,
            cd.NewStatus,
            cd.MinimumGoal,
            cd.SoldQuantity,
            cd.TotalAvailableQuantity,
            @nowUtc AS EvaluatedAtUtc
        FROM @closingDecisions AS cd
        WHERE cd.NewStatus IS NOT NULL
        ORDER BY
            cd.BatchId ASC;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1
        BEGIN
            ROLLBACK TRANSACTION;
        END
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @initialTranCount = 0
            BEGIN
                ROLLBACK TRANSACTION;
            END
            ELSE
            BEGIN
                ROLLBACK TRANSACTION USP_EvaluateBatchClosing_Save;
            END;
        END;

        THROW;
    END CATCH;
END;
GO