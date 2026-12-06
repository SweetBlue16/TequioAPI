/*
===============================================================================
Purpose:
    Extends dbo.[Order] with the RequestId column and a filtered unique index
    to guarantee idempotency for batch stock reservation requests.

Author:
    Tequio Backend Team

Business Rules Applied:
    - Allows each buyer to associate a unique request identifier without
      affecting historical orders where RequestId is NULL.
    - Prevents duplicate stock reservations from network retries or concurrent
      submissions through the filtered unique index UX_Order_BuyerRequest.
===============================================================================
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

IF COL_LENGTH(N'dbo.[Order]', N'RequestId') IS NULL
BEGIN
    ALTER TABLE dbo.[Order]
        ADD RequestId UNIQUEIDENTIFIER NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.[Order]')
        AND name = N'UX_Order_BuyerRequest'
)
BEGIN
    CREATE UNIQUE INDEX UX_Order_BuyerRequest
        ON dbo.[Order] (BuyerId, RequestId)
        WHERE RequestId IS NOT NULL;
END;
GO