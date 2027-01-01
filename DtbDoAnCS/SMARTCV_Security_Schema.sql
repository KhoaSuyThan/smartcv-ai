-- =========================================================================
-- SMARTCV SECURITY SCHEMA (SEC-01 & SEC-02)
-- 1. Mở rộng bảng Companies thêm OwnerUserID (chủ sở hữu công ty)
-- 2. Tạo bảng CompanyJoinRequests (duyệt HR gia nhập doanh nghiệp có sẵn)
-- 3. Mở rộng bảng UpgradeRequests thêm OrderCode, PackageType, ExpectedAmount
-- Script hoàn toàn idempotent (an toàn chạy lại nhiều lần).
-- =========================================================================

-- 1. Companies.OwnerUserID
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Companies')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Companies') AND name = 'OwnerUserID')
    BEGIN
        ALTER TABLE [dbo].[Companies] ADD [OwnerUserID] INT NULL;
    END

    IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Companies_Users_OwnerUserID')
    BEGIN
        ALTER TABLE [dbo].[Companies]
            ADD CONSTRAINT [FK_Companies_Users_OwnerUserID]
            FOREIGN KEY ([OwnerUserID]) REFERENCES [dbo].[Users]([UserID]) ON DELETE NO ACTION;
    END

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Companies_OwnerUserID' AND object_id = OBJECT_ID('Companies'))
    BEGIN
        CREATE INDEX [IX_Companies_OwnerUserID] ON [dbo].[Companies] ([OwnerUserID]);
    END

    -- Backfill chủ sở hữu cho các công ty đã tồn tại bằng Recruiter đầu tiên (UserID nhỏ nhất)
    UPDATE c
    SET c.[OwnerUserID] = u.[MinUserID]
    FROM [dbo].[Companies] c
    INNER JOIN (
        SELECT [CompanyID], MIN([UserID]) AS [MinUserID]
        FROM [dbo].[Users]
        WHERE [CompanyID] IS NOT NULL AND [Role] = 'Recruiter'
        GROUP BY [CompanyID]
    ) u ON c.[CompanyID] = u.[CompanyID]
    WHERE c.[OwnerUserID] IS NULL;
END
GO

-- 2. Bảng CompanyJoinRequests
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CompanyJoinRequests')
BEGIN
    CREATE TABLE [dbo].[CompanyJoinRequests] (
        [RequestID]        INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserID]           INT NOT NULL,
        [CompanyID]        INT NOT NULL,
        [Status]           INT NOT NULL DEFAULT 0, -- 0: Pending, 1: Approved, 2: Rejected, 3: Cancelled
        [Note]             NVARCHAR(500) NULL,
        [ReviewedByUserID] INT NULL,
        [DecisionNote]     NVARCHAR(500) NULL,
        [CreatedAt]        DATETIME2 NOT NULL DEFAULT GETDATE(),
        [ReviewedAt]       DATETIME2 NULL,
        CONSTRAINT [FK_CompanyJoinRequests_Users_UserID] FOREIGN KEY ([UserID]) REFERENCES [dbo].[Users]([UserID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CompanyJoinRequests_Companies_CompanyID] FOREIGN KEY ([CompanyID]) REFERENCES [dbo].[Companies]([CompanyID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CompanyJoinRequests_Users_ReviewedBy] FOREIGN KEY ([ReviewedByUserID]) REFERENCES [dbo].[Users]([UserID]) ON DELETE NO ACTION
    );

    CREATE INDEX [IX_CompanyJoinRequests_CompanyID_Status] ON [dbo].[CompanyJoinRequests] ([CompanyID], [Status]);
    CREATE INDEX [IX_CompanyJoinRequests_UserID_Status] ON [dbo].[CompanyJoinRequests] ([UserID], [Status]);
END
GO

-- 3. UpgradeRequests: OrderCode, PackageType, ExpectedAmount
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'UpgradeRequests')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('UpgradeRequests') AND name = 'OrderCode')
        ALTER TABLE [dbo].[UpgradeRequests] ADD [OrderCode] BIGINT NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('UpgradeRequests') AND name = 'PackageType')
        ALTER TABLE [dbo].[UpgradeRequests] ADD [PackageType] NVARCHAR(50) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('UpgradeRequests') AND name = 'ExpectedAmount')
        ALTER TABLE [dbo].[UpgradeRequests] ADD [ExpectedAmount] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_UpgradeRequests_OrderCode' AND object_id = OBJECT_ID('UpgradeRequests'))
        CREATE INDEX [IX_UpgradeRequests_OrderCode] ON [dbo].[UpgradeRequests] ([OrderCode]);
END
GO

-- 4. Users: IsLocked (Khóa / Mở khóa tài khoản tức thì bởi Quản trị viên)
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'IsLocked')
        ALTER TABLE [dbo].[Users] ADD [IsLocked] BIT NOT NULL CONSTRAINT [DF_Users_IsLocked] DEFAULT 0;
END
GO
