using System.Threading.Tasks;
using DoAnCS.Data;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Khởi tạo tự động bảng UserProfileBlocks (SQL Server) phục vụ Kho cá nhân Profile Vault (SMARTCV-72).
    /// Chạy idempotent mỗi khi ứng dụng khởi động để đồng bộ schema an toàn trên mọi môi trường.
    /// </summary>
    public static class ProfileBlocksDatabaseInitializer
    {
        public static async Task EnsureSchemaAsync(AppDbContext context)
        {
            const string sql = @"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserProfileBlocks')
BEGIN
    CREATE TABLE [UserProfileBlocks] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserID] INT NOT NULL,
        [Category] NVARCHAR(32) NOT NULL,
        [Title] NVARCHAR(180) NOT NULL CONSTRAINT [DF_UserProfileBlocks_Title] DEFAULT (N''),
        [Organization] NVARCHAR(180) NULL,
        [TimeRange] NVARCHAR(80) NULL,
        [DescriptionHtml] NVARCHAR(MAX) NULL,
        [ContentJson] NVARCHAR(MAX) NULL,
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
";

            await context.Database.ExecuteSqlRawAsync(sql);
        }
    }
}
