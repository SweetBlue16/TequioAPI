/*
===============================================================================
Purpose:
    Permanently removes an administrator account (RoleId = 3) and its
    associated OTP verification codes inside an atomic transaction, returning
    IsSuccess = 1 on completion.

Author:
    Tequio Backend Team

Parameters:
    @adminId : Unique identifier of the administrator account to delete.

Business Rules Applied:
    - Locks the target row in dbo.[User] with UPDLOCK, HOLDLOCK and verifies
      that the account exists with RoleId = 3 (throwing error 50025 otherwise),
      preventing accidental deletion of non-admin or super-admin accounts.
    - Deletes dependent records in dbo.VerificationCode prior to removing the
      user row to satisfy foreign key constraints atomically.
===============================================================================
*/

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
            FROM dbo.[User] WITH (UPDLOCK, HOLDLOCK)
            WHERE Id = @adminId
                AND RoleId = 3
        )
        BEGIN
            ;THROW 50025, 'Validation Error: Administrator account not found.', 1;
        END;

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