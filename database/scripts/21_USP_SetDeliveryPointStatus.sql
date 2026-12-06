/*
===============================================================================
Purpose:
    Activates or deactivates an existing delivery point while preventing
    deactivation whenever current batches remain assigned to it.

Author:
    Tequio Backend Team

Parameters:
    @id       : Unique identifier of the delivery point.
    @isActive : Target operational status (1 = active, 0 = inactive).

Business Rules Applied:
    - Acquires an exclusive lock (XLOCK, HOLDLOCK) on dbo.DeliveryPoint to
      coordinate status transitions with foreign key checks and
      TR_Batch_RequireActiveDeliveryPoint.
    - When deactivating (@isActive = 0), locks matching rows in dbo.Batch with
      UPDLOCK, HOLDLOCK (via IX_Batch_DeliveryPointId) and blocks deactivation
      with error 50103 if any batch is still current per dbo.UF_IsCurrentBatch.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.USP_SetDeliveryPointStatus
    @id INT,
    @isActive BIT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (
            SELECT 1
            FROM dbo.DeliveryPoint WITH (XLOCK, HOLDLOCK)
            WHERE Id = @id
        )
        BEGIN
            THROW 50104, N'No se encontró el punto de entrega.', 1;
        END;

        IF @isActive IS NULL
        BEGIN
            THROW 50101, N'El estado es obligatorio.', 1;
        END;

        IF @isActive = 0
            AND EXISTS (
                SELECT 1
                FROM dbo.Batch WITH (UPDLOCK, HOLDLOCK, INDEX(IX_Batch_DeliveryPointId))
                WHERE DeliveryPointId = @id
                    AND dbo.UF_IsCurrentBatch(Status) = 1
            )
        BEGIN
            THROW 50103, N'El punto tiene lotes activos, confirmados o vigentes.', 1;
        END;

        UPDATE dbo.DeliveryPoint
        SET IsActive = @isActive
        WHERE Id = @id;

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