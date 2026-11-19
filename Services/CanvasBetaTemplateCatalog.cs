using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Danh mục mẫu CV Canvas Beta chuẩn Stage 0 (SMARTCV-54 - Giai đoạn 10)
    /// Đóng vai trò Allowlist tĩnh đáng tin cậy phía server, khớp 100% với beta-templates-registry.js
    /// </summary>
    public static class CanvasBetaTemplateCatalog
    {
        public const string KeyModernMinimalist = "modern-minimalist";
        public const string KeyProfessionalTwoColumn = "professional-two-column";
        public const string KeyCreativeTimeline = "creative-timeline";

        private static readonly Dictionary<string, CanvasBetaTemplateMetadata> _catalog = new(StringComparer.OrdinalIgnoreCase)
        {
            [KeyModernMinimalist] = new CanvasBetaTemplateMetadata
            {
                Key = KeyModernMinimalist,
                Name = "Modern Minimalist",
                Category = "Minimalist ATS",
                Description = "Bố cục 1 cột thoáng đãng, phân cấp typography font Inter sắc nét, tối ưu cho bộ quét ATS và phong cách hiện đại.",
                Badge = "Khuyên dùng cho Tech / Dev",
                AccentColor = "#0f172a",
                Features = new[] { "Thiết kế đơn cột ATS Parser Friendly", "Typography phân cấp rõ nét", "Tối ưu hóa ngắt trang tự động" },
                ThumbnailSvg = @"<svg xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 120 170"" width=""120"" height=""170"" style=""background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;""><rect x=""10"" y=""12"" width=""65"" height=""7"" rx=""1.5"" fill=""#0f172a""/><rect x=""10"" y=""22"" width=""40"" height=""4"" rx=""1"" fill=""#3b82f6""/><line x1=""10"" y1=""32"" x2=""110"" y2=""32"" stroke=""#e2e8f0"" stroke-width=""0.8""/><rect x=""10"" y=""38"" width=""30"" height=""4"" rx=""1"" fill=""#0f172a""/><rect x=""10"" y=""46"" width=""95"" height=""3"" rx=""1"" fill=""#64748b""/><rect x=""10"" y=""52"" width=""88"" height=""3"" rx=""1"" fill=""#94a3b8""/><line x1=""10"" y1=""62"" x2=""110"" y2=""62"" stroke=""#e2e8f0"" stroke-width=""0.8""/><rect x=""10"" y=""68"" width=""45"" height=""4"" rx=""1"" fill=""#0f172a""/><rect x=""10"" y=""76"" width=""35"" height=""3"" rx=""1"" fill=""#334155""/><rect x=""10"" y=""82"" width=""90"" height=""2.5"" rx=""1"" fill=""#94a3b8""/><rect x=""10"" y=""87"" width=""82"" height=""2.5"" rx=""1"" fill=""#94a3b8""/><rect x=""10"" y=""96"" width=""35"" height=""3"" rx=""1"" fill=""#334155""/><rect x=""10"" y=""102"" width=""90"" height=""2.5"" rx=""1"" fill=""#94a3b8""/><line x1=""10"" y1=""112"" x2=""110"" y2=""112"" stroke=""#e2e8f0"" stroke-width=""0.8""/><rect x=""10"" y=""118"" width=""35"" height=""4"" rx=""1"" fill=""#0f172a""/><rect x=""10"" y=""126"" width=""24"" height=""7"" rx=""3.5"" fill=""#f1f5f9"" stroke=""#cbd5e1"" stroke-width=""0.5""/><rect x=""38"" y=""126"" width=""28"" height=""7"" rx=""3.5"" fill=""#f1f5f9"" stroke=""#cbd5e1"" stroke-width=""0.5""/><rect x=""70"" y=""126"" width=""22"" height=""7"" rx=""3.5"" fill=""#f1f5f9"" stroke=""#cbd5e1"" stroke-width=""0.5""/></svg>"
            },
            [KeyProfessionalTwoColumn] = new CanvasBetaTemplateMetadata
            {
                Key = KeyProfessionalTwoColumn,
                Name = "Professional Two-Column",
                Category = "Corporate Sidebar",
                Description = "Bố cục 2 cột với sidebar màu xanh Navy thanh lịch (#1e3a8a). Phân tách rõ ràng thông tin liên hệ và lộ trình kinh nghiệm.",
                Badge = "Thương hiệu & Doanh nghiệp",
                AccentColor = "#1e3a8a",
                Features = new[] { "Sidebar chuyên biệt cho liên hệ & kỹ năng", "Khối kinh nghiệm làm việc rộng rãi", "Khớp chuẩn Spike Adapter Vue" },
                ThumbnailSvg = @"<svg xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 120 170"" width=""120"" height=""170"" style=""background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;""><rect x=""0"" y=""0"" width=""38"" height=""170"" fill=""#1e3a8a""/><circle cx=""19"" cy=""22"" r=""11"" fill=""#3b82f6"" stroke=""#ffffff"" stroke-width=""1.5""/><rect x=""6"" y=""39"" width=""26"" height=""3"" rx=""1"" fill=""#ffffff""/><rect x=""6"" y=""44"" width=""20"" height=""2"" rx=""0.5"" fill=""#93c5fd""/><rect x=""6"" y=""54"" width=""18"" height=""2.5"" rx=""1"" fill=""#93c5fd""/><rect x=""6"" y=""59"" width=""24"" height=""1.8"" rx=""0.5"" fill=""#bfdbfe""/><rect x=""6"" y=""63"" width=""22"" height=""1.8"" rx=""0.5"" fill=""#bfdbfe""/><rect x=""6"" y=""72"" width=""18"" height=""2.5"" rx=""1"" fill=""#93c5fd""/><rect x=""6"" y=""77"" width=""25"" height=""5"" rx=""2"" fill=""rgba(255,255,255,0.15)""/><rect x=""6"" y=""84"" width=""25"" height=""5"" rx=""2"" fill=""rgba(255,255,255,0.15)""/><rect x=""45"" y=""14"" width=""55"" height=""6"" rx=""1"" fill=""#0f172a""/><rect x=""45"" y=""23"" width=""38"" height=""3.5"" rx=""1"" fill=""#1e3a8a""/><line x1=""45"" y1=""33"" x2=""114"" y2=""33"" stroke=""#e2e8f0"" stroke-width=""0.8""/><rect x=""45"" y=""39"" width=""30"" height=""3"" rx=""1"" fill=""#1e3a8a""/><rect x=""45"" y=""45"" width=""65"" height=""2"" rx=""0.5"" fill=""#64748b""/><rect x=""45"" y=""49"" width=""60"" height=""2"" rx=""0.5"" fill=""#94a3b8""/><line x1=""45"" y1=""58"" x2=""114"" y2=""58"" stroke=""#e2e8f0"" stroke-width=""0.8""/><rect x=""45"" y=""64"" width=""40"" height=""3"" rx=""1"" fill=""#1e3a8a""/><rect x=""45"" y=""70"" width=""32"" height=""2.5"" rx=""0.5"" fill=""#334155""/><rect x=""45"" y=""75"" width=""65"" height=""2"" rx=""0.5"" fill=""#94a3b8""/><rect x=""45"" y=""79"" width=""58"" height=""2"" rx=""0.5"" fill=""#94a3b8""/><rect x=""45"" y=""88"" width=""32"" height=""2.5"" rx=""0.5"" fill=""#334155""/><rect x=""45"" y=""93"" width=""65"" height=""2"" rx=""0.5"" fill=""#94a3b8""/></svg>"
            },
            [KeyCreativeTimeline] = new CanvasBetaTemplateMetadata
            {
                Key = KeyCreativeTimeline,
                Name = "Creative Timeline",
                Category = "Creative / Tech",
                Description = "Bố cục trục thời gian (Timeline) hiện đại với điểm nhấn màu tím Indigo (#6366f1). Lý tưởng cho ngành Sáng tạo, Thiết kế và Product.",
                Badge = "Sáng tạo & Độc đáo",
                AccentColor = "#6366f1",
                Features = new[] { "Trục dọc Timeline kết nối các mốc công việc", "Thẻ kỹ năng nổi bật dạng pill", "Phong cách trẻ trung chuẩn Canva" },
                ThumbnailSvg = @"<svg xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 120 170"" width=""120"" height=""170"" style=""background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;""><rect x=""10"" y=""10"" width=""100"" height=""24"" rx=""3"" fill=""#f8fafc"" stroke=""#e2e8f0"" stroke-width=""0.8""/><rect x=""16"" y=""15"" width=""50"" height=""6"" rx=""1"" fill=""#0f172a""/><rect x=""16"" y=""23"" width=""35"" height=""3.5"" rx=""1"" fill=""#6366f1""/><rect x=""10"" y=""40"" width=""35"" height=""4"" rx=""1"" fill=""#6366f1""/><rect x=""10"" y=""47"" width=""98"" height=""2.5"" rx=""0.5"" fill=""#64748b""/><rect x=""10"" y=""52"" width=""85"" height=""2.5"" rx=""0.5"" fill=""#94a3b8""/><line x1=""18"" y1=""65"" x2=""18"" y2=""120"" stroke=""#c7d2fe"" stroke-width=""1.5""/><circle cx=""18"" cy=""68"" r=""3"" fill=""#6366f1""/><rect x=""25"" y=""65"" width=""40"" height=""3"" rx=""1"" fill=""#0f172a""/><rect x=""25"" y=""71"" width=""78"" height=""2"" rx=""0.5"" fill=""#94a3b8""/><rect x=""25"" y=""75"" width=""70"" height=""2"" rx=""0.5"" fill=""#94a3b8""/><circle cx=""18"" cy=""87"" r=""3"" fill=""#6366f1""/><rect x=""25"" y=""84"" width=""40"" height=""3"" rx=""1"" fill=""#0f172a""/><rect x=""25"" y=""90"" width=""78"" height=""2"" rx=""0.5"" fill=""#94a3b8""/><rect x=""25"" y=""94"" width=""65"" height=""2"" rx=""0.5"" fill=""#94a3b8""/><circle cx=""18"" cy=""106"" r=""3"" fill=""#6366f1""/><rect x=""25"" y=""103"" width=""40"" height=""3"" rx=""1"" fill=""#0f172a""/><rect x=""25"" y=""109"" width=""75"" height=""2"" rx=""0.5"" fill=""#94a3b8""/><rect x=""10"" y=""128"" width=""35"" height=""4"" rx=""1"" fill=""#6366f1""/><rect x=""10"" y=""136"" width=""22"" height=""6"" rx=""3"" fill=""#ede9fe"" stroke=""#c7d2fe"" stroke-width=""0.5""/><rect x=""35"" y=""136"" width=""26"" height=""6"" rx=""3"" fill=""#ede9fe"" stroke=""#c7d2fe"" stroke-width=""0.5""/><rect x=""64"" y=""136"" width=""20"" height=""6"" rx=""3"" fill=""#ede9fe"" stroke=""#c7d2fe"" stroke-width=""0.5""/></svg>"
            }
        };

        /// <summary>
        /// Xác thực templateKey có nằm trong Allowlist server hay không
        /// </summary>
        public static bool IsValidTemplateKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            return _catalog.ContainsKey(key.Trim());
        }

        /// <summary>
        /// Lấy toàn bộ danh sách 3 mẫu Canvas Beta được phép thử nghiệm
        /// </summary>
        public static IReadOnlyList<CanvasBetaTemplateMetadata> GetTemplates()
        {
            return _catalog.Values.ToList();
        }

        /// <summary>
        /// Lấy tên hiển thị của template
        /// </summary>
        public static string GetTemplateName(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "Mẫu Canvas Tiêu Chuẩn";
            return _catalog.TryGetValue(key.Trim(), out var meta) ? meta.Name : "Mẫu Canvas Tiêu Chuẩn";
        }

        /// <summary>
        /// Khởi tạo Envelope Stage 0 chuẩn cho CV Canvas mới
        /// Không điền PII mẫu hay dữ liệu demo giả; pageSize là object runtime chuẩn
        /// </summary>
        public static JObject CreateInitialEnvelope(string templateKey, string fullName, string email)
        {
            string sanitizedKey = IsValidTemplateKey(templateKey) ? templateKey.Trim().ToLowerInvariant() : KeyModernMinimalist;
            string safeName = string.IsNullOrWhiteSpace(fullName) ? "Họ và tên" : fullName.Trim();
            string safeEmail = email?.Trim() ?? string.Empty;

            var envelope = new JObject
            {
                ["schemaVersion"] = 1,
                ["editor"] = "canvas-beta",
                ["general"] = new JObject
                {
                    ["fullName"] = safeName,
                    ["jobTitle"] = "Chuyên viên",
                    ["email"] = safeEmail,
                    ["phone"] = string.Empty,
                    ["address"] = string.Empty,
                    ["summary"] = string.Empty
                },
                ["sections"] = new JObject
                {
                    ["experience"] = new JObject
                    {
                        ["title"] = "Kinh nghiệm làm việc",
                        ["isVisible"] = true,
                        ["items"] = new JArray()
                    },
                    ["education"] = new JObject
                    {
                        ["title"] = "Học vấn & Bằng cấp",
                        ["isVisible"] = true,
                        ["items"] = new JArray()
                    },
                    ["skills"] = new JObject
                    {
                        ["title"] = "Kỹ năng chuyên môn",
                        ["isVisible"] = true,
                        ["items"] = new JArray()
                    }
                },
                ["designDocument"] = new JObject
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
                },
                ["metadata"] = new JObject
                {
                    ["templateKey"] = sanitizedKey,
                    ["needsInitialLayout"] = true,
                    ["createdAt"] = DateTime.UtcNow.ToString("o"),
                    ["updatedAt"] = DateTime.UtcNow.ToString("o")
                }
            };

            return envelope;
        }
    }

    /// <summary>
    /// Metadata mô tả của mẫu Canvas Beta
    /// </summary>
    public class CanvasBetaTemplateMetadata
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Badge { get; set; } = string.Empty;
        public string AccentColor { get; set; } = "#0f172a";
        public string[] Features { get; set; } = Array.Empty<string>();
        public string ThumbnailSvg { get; set; } = string.Empty;
    }
}
