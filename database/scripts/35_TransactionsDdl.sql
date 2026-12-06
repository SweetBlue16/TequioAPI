/*
===============================================================================
Purpose:
    Installs the Module 6 (Transactions) database objects: dbo.Payment and
    dbo.DeliveryValidation tables, monetary and quantity check constraints,
    unique and lookup indexes, and the dbo.OrderPackageItemType table-valued
    parameter type.

Author:
    Tequio Backend Team

Business Rules Applied:
    - Guarantees non-negative payment/order amounts, positive package prices
      and order quantities, and unique package line items per order
      (UQ_OrderDetail_OrderId_PackageId).
    - Enforces one-to-one physical delivery validation per order and unique
      delivery codes through UQ_DeliveryValidation_OrderId,
      UQ_DeliveryValidation_DeliveryCode, and filtered unique index
      UX_Order_DeliveryCode.
    - Prevents duplicate external payment intents via filtered unique index
      UX_Payment_PaymentIntentId and defines dbo.OrderPackageItemType for
      atomic order creation stored procedures.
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

IF OBJECT_ID(N'dbo.Payment', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payment (
        Id INT IDENTITY(1, 1) PRIMARY KEY,
        OrderId INT NOT NULL,
        Provider NVARCHAR(50) NOT NULL CONSTRAINT DF_Payment_Provider DEFAULT N'StripeSandbox',
        PaymentIntentId NVARCHAR(255) NULL,
        Amount DECIMAL(18, 2) NOT NULL,
        Currency NVARCHAR(10) NOT NULL CONSTRAINT DF_Payment_Currency DEFAULT N'MXN',
        Status NVARCHAR(50) NOT NULL,
        FailureReason NVARCHAR(255) NULL,
        CreatedAt DATETIME NOT NULL CONSTRAINT DF_Payment_CreatedAt DEFAULT GETUTCDATE(),
        UpdatedAt DATETIME NOT NULL CONSTRAINT DF_Payment_UpdatedAt DEFAULT GETUTCDATE(),
        CONSTRAINT FK_Payment_Order FOREIGN KEY (OrderId) REFERENCES dbo.[Order](Id),
        CONSTRAINT CK_Payment_Amount_NonNegative CHECK (Amount >= 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.DeliveryValidation', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeliveryValidation (
        Id INT IDENTITY(1, 1) PRIMARY KEY,
        OrderId INT NOT NULL,
        ProducerId INT NOT NULL,
        DeliveryCode NVARCHAR(50) NOT NULL,
        ValidatedAt DATETIME NOT NULL CONSTRAINT DF_DeliveryValidation_ValidatedAt DEFAULT GETUTCDATE(),
        CONSTRAINT FK_DeliveryValidation_Order FOREIGN KEY (OrderId) REFERENCES dbo.[Order](Id),
        CONSTRAINT FK_DeliveryValidation_User FOREIGN KEY (ProducerId) REFERENCES dbo.[User](Id),
        CONSTRAINT UQ_DeliveryValidation_OrderId UNIQUE (OrderId),
        CONSTRAINT UQ_DeliveryValidation_DeliveryCode UNIQUE (DeliveryCode)
    );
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
    WHERE name = N'CK_Order_TotalPaid_NonNegative'
        AND parent_object_id = OBJECT_ID(N'dbo.[Order]')
)
BEGIN
    ALTER TABLE dbo.[Order] WITH CHECK
        ADD CONSTRAINT CK_Order_TotalPaid_NonNegative
        CHECK (TotalPaid >= 0);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_OrderDetail_Quantity_Positive'
        AND parent_object_id = OBJECT_ID(N'dbo.OrderDetail')
)
BEGIN
    ALTER TABLE dbo.OrderDetail WITH CHECK
        ADD CONSTRAINT CK_OrderDetail_Quantity_Positive
        CHECK (Quantity > 0);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_OrderDetail_UnitPrice_NonNegative'
        AND parent_object_id = OBJECT_ID(N'dbo.OrderDetail')
)
BEGIN
    ALTER TABLE dbo.OrderDetail WITH CHECK
        ADD CONSTRAINT CK_OrderDetail_UnitPrice_NonNegative
        CHECK (UnitPrice >= 0);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.key_constraints
    WHERE name = N'UQ_OrderDetail_OrderId_PackageId'
        AND parent_object_id = OBJECT_ID(N'dbo.OrderDetail')
)
BEGIN
    ALTER TABLE dbo.OrderDetail
        ADD CONSTRAINT UQ_OrderDetail_OrderId_PackageId
        UNIQUE (OrderId, PackageId);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_Payment_Amount_NonNegative'
        AND parent_object_id = OBJECT_ID(N'dbo.Payment')
)
BEGIN
    ALTER TABLE dbo.Payment WITH CHECK
        ADD CONSTRAINT CK_Payment_Amount_NonNegative
        CHECK (Amount >= 0);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.[Order]')
        AND name = N'UX_Order_DeliveryCode'
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_Order_DeliveryCode
        ON dbo.[Order] (DeliveryCode)
        WHERE DeliveryCode IS NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.[Order]')
        AND name = N'IX_Order_BuyerId'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Order_BuyerId
        ON dbo.[Order] (BuyerId)
        INCLUDE (BatchId, TransactionDate, TotalPaid, PaymentStatus, DeliveryStatus);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.OrderDetail')
        AND name = N'IX_OrderDetail_OrderId'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_OrderDetail_OrderId
        ON dbo.OrderDetail (OrderId)
        INCLUDE (PackageId, Quantity, UnitPrice);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.OrderDetail')
        AND name = N'IX_OrderDetail_PackageId'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_OrderDetail_PackageId
        ON dbo.OrderDetail (PackageId);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Payment')
        AND name = N'IX_Payment_OrderId'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Payment_OrderId
        ON dbo.Payment (OrderId)
        INCLUDE (Status, Amount, PaymentIntentId, UpdatedAt);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Payment')
        AND name = N'UX_Payment_PaymentIntentId'
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_Payment_PaymentIntentId
        ON dbo.Payment (PaymentIntentId)
        WHERE PaymentIntentId IS NOT NULL;
END;
GO

IF TYPE_ID(N'dbo.OrderPackageItemType') IS NULL
BEGIN
    CREATE TYPE dbo.OrderPackageItemType AS TABLE (
        PackageId INT NOT NULL,
        Quantity INT NOT NULL
    );
END;
GO