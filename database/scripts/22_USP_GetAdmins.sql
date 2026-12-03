CREATE OR ALTER PROCEDURE [dbo].[USP_GetAdmins]
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        [Id],
        [Email],
        [FirstName],
        [PaternalLastName],
        [MaternalLastName],
        [PhoneNumber],
        [IsVerified],
        [RegistrationDate]
    FROM
        [dbo].[User]
    WHERE
        [RoleId] = 3
    ORDER BY
        [RegistrationDate] DESC,
        [Id] DESC;
END
GO