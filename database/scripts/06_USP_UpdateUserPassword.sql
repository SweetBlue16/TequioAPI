/*
===============================================================================
Purpose:
    Replaces the stored password hash for an existing user during password
    recovery or credential rotation flows and returns a success indicator.

Author:
    Tequio Backend Team

Parameters:
    @userId          : Unique identifier of the target user account.
    @newPasswordHash : New pre-hashed password produced by the application
                       security layer.

Business Rules Applied:
    - Updates only the PasswordHash column for the matching @userId without
      altering verification status or profile attributes.
    - Assumes password complexity validation and hashing are enforced upstream
      before reaching the database.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_UpdateUserPassword
    @userId INT,
    @newPasswordHash NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.[User]
    SET PasswordHash = @newPasswordHash
    WHERE Id = @userId;

    SELECT 1 AS IsSuccess;
END;
GO