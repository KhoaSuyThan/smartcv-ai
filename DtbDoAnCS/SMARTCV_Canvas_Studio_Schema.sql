-- ============================================================================
-- SCRIPT MIGRATION: SMARTCV CANVAS STUDIO - KIẾN TRÚC CSDL RIÊNG BIỆT (GĐ 1B)
-- Ngày cập nhật: 2026-11-22
-- Tác vụ:
--   1. Tạo bảng danh mục mẫu CanvasTemplates (lưu JSON Blueprint & Sample Data)
--   2. Mở rộng bảng Resumes (thêm EditorType có Index & CanvasTemplateId FK)
--   3. Tạo bảng ResumeCanvasDocuments (1-1 với Resumes, tách phần đồ họa nặng)
--   4. Tạo bảng ResumeCanvasAssets (quản lý ảnh upload, tránh Multiple Cascade Paths)
-- ============================================================================

USE DoAnWebCS;
GO

-- 1. TẠO BẢNG DANH MỤC MẪU CV CANVAS STUDIO (CanvasTemplates)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'CanvasTemplates')
BEGIN
    CREATE TABLE CanvasTemplates (
        Id INT PRIMARY KEY IDENTITY(1,1),
        TemplateKey NVARCHAR(80) NOT NULL,
        TemplateName NVARCHAR(150) NOT NULL,
        IndustryCategory NVARCHAR(80) NOT NULL DEFAULT N'Đa ngành nghề',
        LayoutType NVARCHAR(40) NOT NULL DEFAULT 'single-column',
        Badge NVARCHAR(80) NOT NULL DEFAULT N'Chuẩn ATS',
        Description NVARCHAR(500) NULL,
        PrimaryFont NVARCHAR(100) NOT NULL DEFAULT 'Inter, sans-serif',
        AccentColor NVARCHAR(20) NOT NULL DEFAULT '#0f172a',
        ThumbnailSvg NVARCHAR(MAX) NULL,
        ThumbnailUrl NVARCHAR(300) NULL,
        FeaturesJson NVARCHAR(MAX) NULL,
        ThemeJson NVARCHAR(MAX) NULL,
        SampleDataJson NVARCHAR(MAX) NULL,
        BlueprintJson NVARCHAR(MAX) NULL,
        IsPremium BIT NOT NULL DEFAULT 0,
        IsActive BIT NOT NULL DEFAULT 1,
        SortOrder INT NOT NULL DEFAULT 0,
        UsageCount INT NOT NULL DEFAULT 0,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );

    CREATE UNIQUE INDEX IX_CanvasTemplates_TemplateKey ON CanvasTemplates(TemplateKey);
    PRINT N'Đã tạo bảng CanvasTemplates và chỉ mục IX_CanvasTemplates_TemplateKey.';
END
GO

-- 2. MỞ RỘNG BẢNG Resumes: EditorType & CanvasTemplateId
IF COL_LENGTH('Resumes', 'EditorType') IS NULL
BEGIN
    ALTER TABLE Resumes ADD EditorType NVARCHAR(20) NOT NULL CONSTRAINT DF_Resumes_EditorType DEFAULT 'vue';
    PRINT N'Đã thêm cột EditorType vào bảng Resumes.';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Resumes_EditorType' AND object_id = OBJECT_ID('Resumes'))
BEGIN
    CREATE INDEX IX_Resumes_EditorType ON Resumes(EditorType);
    PRINT N'Đã tạo chỉ mục IX_Resumes_EditorType.';
END
GO

IF COL_LENGTH('Resumes', 'CanvasTemplateId') IS NULL
BEGIN
    ALTER TABLE Resumes ADD CanvasTemplateId INT NULL;
    PRINT N'Đã thêm cột CanvasTemplateId vào bảng Resumes.';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Resumes_CanvasTemplates')
BEGIN
    ALTER TABLE Resumes
    ADD CONSTRAINT FK_Resumes_CanvasTemplates
    FOREIGN KEY (CanvasTemplateId) REFERENCES CanvasTemplates(Id) ON DELETE SET NULL;
    PRINT N'Đã tạo khóa ngoại FK_Resumes_CanvasTemplates (ON DELETE SET NULL).';
END
GO

-- 3. TẠO BẢNG LƯU CẤU TRÚC TRANG A4 RIÊNG BIỆT (ResumeCanvasDocuments - Quan hệ 1-1)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ResumeCanvasDocuments')
BEGIN
    CREATE TABLE ResumeCanvasDocuments (
        ResumeID INT PRIMARY KEY,
        SchemaVersion INT NOT NULL DEFAULT 1,
        ThemeConfigJson NVARCHAR(MAX) NULL,
        PagesJson NVARCHAR(MAX) NOT NULL,
        UnplacedItemsJson NVARCHAR(MAX) NULL,
        PageCount INT NOT NULL DEFAULT 1,
        UpdatedAt DATETIME NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_ResumeCanvasDocuments_Resumes
            FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE
    );
    PRINT N'Đã tạo bảng ResumeCanvasDocuments (1-1 với Resumes).';
END
GO

-- 4. TẠO BẢNG QUẢN LÝ TÀI NGUYÊN ẢNH UPLOAD (ResumeCanvasAssets - Quan hệ 1-N)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ResumeCanvasAssets')
BEGIN
    CREATE TABLE ResumeCanvasAssets (
        AssetId INT PRIMARY KEY IDENTITY(1,1),
        ResumeID INT NOT NULL,
        UserID INT NOT NULL,
        OriginalFileName NVARCHAR(255) NOT NULL,
        StoredFileName NVARCHAR(255) NOT NULL,
        RelativePath NVARCHAR(500) NOT NULL,
        MimeType NVARCHAR(50) NOT NULL DEFAULT 'image/png',
        FileSizeBytes BIGINT NOT NULL DEFAULT 0,
        CreatedAt DATETIME NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_ResumeCanvasAssets_Resumes
            FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE,
        CONSTRAINT FK_ResumeCanvasAssets_Users
            FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION
    );

    CREATE INDEX IX_ResumeCanvasAssets_ResumeID ON ResumeCanvasAssets(ResumeID);
    PRINT N'Đã tạo bảng ResumeCanvasAssets và chỉ mục IX_ResumeCanvasAssets_ResumeID.';
END
GO

-- 5. CẬP NHẬT PHÂN LOẠI EditorType CHO DỮ LIỆU HIỆN CÓ
UPDATE Resumes
SET EditorType = 'pdf'
WHERE EditorType = 'vue'
  AND (FileUploadUrl IS NOT NULL AND LTRIM(RTRIM(FileUploadUrl)) <> ''
       OR JsonContent LIKE '%"is_pdf_upload":true%');

UPDATE Resumes
SET EditorType = 'canvas'
WHERE EditorType = 'vue'
  AND (Title LIKE N'CV Canvas:%'
       OR JsonContent LIKE '%"editor":"canvas"%'
       OR JsonContent LIKE '%"editor":"canvas-beta"%');
GO

PRINT N'Hoàn tất khởi tạo Schema SmartCV Canvas Studio thành công!';
GO
