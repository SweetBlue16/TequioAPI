IF COL_LENGTH('dbo.VerificationCode','ChallengeId') IS NULL
    ALTER TABLE dbo.VerificationCode ADD ChallengeId UNIQUEIDENTIFIER NULL;
GO
CREATE OR ALTER PROCEDURE dbo.USP_GenerateVerificationCode
    @userId INT,
    @code NVARCHAR(10),
    @type NVARCHAR(50),
    @challengeId UNIQUEIDENTIFIER = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @roleId INT;
        DECLARE @isVerified BIT;
        DECLARE @now DATETIME = GETDATE();
        DECLARE @attempts INT = 3;

        SELECT
            @roleId = RoleId,
            @isVerified = IsVerified
        FROM dbo.[User] WITH (UPDLOCK, HOLDLOCK)
        WHERE Id = @userId;

        IF @roleId IS NULL
            OR @code IS NULL
            OR LEN(@code) <> 6
            OR @code LIKE N'%[^0-9]%'
        BEGIN
            THROW 50003, N'La solicitud de código no es válida.', 1;
        END;

        IF @type = N'AccountVerification'
            AND @roleId IN (3, 4)
        BEGIN
            THROW 50023, N'La cuenta administrativa requiere autorización protegida.', 1;
        END;

        IF @type = N'AccountVerification' AND EXISTS (
            SELECT 1 FROM (
                SELECT TOP (1) RemainingAttempts, ExpirationDate
                FROM dbo.VerificationCode WHERE UserId=@userId AND Type=@type ORDER BY Id DESC
            ) latest
            WHERE latest.RemainingAttempts=0 AND latest.ExpirationDate>@now
        )
            THROW 50022, N'Espera a que venza el código sin intentos disponibles.', 1;

        IF @type = N'MasterLogin' AND (@roleId <> 4 OR @isVerified = 0 OR @challengeId IS NULL)
            THROW 50003, N'Desafío no válido.', 1;

        IF @type IN (N'AdminAuthorization', N'MasterLogin')
        BEGIN
            IF @type = N'AdminAuthorization' AND (@roleId <> 3 OR @isVerified = 1)
            BEGIN
                THROW 50024, N'No hay una solicitud pendiente de administrador.', 1;
            END;

            DECLARE @latestDate DATETIME;
            DECLARE @latestExpiration DATETIME;
            DECLARE @latestAttempts INT;

            SELECT TOP (1)
                @latestDate = CreationDate,
                @latestExpiration = ExpirationDate,
                @latestAttempts = RemainingAttempts
            FROM dbo.VerificationCode
            WHERE UserId = @userId
                AND Type = @type
            ORDER BY Id DESC;

            IF @latestExpiration > @now
                AND @latestAttempts <= 0
            BEGIN
                THROW 50022, N'Espera a que venza el código sin intentos disponibles.', 1;
            END;

            IF @latestDate > DATEADD(SECOND, -60, @now)
            BEGIN
                THROW 50020, N'Espera antes de solicitar otro código.', 1;
            END;

            IF (
                SELECT COUNT(*)
                FROM dbo.VerificationCode
                WHERE UserId = @userId
                    AND Type = @type
                    AND CreationDate > DATEADD(MINUTE, -15, @now)
            ) >= 3
            BEGIN
                THROW 50021, N'Se alcanzó el límite de solicitudes.', 1;
            END;

            IF @latestExpiration > @now
            BEGIN
                SET @attempts = @latestAttempts;
            END;
        END;

        UPDATE dbo.VerificationCode
        SET RemainingAttempts = 0
        WHERE UserId = @userId
            AND Type = @type
            AND RemainingAttempts > 0;

        INSERT INTO dbo.VerificationCode (
            UserId,
            Code,
            Type,
            CreationDate,
            ExpirationDate,
            RemainingAttempts, ChallengeId
        )
        VALUES (
            @userId,
            @code,
            @type,
            @now,
            DATEADD(MINUTE, 15, @now),
            @attempts, @challengeId
        );

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
        BEGIN
            ROLLBACK TRANSACTION;
        END;

        THROW;
    END CATCH;
END;
GO
CREATE OR ALTER PROCEDURE dbo.USP_ValidateVerificationCode
    @userId INT,
    @code NVARCHAR(10),
    @type NVARCHAR(50),
    @challengeId UNIQUEIDENTIFIER = NULL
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
                AND (@type <> N'MasterLogin' OR (ChallengeId = @challengeId AND @roleId = 4))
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