/*
===============================================================================
Purpose:
    Inserts a new delivery point into dbo.DeliveryPoint after validating
    required fields, character lengths, geographic coordinates, and
    correspondence with the official municipality catalog.

Author:
    Tequio Backend Team

Parameters:
    @name           : Delivery point display name (max 150 chars).
    @street         : Street name (max 150 chars).
    @number         : Exterior or interior street number (max 50 chars).
    @neighborhood   : Neighborhood or locality name (max 100 chars).
    @zipCode        : Postal code (max 20 chars).
    @city           : City/municipality name to resolve against the catalog.
    @businessHours  : Public operating hours (max 200 chars).
    @latitude       : Geographic latitude within [-90, 90].
    @longitude      : Geographic longitude within [-180, 180].
    @references     : Optional location references (max 400 chars).
    @municipalityId : Optional municipality identifier to enforce an exact
                      match with @city.

Business Rules Applied:
    - Trims leading/trailing whitespace and validates Unicode character length
      limits before insertion to keep data consistent with table constraints.
    - Resolves and normalizes @city against dbo.Municipality using
      COLLATE Latin1_General_100_CI_AI; throws error 50105 if no match exists.
    - Uniqueness of the delivery point name per municipality is enforced by
      UX_DeliveryPoint_MunicipalityName.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_CreateDeliveryPoint
    @name NVARCHAR(MAX),
    @street NVARCHAR(MAX),
    @number NVARCHAR(MAX),
    @neighborhood NVARCHAR(MAX),
    @zipCode NVARCHAR(MAX),
    @city NVARCHAR(MAX),
    @businessHours NVARCHAR(MAX),
    @latitude DECIMAL(18, 8),
    @longitude DECIMAL(18, 8),
    @references NVARCHAR(MAX) = NULL,
    @municipalityId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @invalidFieldMessage NVARCHAR(80) = N'Campo obligatorio o longitud inválida.';

    SET @name = LTRIM(RTRIM(@name));
    IF @name IS NULL OR LEN(@name) = 0 OR DATALENGTH(@name) / 2 > 150
    BEGIN
        THROW 50101, @invalidFieldMessage, 1;
    END;

    SET @street = LTRIM(RTRIM(@street));
    IF @street IS NULL OR LEN(@street) = 0 OR DATALENGTH(@street) / 2 > 150
    BEGIN
        THROW 50101, @invalidFieldMessage, 1;
    END;

    SET @number = LTRIM(RTRIM(@number));
    IF @number IS NULL OR LEN(@number) = 0 OR DATALENGTH(@number) / 2 > 50
    BEGIN
        THROW 50101, @invalidFieldMessage, 1;
    END;

    SET @neighborhood = LTRIM(RTRIM(@neighborhood));
    IF @neighborhood IS NULL OR LEN(@neighborhood) = 0 OR DATALENGTH(@neighborhood) / 2 > 100
    BEGIN
        THROW 50101, @invalidFieldMessage, 1;
    END;

    SET @zipCode = LTRIM(RTRIM(@zipCode));
    IF @zipCode IS NULL OR LEN(@zipCode) = 0 OR DATALENGTH(@zipCode) / 2 > 20
    BEGIN
        THROW 50101, @invalidFieldMessage, 1;
    END;

    SET @city = LTRIM(RTRIM(@city));
    IF @city IS NULL OR LEN(@city) = 0 OR DATALENGTH(@city) / 2 > 100
    BEGIN
        THROW 50101, @invalidFieldMessage, 1;
    END;

    SET @businessHours = LTRIM(RTRIM(@businessHours));
    IF @businessHours IS NULL OR LEN(@businessHours) = 0 OR DATALENGTH(@businessHours) / 2 > 200
    BEGIN
        THROW 50101, @invalidFieldMessage, 1;
    END;

    IF @latitude IS NULL
        OR @longitude IS NULL
        OR @latitude NOT BETWEEN -90 AND 90
        OR @longitude NOT BETWEEN -180 AND 180
        OR DATALENGTH(@references) / 2 > 400
    BEGIN
        THROW 50101, N'Coordenadas o referencias inválidas.', 1;
    END;

    DECLARE @resolvedMunicipalityId INT;

    SELECT
        @resolvedMunicipalityId = Id,
        @city = Name
    FROM dbo.Municipality
    WHERE Name = @city COLLATE Latin1_General_100_CI_AI
        AND (@municipalityId IS NULL OR Id = @municipalityId);

    IF @resolvedMunicipalityId IS NULL
    BEGIN
        THROW 50105, N'El municipio no existe o no corresponde a la ciudad.', 1;
    END;

    INSERT INTO dbo.DeliveryPoint (
        Name,
        Street,
        Number,
        Neighborhood,
        ZipCode,
        City,
        BusinessHours,
        Latitude,
        Longitude,
        [References],
        MunicipalityId
    )
    VALUES (
        @name,
        @street,
        @number,
        @neighborhood,
        @zipCode,
        @city,
        @businessHours,
        @latitude,
        @longitude,
        @references,
        @resolvedMunicipalityId
    );

    SELECT CONVERT(INT, SCOPE_IDENTITY());
END;
GO