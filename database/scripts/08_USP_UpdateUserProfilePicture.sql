/*
===============================================================================
Purpose:
    Persists the external storage URL of a user's profile picture in
    dbo.[User] and returns a success indicator.

Author:
    Tequio Backend Team

Parameters:
    @userId            : Unique identifier of the user whose avatar is updated.
    @profilePictureUrl : Public URL of the uploaded image (max 500 chars).

Business Rules Applied:
    - Isolates avatar updates from general profile edits so image uploads to
      cloud storage only modify ProfilePictureUrl for the target @userId.
===============================================================================
*/

CREATE OR ALTER PROCEDURE dbo.USP_UpdateUserProfilePicture
    @userId INT,
    @profilePictureUrl NVARCHAR(500)
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.[User]
    SET ProfilePictureUrl = @profilePictureUrl
    WHERE Id = @userId;

    SELECT 1 AS IsSuccess;
END;
GO