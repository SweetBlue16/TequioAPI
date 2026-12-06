/*
===============================================================================
Purpose:
    Retrieves the complete detail of a single delivery point by its unique
    identifier for viewing, editing, or batch assignment.

Author:
    Tequio Backend Team

Parameters:
    @id : Unique identifier of the delivery point in dbo.DeliveryPoint.

Business Rules Applied:
    - Returns only the matching delivery point record, including its IsActive
      status, geographic coordinates, and normalized municipality reference.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_GetDeliveryPoint
    @id INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        Id,
        Name,
        Street,
        Number,
        Neighborhood,
        ZipCode,
        City,
        [References],
        BusinessHours,
        Latitude,
        Longitude,
        IsActive,
        MunicipalityId
    FROM dbo.DeliveryPoint
    WHERE Id = @id;
END;
GO