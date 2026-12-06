/*
===============================================================================
Purpose:
    Applies data integrity check constraints, performance indexes, and
    normalized package name uniqueness across dbo.Batch, dbo.Package, and
    dbo.[Order] to support collective-buying batch operations.

Author:
    Tequio Backend Team

Business Rules Applied:
    - Enforces positive minimum goals on batches (CK_Batch_MinimumGoal_Positive),
      positive package prices (CK_Package_Price_Positive), and non-negative
      package stock (CK_Package_AvailableQuantity_NonNegative).
    - Guarantees unique package names per batch regardless of case or accents
      using the persisted computed column NormalizedPackageName
      (COLLATE Latin1_General_100_CI_AI) and UX_Package_BatchId_NormalizedPackageName.
    - Adds covering and lookup indexes (IX_Batch_Status_Deadline,
      IX_Package_BatchId, IX_Order_BatchId_PaymentStatus) to optimize active
      batch catalog queries and closing evaluations.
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
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_Batch_MinimumGoal_Positive'
        AND parent_object_id = OBJECT_ID(N'dbo.Batch')
)
BEGIN
    ALTER TABLE dbo.Batch WITH CHECK
        ADD CONSTRAINT CK_Batch_MinimumGoal_Positive
        CHECK (MinimumGoal > 0);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_Package_Price_Positive'
        AND parent_object_id = OBJECT_ID(N'dbo.Package')
)
BEGIN
    ALTER TABLE dbo.Package WITH CHECK
        ADD CONSTRAINT CK_Package_Price_Positive
        CHECK (Price > 0);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_Package_AvailableQuantity_NonNegative'
        AND parent_object_id = OBJECT_ID(N'dbo.Package')
)
BEGIN
    ALTER TABLE dbo.Package WITH CHECK
        ADD CONSTRAINT CK_Package_AvailableQuantity_NonNegative
        CHECK (AvailableQuantity >= 0);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Batch')
        AND name = N'IX_Batch_Status_Deadline'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Batch_Status_Deadline
        ON dbo.Batch (Status, Deadline)
        INCLUDE (BaseProductId, ProducerId, DeliveryPointId, MinimumGoal, PublicationDate);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Package')
        AND name = N'IX_Package_BatchId'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Package_BatchId
        ON dbo.Package (BatchId)
        INCLUDE (Price, AvailableQuantity);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.[Order]')
        AND name = N'IX_Order_BatchId_PaymentStatus'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Order_BatchId_PaymentStatus
        ON dbo.[Order] (BatchId, PaymentStatus);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Package')
        AND name = N'NormalizedPackageName'
)
BEGIN
    ALTER TABLE dbo.Package
        ADD NormalizedPackageName AS (
            UPPER(LTRIM(RTRIM(PackageName))) COLLATE Latin1_General_100_CI_AI
        ) PERSISTED;
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Package')
        AND name = N'UX_Package_BatchId_NormalizedPackageName'
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_Package_BatchId_NormalizedPackageName
        ON dbo.Package (BatchId, NormalizedPackageName);
END;
GO