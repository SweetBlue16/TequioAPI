/*
===============================================================================
Purpose:
    Defines the scalar helper function that classifies whether a batch is still
    current and the trigger that prevents current batches from referencing an
    inactive delivery point.

Author:
    Tequio Backend Team

Business Rules Applied:
    - Only explicitly terminal batch statuses (Cancelled, Canceled, Cancelado,
      Completed, Finalizado, Entregado) release a delivery point; any other or
      unknown status is treated as current.
    - No current batch may be inserted or updated against an inactive delivery
      point, using pessimistic locking (UPDLOCK, HOLDLOCK) on dbo.DeliveryPoint
      to prevent race conditions with concurrent status changes.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER FUNCTION dbo.UF_IsCurrentBatch (
    @status NVARCHAR(50)
)
RETURNS BIT
AS
BEGIN
    RETURN CASE
        WHEN UPPER(LTRIM(RTRIM(@status))) COLLATE Latin1_General_100_CI_AI
            IN (N'CANCELLED', N'CANCELED', N'CANCELADO', N'COMPLETED', N'FINALIZADO', N'ENTREGADO')
            THEN 0
        ELSE 1
    END;
END;
GO

CREATE OR ALTER TRIGGER dbo.TR_Batch_RequireActiveDeliveryPoint
ON dbo.Batch
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted AS i
        INNER JOIN dbo.DeliveryPoint AS d WITH (UPDLOCK, HOLDLOCK)
            ON d.Id = i.DeliveryPointId
        WHERE dbo.UF_IsCurrentBatch(i.Status) = 1
            AND d.IsActive = 0
    )
    BEGIN
        THROW 50103, N'El lote vigente requiere un punto de entrega activo.', 1;
    END;
END;
GO