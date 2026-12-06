/*
===============================================================================
Purpose:
    Updates the editable personal and producer profile fields of an existing
    user account in dbo.[User].

Author:
    Tequio Backend Team

Parameters:
    @userId           : Unique identifier of the user updating their profile.
    @firstName        : Updated given name.
    @paternalLastName : Updated paternal surname.
    @maternalLastName : Optional updated maternal surname (NULL clears value).
    @birthDate        : Updated date of birth.
    @phoneNumber      : Optional contact phone number (NULL clears value).
    @locality         : Optional locality or community name (NULL clears value).
    @biography        : Optional biographical description (NULL clears value).

Business Rules Applied:
    - Restricts modifications strictly to non-sensitive profile columns,
      preserving Email, RoleId, PasswordHash, ProfilePictureUrl, and IsVerified.
    - Allows optional fields to be explicitly cleared by passing NULL.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_UpdateUserProfile
    @userId INT,
    @firstName NVARCHAR(100),
    @paternalLastName NVARCHAR(100),
    @maternalLastName NVARCHAR(100) = NULL,
    @birthDate DATE,
    @phoneNumber NVARCHAR(20) = NULL,
    @locality NVARCHAR(100) = NULL,
    @biography NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.[User]
    SET
        FirstName = @firstName,
        PaternalLastName = @paternalLastName,
        MaternalLastName = @maternalLastName,
        BirthDate = @birthDate,
        PhoneNumber = @phoneNumber,
        Locality = @locality,
        Biography = @biography
    WHERE Id = @userId;
END;
GO