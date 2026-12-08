/*
===============================================================================
Purpose:
    Validates the latest OTP code issued for a specific user and workflow type,
    decrementing remaining attempts on failure or expiration and marking the
    account as verified when applicable.

Author:
    Tequio Backend Team

Parameters:
    @userId : Unique identifier of the user attempting validation.
    @code   : OTP code submitted by the user.
    @type   : OTP workflow type (AccountVerification, AdminAuthorization, or
              another recovery flow).

Business Rules Applied:
    - Locks dbo.[User] and dbo.VerificationCode with UPDLOCK, HOLDLOCK to
      prevent concurrent reuse of the same code or bypassing the attempt limit.
    - Restricts AccountVerification to non-administrative roles and requires
      RoleId = 3 for AdminAuthorization.
    - Commits the transaction before throwing business errors (50003 to 50024)
      so failed attempt decrements and expiration invalidations persist in the
      database.
    - On a valid match, exhausts remaining attempts for the code and sets
      IsVerified = 1 for account verification and admin authorization flows.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_ValidateVerificationCode
    @userId INT,
    @code NVARCHAR(10),
    @type NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @error INT = 0;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @roleId INT;
        DECLARE @actualCode NVARCHAR(10);
        DECLARE @expirationDate DATETIME;
        DECLARE @remainingAttempts INT;
        DECLARE @codeId INT;

        SELECT @roleId = RoleId
        FROM dbo.[User] WITH (UPDLOCK, HOLDLOCK)
        WHERE Id = @userId;

        IF @roleId IS NULL
        BEGIN
            SET @error = 50003;
        END
        ELSE IF @type = N'AccountVerification'
            AND @roleId IN (3, 4)
        BEGIN
            SET @error = 50023;
        END
        ELSE IF @type = N'AdminAuthorization'
            AND @roleId <> 3
        BEGIN
            SET @error = 50024;
        END
        ELSE
        BEGIN
            SELECT TOP (1)
                @codeId = Id,
                @actualCode = Code,
                @expirationDate = ExpirationDate,
                @remainingAttempts = RemainingAttempts
            FROM dbo.VerificationCode WITH (UPDLOCK, HOLDLOCK)
            WHERE UserId = @userId
                AND Type = @type
            ORDER BY Id DESC;

            IF @codeId IS NULL
                OR @remainingAttempts <= 0
            BEGIN
                SET @error = 50003;
            END
            ELSE IF @expirationDate <= GETDATE()
            BEGIN
                UPDATE dbo.VerificationCode
                SET RemainingAttempts = 0
                WHERE Id = @codeId;

                SET @error = 50004;
            END
            ELSE IF @code IS NULL
                OR @actualCode <> @code
            BEGIN
                UPDATE dbo.VerificationCode
                SET RemainingAttempts = RemainingAttempts - 1
                WHERE Id = @codeId;

                SET @error = CASE WHEN @remainingAttempts = 1 THEN 50026 ELSE 50005 END;
            END
            ELSE
            BEGIN
                UPDATE dbo.VerificationCode
                SET RemainingAttempts = 0
                WHERE Id = @codeId;

                IF @type = N'AccountVerification'
                    AND @roleId NOT IN (3, 4)
                BEGIN
                    UPDATE dbo.[User]
                    SET IsVerified = 1
                    WHERE Id = @userId;
                END;

                IF @type = N'AdminAuthorization'
                    AND @roleId = 3
                BEGIN
                    UPDATE dbo.[User]
                    SET IsVerified = 1
                    WHERE Id = @userId;
                END;
            END;
        END;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
        BEGIN
            ROLLBACK TRANSACTION;
        END;

        THROW;
    END CATCH;

    IF @error = 50003
    BEGIN
        THROW 50003, N'No hay código utilizable o se agotaron los intentos.', 1;
    END;

    IF @error = 50004
    BEGIN
        THROW 50004, N'El código venció.', 1;
    END;

    IF @error = 50026
    BEGIN
        THROW 50026, N'Se agotaron los intentos de verificación.', 1;
    END;

    IF @error = 50005
    BEGIN
        THROW 50005, N'El código no es válido.', 1;
    END;

    IF @error = 50023
    BEGIN
        THROW 50023, N'La cuenta administrativa requiere autorización protegida.', 1;
    END;

    IF @error = 50024
    BEGIN
        THROW 50024, N'La autorización administrativa no aplica para esta cuenta.', 1;
    END;

    SELECT 1 AS IsSuccess;
END;
GO