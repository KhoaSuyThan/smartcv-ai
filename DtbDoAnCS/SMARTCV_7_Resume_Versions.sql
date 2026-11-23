-- ============================================================================
-- SCRIPT MIGRATION: SMARTCV-7 - QUẢN LÝ PHIÊN BẢN CV THEO VỊ TRÍ ỨNG TUYỂN
-- Ngày cập nhật: 2026-11-21
-- Tác vụ: Bổ sung các cột ParentResumeID, TargetJobID, TargetCompanyName
-- và thiết lập các khóa ngoại, chỉ mục hỗ trợ truy vấn nhanh, toàn vẹn dữ liệu
-- ============================================================================

USE DoAnWebCS;
GO

-- 1. Bổ sung cột ParentResumeID (Trỏ về CV gốc - Master CV)
IF COL_LENGTH('Resumes', 'ParentResumeID') IS NULL
BEGIN
    ALTER TABLE Resumes ADD ParentResumeID INT NULL;
    PRINT 'Đã thêm cột ParentResumeID vào bảng Resumes.';
END
GO

-- 2. Tạo khóa ngoại tự tham chiếu FK_Resumes_ParentResume
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Resumes_ParentResume')
BEGIN
    ALTER TABLE Resumes 
    ADD CONSTRAINT FK_Resumes_ParentResume 
    FOREIGN KEY (ParentResumeID) REFERENCES Resumes(ResumeID);
    PRINT 'Đã tạo khóa ngoại FK_Resumes_ParentResume.';
END
GO

-- 3. Tạo chỉ mục tối ưu truy vấn theo CV gốc
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Resumes_ParentResumeID' AND object_id = OBJECT_ID('Resumes'))
BEGIN
    CREATE INDEX IX_Resumes_ParentResumeID ON Resumes(ParentResumeID);
    PRINT 'Đã tạo chỉ mục IX_Resumes_ParentResumeID.';
END
GO

-- 4. Bổ sung cột TargetJobID (Liên kết tới tin tuyển dụng)
IF COL_LENGTH('Resumes', 'TargetJobID') IS NULL
BEGIN
    ALTER TABLE Resumes ADD TargetJobID INT NULL;
    PRINT 'Đã thêm cột TargetJobID vào bảng Resumes.';
END
GO

-- 5. Tạo khóa ngoại FK_Resumes_TargetJob với ON DELETE SET NULL
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Resumes_TargetJob')
BEGIN
    ALTER TABLE Resumes 
    ADD CONSTRAINT FK_Resumes_TargetJob 
    FOREIGN KEY (TargetJobID) REFERENCES Jobs(JobID) ON DELETE SET NULL;
    PRINT 'Đã tạo khóa ngoại FK_Resumes_TargetJob (ON DELETE SET NULL).';
END
GO

-- 6. Tạo chỉ mục tối ưu truy vấn theo Job
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Resumes_TargetJobID' AND object_id = OBJECT_ID('Resumes'))
BEGIN
    CREATE INDEX IX_Resumes_TargetJobID ON Resumes(TargetJobID);
    PRINT 'Đã tạo chỉ mục IX_Resumes_TargetJobID.';
END
GO

-- 7. Bổ sung cột TargetCompanyName (Lưu tên nhà tuyển dụng/công ty mục tiêu)
IF COL_LENGTH('Resumes', 'TargetCompanyName') IS NULL
BEGIN
    ALTER TABLE Resumes ADD TargetCompanyName NVARCHAR(255) NULL;
    PRINT 'Đã thêm cột TargetCompanyName vào bảng Resumes.';
END
GO

PRINT 'Hoàn tất migration SMARTCV-7 thành công!';
GO
