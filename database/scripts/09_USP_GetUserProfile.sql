/*
===============================================================================
Purpose:
    Retrieves the complete public and account profile details for a single user
    to populate profile views and edit forms.

Author:
    Tequio Backend Team

Parameters:
    @userId : Unique identifier of the requested user.

Business Rules Applied:
    - Excludes sensitive credential data (PasswordHash) from the result set
      while returning personal details, locality, biography, avatar URL,
      verification state, and registration timestamp.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_GetUserProfile
    @userId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        Id,
        Email,
        FirstName,
        PaternalLastName,
        MaternalLastName,
        BirthDate,
        PhoneNumber,
        Locality,
        Biography,
        ProfilePictureUrl,
        IsVerified,
        RegistrationDate
    FROM dbo.[User]
    WHERE Id = @userId;
END;
GO