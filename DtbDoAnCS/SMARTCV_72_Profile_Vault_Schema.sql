-- =============================================================================
-- SMARTCV-72: Bảng Kho thông tin cá nhân tái sử dụng (Profile Vault)
-- Cho phép ứng viên lưu cố định 7 nhóm mục CV, tối đa 3 ảnh đại diện ưu tiên
-- và 4 liên kết IT (GitHub/GitLab, Portfolio, LinkedIn, Địa chỉ).
-- Script idempotent (an toàn chạy nhiều lần trên SQL Server).
-- Không ALTER TABLE bất kỳ bảng lõi nào (Users, Resumes, ResumeCanvasDocuments).
-- =============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserProfileBlocks')
BEGIN
    CREATE TABLE [UserProfileBlocks] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserID] INT NOT NULL,
        [Category] NVARCHAR(32) NOT NULL, -- education, experience, project, certificate, award, skill, hobby, avatar, contact_links
        [Title] NVARCHAR(180) NOT NULL CONSTRAINT [DF_UserProfileBlocks_Title] DEFAULT (N''),
        [Organization] NVARCHAR(180) NULL,
        [TimeRange] NVARCHAR(80) NULL,
        [DescriptionHtml] NVARCHAR(MAX) NULL,
        [ContentJson] NVARCHAR(MAX) NULL, -- lưu roleTags, metadata avatar (fileName/mimeType), hoặc JSON 4 liên kết IT
        [IsDefault] BIT NOT NULL CONSTRAINT [DF_UserProfileBlocks_IsDefault] DEFAULT (0),
        [DisplayOrder] INT NOT NULL CONSTRAINT [DF_UserProfileBlocks_DisplayOrder] DEFAULT (0),
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_UserProfileBlocks_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_UserProfileBlocks_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_UserProfileBlocks_Users] FOREIGN KEY ([UserID]) REFERENCES [Users]([UserID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM sys.indexes
    WHERE name = 'IX_UserProfileBlocks_User_Category_Order'
      AND object_id = OBJECT_ID('UserProfileBlocks')
)
BEGIN
    CREATE INDEX [IX_UserProfileBlocks_User_Category_Order]
        ON [UserProfileBlocks]([UserID], [Category], [DisplayOrder]);
END;
