using System;
using System.Text.Json;

namespace DoAnCS.Services
{
    public enum CVEditorKind
    {
        CanvasBeta,
        Vue,
        PdfImport,
        Unknown,
        Empty
    }

    /// <summary>
    /// Bộ nhận diện định dạng hồ sơ CV dựa trên discriminator JSON và tiêu đề dự phòng
    /// Tuân thủ hợp đồng kỹ thuật Stage 0 (STAGE_0_INTEGRATION_CONTRACT.md)
    /// </summary>
    public static class CVEditorDiscriminator
    {
        public static CVEditorKind GetEditorKind(string? jsonContent, string? title = null)
        {
            if (string.IsNullOrWhiteSpace(jsonContent) || jsonContent.Trim() == "{}")
            {
                // Nếu rỗng nhưng tiêu đề có tiền tố rõ ràng
                if (!string.IsNullOrEmpty(title))
                {
                    if (title.StartsWith("CV Canvas:", StringComparison.OrdinalIgnoreCase))
                    {
                        return CVEditorKind.CanvasBeta;
                    }
                    if (title.StartsWith("CV Vue:", StringComparison.OrdinalIgnoreCase))
                    {
                        return CVEditorKind.Vue;
                    }
                }
                return CVEditorKind.Empty;
            }

            try
            {
                using var doc = JsonDocument.Parse(jsonContent);
                var root = doc.RootElement;

                if (root.ValueKind != JsonValueKind.Object)
                {
                    return CVEditorKind.Unknown;
                }

                // 1. Kiểm tra discriminator chính thức "editor"
                if (root.TryGetProperty("editor", out var editorProp) && editorProp.ValueKind == JsonValueKind.String)
                {
                    string editorVal = editorProp.GetString()?.ToLowerInvariant() ?? "";
                    if (editorVal == "canvas-beta") return CVEditorKind.CanvasBeta;
                    if (editorVal == "vue") return CVEditorKind.Vue;
                }

                // 2. Kiểm tra cờ hồ sơ tải lên từ PDF
                if (root.TryGetProperty("is_pdf_upload", out var pdfProp) && pdfProp.ValueKind == JsonValueKind.True)
                {
                    return CVEditorKind.PdfImport;
                }

                // 3. Kiểm tra cấu trúc đặc thù của Vue Builder (dữ liệu lịch sử)
                if (root.TryGetProperty("overrideTemplate", out _) ||
                    (root.TryGetProperty("sections", out var secProp) && secProp.ValueKind == JsonValueKind.Array && root.TryGetProperty("general", out _)))
                {
                    // Nếu có designDocument thì là CanvasBeta
                    if (root.TryGetProperty("designDocument", out _))
                    {
                        return CVEditorKind.CanvasBeta;
                    }
                    return CVEditorKind.Vue;
                }

                // 4. Dự phòng qua tiền tố tiêu đề
                if (!string.IsNullOrEmpty(title))
                {
                    if (title.StartsWith("CV Canvas:", StringComparison.OrdinalIgnoreCase)) return CVEditorKind.CanvasBeta;
                    if (title.StartsWith("CV Vue:", StringComparison.OrdinalIgnoreCase)) return CVEditorKind.Vue;
                }

                return CVEditorKind.Unknown;
            }
            catch (JsonException)
            {
                return CVEditorKind.Unknown;
            }
        }
    }
}
