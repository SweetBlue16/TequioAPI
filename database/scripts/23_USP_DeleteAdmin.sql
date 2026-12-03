CREATE OR ALTER PROCEDURE [dbo].[USP_DeleteAdmin]
    @adminId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

            IF NOT EXISTS (
                SELECT 1
                FROM [dbo].[User] WITH (UPDLOCK, HOLDLOCK)
                WHERE [Id] = @adminId AND [RoleId] = 3
            )
            BEGIN
                ;THROW 50025, 'Validation Error: Administrator account not found.', 1;
            END

            DELETE FROM [dbo].[VerificationCode]
            WHERE [UserId] = @adminId;

            DELETE FROM [dbo].[User]
            WHERE [Id] = @adminId AND [RoleId] = 3;

        COMMIT;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0
        BEGIN
            ROLLBACK;
        END;
        THROW;
    END CATCH;

    SELECT 1 AS IsSuccess;
END
GO