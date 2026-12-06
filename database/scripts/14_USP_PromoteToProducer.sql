/*
===============================================================================
Purpose:
    Upgrades an existing user account to the producer role (RoleId = 2) and
    returns IsSuccess = 1 so the user can manage base products and publish
    batches.

Author:
    Tequio Backend Team

Parameters:
    @userId : Unique identifier of the user account to promote.

Business Rules Applied:
    - Verifies that the target user exists in dbo.[User], throwing error 50018
      when not found.
    - Rejects redundant promotions when the user already holds RoleId = 2 by
      throwing error 50019.
===============================================================================
*/

USE TequioDB;
GO

CREATE OR ALTER PROCEDURE dbo.USP_PromoteToProducer
    @userId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (
        SELECT 1
        FROM dbo.[User]
        WHERE Id = @userId
    )
    BEGIN
        ;THROW 50018, 'Validation Error: User does not exist.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM dbo.[User]
        WHERE Id = @userId
            AND RoleId = 2
    )
    BEGIN
        ;THROW 50019, 'Validation Error: User already has producer privileges.', 1;
    END;

    UPDATE dbo.[User]
    SET RoleId = 2
    WHERE Id = @userId;

    SELECT 1 AS IsSuccess;
END;
GO