using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using DoAnCS.Data;
using DoAnCS.Models;

namespace DoAnCS.Services
{
    /// <summary>
    /// Dịch vụ quản lý danh mục mẫu CV của SmartCV Canvas Studio.
    /// Đọc dữ liệu trực tiếp từ bảng CSDL CanvasTemplates (kèm fallback bộ nhớ tĩnh an toàn).
    /// </summary>
    public static class CanvasTemplateService
    {
        public const string KeyModernMinimalist = "modern-minimalist";
        public const string KeyProfessionalTwoColumn = "professional-two-column";
        public const string KeyCreativeTimeline = "creative-timeline";

        private static readonly Dictionary<string, CanvasTemplateMetadata> _fallbackCatalog = new(StringComparer.OrdinalIgnoreCase)
        {
            [KeyModernMinimalist] = new CanvasTemplateMetadata
            {
                Key = KeyModernMinimalist,
                Name = "Modern Minimalist",
                Category = "IT / Kỹ sư Phần mềm",
                LayoutType = "single-column",
                Description = "Bố cục 1 cột thoáng đãng, phân cấp typography font Inter sắc nét, tối ưu cho bộ quét ATS và phong cách hiện đại.",
                Badge = "Khuyên dùng cho Tech / Dev",
                AccentColor = "#0f172a",
                Features = new[] { "Thiết kế đơn cột ATS Parser Friendly", "Typography phân cấp rõ nét", "Tối ưu hóa ngắt trang tự động" }
            },
            [KeyProfessionalTwoColumn] = new CanvasTemplateMetadata
            {
                Key = KeyProfessionalTwoColumn,
                Name = "Professional Two-Column",
                Category = "Kinh doanh / Doanh nghiệp",
                LayoutType = "two-column",
                Description = "Bố cục 2 cột với sidebar màu xanh Navy thanh lịch (#1e3a8a). Phân tách rõ ràng thông tin liên hệ và lộ trình kinh nghiệm.",
                Badge = "Thương hiệu & Doanh nghiệp",
                AccentColor = "#1e3a8a",
                Features = new[] { "Sidebar chuyên biệt cho liên hệ & kỹ năng", "Khối kinh nghiệm làm việc rộng rãi", "Tương thích chuyển đổi dữ liệu Vue" }
            },
            [KeyCreativeTimeline] = new CanvasTemplateMetadata
            {
                Key = KeyCreativeTimeline,
                Name = "Creative Timeline",
                Category = "Product / Marketing / Thiết kế",
                LayoutType = "single-column",
                Description = "Bố cục trục thời gian (Timeline) hiện đại với điểm nhấn màu tím Indigo (#6366f1). Lý tưởng cho ngành Product, Marketing và Thiết kế.",
                Badge = "Sáng tạo & Hiện đại",
                AccentColor = "#6366f1",
                Features = new[] { "Trục dọc Timeline kết nối các mốc công việc", "Thẻ kỹ năng nổi bật dạng pill", "Phong cách trẻ trung chuẩn Canva" }
            }
        };

        /// <summary>
        /// Lấy toàn bộ danh sách mẫu đang kích hoạt từ bảng SQL CanvasTemplates
        /// </summary>
        public static async Task<IReadOnlyList<CanvasTemplateMetadata>> GetTemplatesAsync(AppDbContext context)
        {
            var dbTemplates = await context.CanvasTemplates
                .AsNoTracking()
                .Where(t => t.IsActive)
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.Id)
                .ToListAsync();

            if (!dbTemplates.Any())
            {
                return _fallbackCatalog.Values.ToList();
            }

            return dbTemplates.Select(MapToMetadata).ToList();
        }

        public static IReadOnlyList<CanvasTemplateMetadata> GetTemplates()
        {
            return _fallbackCatalog.Values.ToList();
        }

        public static async Task<CanvasTemplate?> GetDbTemplateByKeyAsync(AppDbContext context, string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            string cleanKey = key.Trim();
            return await context.CanvasTemplates
                .FirstOrDefaultAsync(t => t.IsActive && t.TemplateKey == cleanKey);
        }

        public static bool IsValidTemplateKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            return _fallbackCatalog.ContainsKey(key.Trim());
        }

        public static string GetTemplateName(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "Mẫu Canvas Tiêu Chuẩn";
            return _fallbackCatalog.TryGetValue(key.Trim(), out var meta) ? meta.Name : "Mẫu Canvas Tiêu Chuẩn";
        }

        /// <summary>
        /// Tạo dữ liệu khởi đầu tách riêng: Content Envelope nhẹ (lưu vào Resumes.JsonContent)
        /// và Design Document (lưu vào bảng ResumeCanvasDocuments), kết hợp SampleData theo ngành nghề.
        /// </summary>
        public static (JObject ContentEnvelope, ResumeCanvasDocument DesignDocument) CreateInitialCanvasRecords(
            CanvasTemplate? dbTemplate,
            string templateKey,
            string fullName,
            string email,
            string? phone = null,
            string? address = null)
        {
            string sanitizedKey = dbTemplate?.TemplateKey
                ?? (IsValidTemplateKey(templateKey) ? templateKey.Trim().ToLowerInvariant() : KeyModernMinimalist);

            string safeName = string.IsNullOrWhiteSpace(fullName) ? "Họ và tên" : fullName.Trim();
            string safeEmail = email?.Trim() ?? string.Empty;

            JObject generalObj;
            JToken sectionsToken;
            bool hasSampleContent = false;

            if (!string.IsNullOrWhiteSpace(dbTemplate?.SampleDataJson))
            {
                try
                {
                    var sampleObj = JObject.Parse(dbTemplate.SampleDataJson);
                    generalObj = (sampleObj["general"] as JObject) ?? new JObject();
                    // Điền sẵn thông tin liên hệ thật của tài khoản user vào khung dữ liệu mẫu
                    generalObj["fullName"] = safeName;
                    if (!string.IsNullOrEmpty(safeEmail)) generalObj["email"] = safeEmail;
                    if (!string.IsNullOrWhiteSpace(phone)) generalObj["phone"] = phone;
                    if (!string.IsNullOrWhiteSpace(address)) generalObj["address"] = address;

                    sectionsToken = NormalizeSectionsToArray(sampleObj["sections"]);
                    hasSampleContent = true;
                }
                catch
                {
                    generalObj = CreateDefaultGeneralObject(safeName, safeEmail, phone, address);
                    sectionsToken = NormalizeSectionsToArray(CreateEmptySectionsObject());
                }
            }
            else
            {
                generalObj = CreateDefaultGeneralObject(safeName, safeEmail, phone, address);
                sectionsToken = NormalizeSectionsToArray(CreateEmptySectionsObject());
            }

            JObject designDocJson = CreateEmptyDesignDocumentJson();
            bool needsInitialLayout = true;

            if (!string.IsNullOrWhiteSpace(dbTemplate?.BlueprintJson))
            {
                try
                {
                    var parsedBlueprint = JObject.Parse(dbTemplate.BlueprintJson);
                    // Nếu Blueprint chứa mảng pages dựng sẵn có phần tử (mẫu xuất trực tiếp từ Admin) thì nạp luôn;
                    // Nếu là Declarative Blueprint (staticElements + flows) thì đánh dấu needsInitialLayout để Blueprint Engine biên dịch động.
                    if (parsedBlueprint["pages"] is JArray bpPages && bpPages.Count > 0 &&
                        (bpPages[0]?["elements"] as JArray)?.Count > 0)
                    {
                        designDocJson = parsedBlueprint;
                        needsInitialLayout = false;
                    }
                }
                catch
                {
                    designDocJson = CreateEmptyDesignDocumentJson();
                    needsInitialLayout = true;
                }
            }

            var contentEnvelope = new JObject
            {
                ["schemaVersion"] = 2,
                ["editor"] = "canvas",
                ["general"] = generalObj,
                ["sections"] = sectionsToken,
                ["metadata"] = new JObject
                {
                    ["templateKey"] = sanitizedKey,
                    ["isSampleContent"] = hasSampleContent,
                    ["needsInitialLayout"] = needsInitialLayout,
                    ["createdAt"] = DateTime.UtcNow.ToString("o"),
                    ["updatedAt"] = DateTime.UtcNow.ToString("o")
                }
            };

            contentEnvelope = CanvasDataProjector.ProjectCanvasPayload(contentEnvelope);

            int pageCount = (designDocJson["pages"] as JArray)?.Count ?? 1;
            var designRecord = new ResumeCanvasDocument
            {
                SchemaVersion = 2,
                ThemeConfigJson = dbTemplate?.ThemeJson,
                PagesJson = designDocJson.ToString(Formatting.None),
                UnplacedItemsJson = null,
                PageCount = Math.Max(1, pageCount),
                UpdatedAt = DateTime.UtcNow
            };

            return (contentEnvelope, designRecord);
        }

        private static JArray NormalizeSectionsToArray(JToken? rawSections)
        {
            if (rawSections is JArray arr)
            {
                return arr;
            }

            var result = new JArray();
            if (rawSections is JObject dict)
            {
                foreach (var prop in dict.Properties())
                {
                    if (prop.Value is not JObject secObj) continue;
                    string secId = prop.Name.Trim().ToLowerInvariant();
                    result.Add(new JObject
                    {
                        ["id"] = secId,
                        ["type"] = secObj["type"]?.ToString() ?? secId,
                        ["title"] = secObj["title"]?.ToString() ?? prop.Name,
                        ["isVisible"] = (bool?)secObj["isVisible"] ?? true,
                        ["items"] = (secObj["items"] as JArray) ?? new JArray()
                    });
                }
            }
            return result;
        }

        private static JObject CreateDefaultGeneralObject(string safeName, string safeEmail, string? phone, string? address)
        {
            return new JObject
            {
                ["fullName"] = safeName,
                ["jobTitle"] = "Chuyên viên",
                ["email"] = safeEmail,
                ["phone"] = phone ?? string.Empty,
                ["address"] = address ?? string.Empty,
                ["summary"] = string.Empty
            };
        }

        private static JObject CreateEmptySectionsObject()
        {
            return new JObject
            {
                ["experience"] = new JObject { ["title"] = "Kinh nghiệm làm việc", ["isVisible"] = true, ["items"] = new JArray() },
                ["education"] = new JObject { ["title"] = "Học vấn & Bằng cấp", ["isVisible"] = true, ["items"] = new JArray() },
                ["skills"] = new JObject { ["title"] = "Kỹ năng chuyên môn", ["isVisible"] = true, ["items"] = new JArray() }
            };
        }

        public static JObject CreateEmptyDesignDocumentJson()
        {
            return new JObject
            {
                ["pageSize"] = new JObject
                {
                    ["widthMm"] = 210,
                    ["heightMm"] = 297,
                    ["widthPx"] = 794,
                    ["heightPx"] = 1123
                },
                ["pages"] = new JArray
                {
                    new JObject
                    {
                        ["id"] = "page-1",
                        ["pageIndex"] = 1,
                        ["elements"] = new JArray()
                    }
                }
            };
        }

        private static CanvasTemplateMetadata MapToMetadata(CanvasTemplate t)
        {
            string[] features = Array.Empty<string>();
            if (!string.IsNullOrWhiteSpace(t.FeaturesJson))
            {
                try
                {
                    features = JsonConvert.DeserializeObject<string[]>(t.FeaturesJson) ?? Array.Empty<string>();
                }
                catch { }
            }

            JObject? themeObj = null;
            if (!string.IsNullOrWhiteSpace(t.ThemeJson))
            {
                try { themeObj = JObject.Parse(t.ThemeJson); } catch { }
            }

            JObject? sampleObj = null;
            if (!string.IsNullOrWhiteSpace(t.SampleDataJson))
            {
                try { sampleObj = JObject.Parse(t.SampleDataJson); } catch { }
            }

            JObject? blueprintObj = null;
            if (!string.IsNullOrWhiteSpace(t.BlueprintJson))
            {
                try { blueprintObj = JObject.Parse(t.BlueprintJson); } catch { }
            }

            return new CanvasTemplateMetadata
            {
                Id = t.Id,
                Key = t.TemplateKey,
                Name = t.TemplateName,
                Category = t.IndustryCategory,
                LayoutType = t.LayoutType,
                PrimaryFont = t.PrimaryFont,
                Description = t.Description ?? string.Empty,
                Badge = t.Badge,
                AccentColor = t.AccentColor,
                IsPremium = t.IsPremium,
                UsageCount = t.UsageCount,
                Features = features,
                ThumbnailSvg = t.ThumbnailSvg ?? string.Empty,
                ThumbnailUrl = t.ThumbnailUrl,
                Theme = themeObj,
                SampleData = sampleObj,
                Blueprint = blueprintObj
            };
        }
    }

    public class CanvasTemplateMetadata
    {
        [JsonProperty("id")]
        public int Id { get; set; }
        [JsonProperty("key")]
        public string Key { get; set; } = string.Empty;
        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;
        [JsonProperty("category")]
        public string Category { get; set; } = string.Empty;
        [JsonProperty("layoutType")]
        public string LayoutType { get; set; } = "single-column";
        [JsonProperty("primaryFont")]
        public string PrimaryFont { get; set; } = "Inter, sans-serif";
        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;
        [JsonProperty("badge")]
        public string Badge { get; set; } = string.Empty;
        [JsonProperty("accentColor")]
        public string AccentColor { get; set; } = "#0f172a";
        [JsonProperty("isPremium")]
        public bool IsPremium { get; set; }
        [JsonProperty("usageCount")]
        public int UsageCount { get; set; }
        [JsonProperty("features")]
        public string[] Features { get; set; } = Array.Empty<string>();
        [JsonProperty("thumbnailSvg")]
        public string ThumbnailSvg { get; set; } = string.Empty;
        [JsonProperty("thumbnailUrl")]
        public string? ThumbnailUrl { get; set; }
        [JsonProperty("theme")]
        public JObject? Theme { get; set; }
        [JsonProperty("sampleData")]
        public JObject? SampleData { get; set; }
        [JsonProperty("blueprint")]
        public JObject? Blueprint { get; set; }
    }
}
