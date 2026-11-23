using System;
using System.Text.Json;

namespace DoAnCS.Services
{
    public enum CVEditorKind
    {
        Canvas,
        Vue,
        PdfImport,
        Unknown,
        Empty
    }

    /// <summary>
    /// Bộ nhận diện định dạng hồ sơ CV dựa trên discriminator JSON và tiêu đề dự phòng.
    /// Hỗ trợ chuẩn chính thức "canvas" và tương thích ngược với dữ liệu lịch sử "canvas-beta".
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
                        return CVEditorKind.Canvas;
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

                // 1. Kiểm tra discriminator chính thức "editor" (hỗ trợ cả "canvas" và "canvas-beta" lịch sử)
                if (root.TryGetProperty("editor", out var editorProp) && editorProp.ValueKind == JsonValueKind.String)
                {
                    string editorVal = editorProp.GetString()?.ToLowerInvariant() ?? "";
                    if (editorVal == "canvas" || editorVal == "canvas-beta") return CVEditorKind.Canvas;
                    if (editorVal == "vue") return CVEditorKind.Vue;
                }

                // 2. Kiểm tra cờ hồ sơ tải lên từ PDF
                if (root.TryGetProperty("is_pdf_upload", out var pdfProp) && pdfProp.ValueKind == JsonValueKind.True)
                {
                    return CVEditorKind.PdfImport;
                }

                // 3. Kiểm tra cấu trúc đặc thù của Vue Builder hoặc Canvas
                if (root.TryGetProperty("overrideTemplate", out _) ||
                    (root.TryGetProperty("sections", out var secProp) && secProp.ValueKind == JsonValueKind.Array && root.TryGetProperty("general", out _)))
                {
                    if (root.TryGetProperty("designDocument", out _))
                    {
                        return CVEditorKind.Canvas;
                    }
                    return CVEditorKind.Vue;
                }

                if (root.TryGetProperty("designDocument", out _))
                {
                    return CVEditorKind.Canvas;
                }

                // 4. Dự phòng qua tiền tố tiêu đề
                if (!string.IsNullOrEmpty(title))
                {
                    if (title.StartsWith("CV Canvas:", StringComparison.OrdinalIgnoreCase)) return CVEditorKind.Canvas;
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
