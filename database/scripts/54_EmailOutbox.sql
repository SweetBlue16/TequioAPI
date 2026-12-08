IF OBJECT_ID('dbo.EmailOutbox', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmailOutbox (
        Id BIGINT IDENTITY PRIMARY KEY,
        JobKey NVARCHAR(160) NOT NULL UNIQUE,
        Payload NVARCHAR(MAX) NULL,
        CodeId INT NULL REFERENCES dbo.VerificationCode(Id),
        State VARCHAR(12) NOT NULL DEFAULT 'Pending',
        Attempts INT NOT NULL DEFAULT 0,
        AvailableAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        Claim UNIQUEIDENTIFIER NULL,
        CONSTRAINT CK_EmailOutbox_State CHECK (State IN ('Pending','Sending','Delivered','Expired','Failed'))
    );
    CREATE INDEX IX_EmailOutbox_Ready ON dbo.EmailOutbox(State,AvailableAt) INCLUDE (Attempts);
END;
GO
