CREATE OR ALTER PROCEDURE dbo.USP_DeleteAdmin
    @adminId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.[User] WITH (XLOCK, HOLDLOCK)
            WHERE Id = @adminId
                AND RoleId = 3
        )
        BEGIN
            ;THROW 50025, 'Validation Error: Administrator account not found.', 1;
        END;

        -- Freeze the parent and its codes before detaching jobs. The FK checks
        -- for concurrent code creation and enqueue must finish first or wait.
        DECLARE @codes TABLE (Id INT PRIMARY KEY);
        INSERT INTO @codes (Id)
        SELECT Id FROM dbo.VerificationCode WITH (XLOCK, HOLDLOCK)
        WHERE UserId = @adminId;

        UPDATE job
        SET State = CASE WHEN job.State IN ('Pending', 'Sending') THEN 'Expired' ELSE job.State END,
            Payload = NULL,
            Claim = NULL,
            CodeId = NULL
        FROM dbo.EmailOutbox AS job
        INNER JOIN @codes AS code ON code.Id = job.CodeId;

        DELETE FROM dbo.VerificationCode
        WHERE UserId = @adminId;

        DELETE FROM dbo.[User]
        WHERE Id = @adminId
            AND RoleId = 3;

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
