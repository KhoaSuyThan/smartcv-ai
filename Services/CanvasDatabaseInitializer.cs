using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using DoAnCS.Data;
using DoAnCS.Models;

namespace DoAnCS.Services
{
    /// <summary>
    /// Khởi tạo Schema CSDL idempotent, tự động di chuyển dữ liệu CV Canvas cũ sang bảng riêng
    /// và đồng bộ danh mục mẫu từ thư mục Data/CanvasTemplates/*.json khi ứng dụng khởi động.
    /// </summary>
    public static class CanvasDatabaseInitializer
    {
        public static async Task EnsureSchemaAndSeedAsync(AppDbContext context, IWebHostEnvironment env)
        {
            // 1. Tạo bảng, cột, khóa ngoại và chỉ mục an toàn (Idempotent DDL)
            await context.Database.ExecuteSqlRawAsync(@"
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
                END

                IF COL_LENGTH('Resumes', 'EditorType') IS NULL
                BEGIN
                    ALTER TABLE Resumes ADD EditorType NVARCHAR(20) NOT NULL CONSTRAINT DF_Resumes_EditorType DEFAULT 'vue';
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Resumes_EditorType' AND object_id = OBJECT_ID('Resumes'))
                BEGIN
                    CREATE INDEX IX_Resumes_EditorType ON Resumes(EditorType);
                END

                IF COL_LENGTH('Resumes', 'CanvasTemplateId') IS NULL
                BEGIN
                    ALTER TABLE Resumes ADD CanvasTemplateId INT NULL;
                END

                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Resumes_CanvasTemplates')
                BEGIN
                    ALTER TABLE Resumes
                    ADD CONSTRAINT FK_Resumes_CanvasTemplates
                    FOREIGN KEY (CanvasTemplateId) REFERENCES CanvasTemplates(Id) ON DELETE SET NULL;
                END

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
                END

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
                END
            ");

            // 2. Seeding & Đồng bộ danh mục mẫu từ thư mục Data/CanvasTemplates/*.json
            string templatesDir = Path.Combine(env.ContentRootPath, "Data", "CanvasTemplates");
            if (Directory.Exists(templatesDir))
            {
                var jsonFiles = Directory.GetFiles(templatesDir, "*.json", SearchOption.TopDirectoryOnly);
                var existingTemplates = await context.CanvasTemplates.ToListAsync();

                foreach (var filePath in jsonFiles)
                {
                    try
                    {
                        string rawJson = await File.ReadAllTextAsync(filePath);
                        var root = JObject.Parse(rawJson);
                        var meta = root["metadata"] as JObject;
                        if (meta == null) continue;
                        if ((bool?)meta["isDeleted"] == true) continue;

                        string key = meta["templateKey"]?.ToString()?.Trim() ?? "";
                        if (string.IsNullOrWhiteSpace(key)) continue;

                        string name = meta["templateName"]?.ToString() ?? key;
                        string category = meta["industryCategory"]?.ToString() ?? "Đa ngành nghề";
                        string layoutType = meta["layoutType"]?.ToString() ?? "single-column";
                        string badge = meta["badge"]?.ToString() ?? "Chuẩn ATS";
                        string? desc = meta["description"]?.ToString();
                        string primaryFont = meta["primaryFont"]?.ToString() ?? "Inter, sans-serif";
                        string accentColor = meta["accentColor"]?.ToString() ?? "#0f172a";
                        bool isPremium = (bool?)meta["isPremium"] ?? false;
                        int sortOrder = (int?)meta["sortOrder"] ?? 0;
                        string? thumbnailSvg = meta["thumbnailSvg"]?.ToString();
                        string? thumbnailUrl = meta["thumbnailUrl"]?.ToString();
                        string? featuresJson = meta["features"]?.ToString(Formatting.None);
                        string? themeJson = root["theme"]?.ToString(Formatting.None);
                        string? sampleDataJson = root["sampleData"]?.ToString(Formatting.None);
                        string? blueprintJson = root["blueprint"]?.ToString(Formatting.None);

                        var existing = existingTemplates.FirstOrDefault(t =>
                            t.TemplateKey.Equals(key, StringComparison.OrdinalIgnoreCase));

                        if (existing == null)
                        {
                            context.CanvasTemplates.Add(new CanvasTemplate
                            {
                                TemplateKey = key.ToLowerInvariant(),
                                TemplateName = name,
                                IndustryCategory = category,
                                LayoutType = layoutType,
                                Badge = badge,
                                Description = desc,
                                PrimaryFont = primaryFont,
                                AccentColor = accentColor,
                                ThumbnailSvg = thumbnailSvg,
                                ThumbnailUrl = thumbnailUrl,
                                FeaturesJson = featuresJson,
                                ThemeJson = themeJson,
                                SampleDataJson = sampleDataJson,
                                BlueprintJson = blueprintJson,
                                IsPremium = isPremium,
                                IsActive = true,
                                SortOrder = sortOrder,
                                UsageCount = 0,
                                CreatedAt = DateTime.Now,
                                UpdatedAt = DateTime.Now
                            });
                        }
                        else
                        {
                            // Cập nhật metadata, theme, sampleData & blueprint mới nhất từ file nguồn, bảo toàn UsageCount & IsActive
                            existing.TemplateName = name;
                            existing.IndustryCategory = category;
                            existing.LayoutType = layoutType;
                            existing.Badge = badge;
                            existing.Description = desc;
                            existing.PrimaryFont = primaryFont;
                            existing.AccentColor = accentColor;
                            if (!string.IsNullOrEmpty(thumbnailSvg)) existing.ThumbnailSvg = thumbnailSvg;
                            if (!string.IsNullOrEmpty(thumbnailUrl)) existing.ThumbnailUrl = thumbnailUrl;
                            existing.FeaturesJson = featuresJson;
                            existing.ThemeJson = themeJson;
                            existing.SampleDataJson = sampleDataJson;
                            if (!string.IsNullOrEmpty(blueprintJson)) existing.BlueprintJson = blueprintJson;
                            existing.IsPremium = isPremium;
                            existing.SortOrder = sortOrder;
                            existing.UpdatedAt = DateTime.Now;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[CanvasDatabaseInitializer] Bỏ qua file mẫu lỗi '{Path.GetFileName(filePath)}': {ex.Message}");
                    }
                }

                await context.SaveChangesAsync();
            }

            // 3. Phân loại EditorType & Tự động di chuyển các CV Canvas hiện có sang bảng ResumeCanvasDocuments
            await context.Database.ExecuteSqlRawAsync(@"
                UPDATE Resumes
                SET EditorType = 'pdf'
                WHERE EditorType = 'vue'
                  AND ((FileUploadUrl IS NOT NULL AND LTRIM(RTRIM(FileUploadUrl)) <> '')
                       OR JsonContent LIKE '%""is_pdf_upload"":true%');

                UPDATE Resumes
                SET EditorType = 'canvas'
                WHERE EditorType = 'vue'
                  AND (Title LIKE N'CV Canvas:%'
                       OR JsonContent LIKE '%""editor"":""canvas""%'
                       OR JsonContent LIKE '%""editor"":""canvas-beta""%');
            ");

            var templateMap = await context.CanvasTemplates
                .AsNoTracking()
                .ToDictionaryAsync(t => t.TemplateKey, t => t.Id, StringComparer.OrdinalIgnoreCase);

            var existingDocIds = (await context.ResumeCanvasDocuments
                .AsNoTracking()
                .Select(d => d.ResumeID)
                .ToListAsync())
                .ToHashSet();

            var unmigratedCanvasResumes = await context.Resumes
                .Where(r => r.EditorType == "canvas" && !existingDocIds.Contains(r.ResumeID))
                .ToListAsync();

            if (unmigratedCanvasResumes.Any())
            {
                foreach (var cv in unmigratedCanvasResumes)
                {
                    try
                    {
                        JObject parsed = !string.IsNullOrWhiteSpace(cv.JsonContent) && cv.JsonContent.Trim() != "{}"
                            ? JObject.Parse(cv.JsonContent)
                            : new JObject();

                        int schemaVer = (int?)parsed["schemaVersion"] ?? 1;
                        string? tplKey = parsed["metadata"]?["templateKey"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(tplKey) && templateMap.TryGetValue(tplKey.Trim(), out int tplId))
                        {
                            cv.CanvasTemplateId = tplId;
                        }

                        var designDocObj = parsed["designDocument"] as JObject ?? new JObject
                        {
                            ["pageSize"] = new JObject { ["widthMm"] = 210, ["heightMm"] = 297, ["widthPx"] = 794, ["heightPx"] = 1123 },
                            ["pages"] = new JArray { new JObject { ["id"] = "page-1", ["pageIndex"] = 1, ["elements"] = new JArray() } }
                        };

                        int pageCount = (designDocObj["pages"] as JArray)?.Count ?? 1;
                        string? themeJson = parsed["theme"]?.ToString(Formatting.None);
                        string? unplacedJson = parsed["unplacedItems"]?.ToString(Formatting.None);

                        context.ResumeCanvasDocuments.Add(new ResumeCanvasDocument
                        {
                            ResumeID = cv.ResumeID,
                            SchemaVersion = schemaVer,
                            ThemeConfigJson = themeJson,
                            PagesJson = designDocObj.ToString(Formatting.None),
                            UnplacedItemsJson = unplacedJson,
                            PageCount = Math.Max(1, pageCount),
                            UpdatedAt = DateTime.UtcNow
                        });

                        // Thu gọn cột Resumes.JsonContent: gỡ bỏ phần đồ họa nặng đã chuyển sang ResumeCanvasDocuments
                        parsed["editor"] = "canvas";
                        parsed.Remove("designDocument");
                        parsed.Remove("theme");
                        parsed.Remove("unplacedItems");
                        cv.JsonContent = parsed.ToString(Formatting.None);
                    }
                    catch (Exception migEx)
                    {
                        Console.WriteLine($"[CanvasDatabaseInitializer] Không thể tách tài liệu #{cv.ResumeID}: {migEx.Message}");
                    }
                }

                await context.SaveChangesAsync();
                Console.WriteLine($"[CanvasDatabaseInitializer] Đã chuyển đổi {unmigratedCanvasResumes.Count} hồ sơ Canvas sang bảng ResumeCanvasDocuments.");
            }
        }
    }
}
