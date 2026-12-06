/*
===============================================================================
Purpose:
    Incrementally installs the dbo.Municipality catalog table and upgrades
    dbo.DeliveryPoint with municipality foreign key integrity, normalized name
    uniqueness, field validation constraints, and batch lookup indexing.

Author:
    Tequio Backend Team

Business Rules Applied:
    - Seeds the official regional municipality catalog idempotently using
      COLLATE Latin1_General_100_CI_AI and aborts installation (error 50105) if
      existing DeliveryPoint.City values do not match any known municipality.
    - Retains DeliveryPoint.City for frontend compatibility while tying it to
      MunicipalityId via composite foreign key FK_DeliveryPoint_Municipality.
    - Enforces unique delivery point names per municipality through the
      persisted computed column NormalizedName and UX_DeliveryPoint_MunicipalityName.
    - Validates coordinate bounds, non-empty required address fields, and
      reference length via CK_DeliveryPoint_Valid, and adds
      IX_Batch_DeliveryPointId to support status-change locking.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

IF OBJECT_ID('dbo.Municipality', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Municipality (
        Id INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Municipality PRIMARY KEY,
        Name NVARCHAR(100) COLLATE Latin1_General_100_CI_AI NOT NULL,
        CONSTRAINT UQ_Municipality_Name UNIQUE (Name),
        CONSTRAINT UQ_Municipality_IdName UNIQUE (Id, Name)
    );
END;

INSERT INTO dbo.Municipality (Name)
SELECT catalog.name
FROM (
    VALUES
        (N'Xalapa'),
        (N'Coatepec'),
        (N'Xico'),
        (N'Emiliano Zapata'),
        (N'Banderilla'),
        (N'Tlalnelhuayocan'),
        (N'Teocelo'),
        (N'Rafael Lucio'),
        (N'Naolinco')
) AS catalog(name)
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.Municipality AS m
    WHERE m.Name = catalog.name
);

IF EXISTS (
    SELECT 1
    FROM dbo.DeliveryPoint AS d
    WHERE NOT EXISTS (
        SELECT 1
        FROM dbo.Municipality AS m
        WHERE m.Name = d.City COLLATE Latin1_General_100_CI_AI
    )
)
BEGIN
    THROW 50105, N'Hay municipios existentes sin correspondencia. Revisar antes de instalar.', 1;
END;

DECLARE @deliveryPointObjectId INT = OBJECT_ID(N'dbo.DeliveryPoint');

IF NOT EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = @deliveryPointObjectId
        AND name = N'MunicipalityId'
)
BEGIN
    ALTER TABLE dbo.DeliveryPoint
        ADD MunicipalityId INT NULL;
END;

DECLARE @updateMunicipality NVARCHAR(MAX) =
    N'UPDATE point SET MunicipalityId = municipality.Id '
    + N'FROM dbo.DeliveryPoint AS point '
    + N'JOIN dbo.Municipality AS municipality ON municipality.Name = point.City COLLATE Latin1_General_100_CI_AI '
    + N'WHERE point.MunicipalityId IS NULL;';

EXEC sys.sp_executesql @updateMunicipality;

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = @deliveryPointObjectId
        AND name = N'MunicipalityId'
        AND is_nullable = 1
)
BEGIN
    ALTER TABLE dbo.DeliveryPoint
        ALTER COLUMN MunicipalityId INT NOT NULL;
END;

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = @deliveryPointObjectId
        AND name = 'City'
        AND collation_name <> 'Latin1_General_100_CI_AI'
)
BEGIN
    ALTER TABLE dbo.DeliveryPoint
        ALTER COLUMN City NVARCHAR(100) COLLATE Latin1_General_100_CI_AI NOT NULL;
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = 'FK_DeliveryPoint_Municipality'
)
BEGIN
    ALTER TABLE dbo.DeliveryPoint WITH CHECK
        ADD CONSTRAINT FK_DeliveryPoint_Municipality
        FOREIGN KEY (MunicipalityId, City)
        REFERENCES dbo.Municipality (Id, Name);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = @deliveryPointObjectId
        AND name = N'NormalizedName'
)
BEGIN
    ALTER TABLE dbo.DeliveryPoint
        ADD NormalizedName AS (
            UPPER(LTRIM(RTRIM(Name))) COLLATE Latin1_General_100_CI_AI
        ) PERSISTED;
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = @deliveryPointObjectId
        AND name = 'UX_DeliveryPoint_MunicipalityName'
)
BEGIN
    CREATE UNIQUE INDEX UX_DeliveryPoint_MunicipalityName
        ON dbo.DeliveryPoint (MunicipalityId, NormalizedName);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = 'CK_DeliveryPoint_Valid'
)
BEGIN
    ALTER TABLE dbo.DeliveryPoint WITH CHECK
        ADD CONSTRAINT CK_DeliveryPoint_Valid
        CHECK (
            Latitude BETWEEN -90 AND 90
            AND Longitude BETWEEN -180 AND 180
            AND LEN(LTRIM(RTRIM(Name))) > 0
            AND LEN(LTRIM(RTRIM(Street))) > 0
            AND LEN(LTRIM(RTRIM(Number))) > 0
            AND LEN(LTRIM(RTRIM(Neighborhood))) > 0
            AND LEN(LTRIM(RTRIM(ZipCode))) > 0
            AND LEN(LTRIM(RTRIM(BusinessHours))) > 0
            AND ([References] IS NULL OR DATALENGTH([References]) <= 800)
        );
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID('dbo.Batch')
        AND name = 'IX_Batch_DeliveryPointId'
)
BEGIN
    CREATE INDEX IX_Batch_DeliveryPointId
        ON dbo.Batch (DeliveryPointId);
END;

COMMIT TRANSACTION;
GO