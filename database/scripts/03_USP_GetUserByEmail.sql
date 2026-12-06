/*
===============================================================================
Purpose:
    Retrieves core authentication, identity, and verification fields for a user
    by email address to support login, password verification, and OTP lookup.

Author:
    Tequio Backend Team

Parameters:
    @email : Email address associated with the user account.

Business Rules Applied:
    - Returns the PasswordHash, RoleId, and IsVerified status required by the
      authentication service while keeping query projection scoped to login
      and verification needs.
    - Returns an empty result set when no account matches @email so the
      repository can handle missing credentials without exposing account state.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_GetUserByEmail
    @email NVARCHAR(150)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        Id,
        RoleId,
        PasswordHash,
        FirstName,
        PaternalLastName,
        MaternalLastName,
        ProfilePictureUrl,
        IsVerified
    FROM dbo.[User]
    WHERE Email = @email;
END;
GO