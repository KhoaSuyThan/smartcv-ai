-- ============================================================================
-- SMARTCV: Bổ sung cột PrimaryPortfolioResumeId vào bảng Users
-- Mục đích: Khóa cứng 1 CV (hệ thống hoặc PDF tải lên) làm Portfolio chính trên /Account/Profile
-- Chạy an toàn nhiều lần (idempotent)
-- ============================================================================
IF COL_LENGTH('dbo.Users', 'PrimaryPortfolioResumeId') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD PrimaryPortfolioResumeId INT NULL;
    PRINT N'Đã bổ sung cột Users.PrimaryPortfolioResumeId.';
END
GO
