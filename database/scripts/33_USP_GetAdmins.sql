/*
===============================================================================
Purpose:
    Retrieves all registered administrator accounts (RoleId = 3) for super-admin
    oversight, verification tracking, and account management.

Author:
    Tequio Backend Team

Parameters:
    None.

Business Rules Applied:
    - Filters strictly by RoleId = 3 so buyers, producers, and super-admin
      accounts are excluded from the administrative directory.
    - Excludes sensitive credential data (PasswordHash) and orders accounts by
      most recent registration date descending (with Id descending as tie-breaker).
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_GetAdmins
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        Id,
        Email,
        FirstName,
        PaternalLastName,
        MaternalLastName,
        PhoneNumber,
        IsVerified,
        RegistrationDate
    FROM dbo.[User]
    WHERE RoleId = 3
    ORDER BY
        RegistrationDate DESC,
        Id DESC;
END;
GO