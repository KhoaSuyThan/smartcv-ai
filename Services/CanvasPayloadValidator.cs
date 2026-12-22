using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Ganss.Xss;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    public class CanvasValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public JObject? Root { get; set; }
    }

    /// <summary>
    /// Kiểm định Schema, giới hạn kích thước, tọa độ hữu hạn và làm sạch XSS cho Canvas Studio.
    /// Chấp nhận chuẩn "canvas" và tương thích ngược với dữ liệu "canvas-beta" cũ.
    /// </summary>
    public static class CanvasPayloadValidator
    {
        private const int MaxPayloadSizeBytes = 2 * 1024 * 1024; // 2MB
        private const int MaxJsonDepth = 10;
        private const int MaxPages = 15;
        private const int MaxElementsPerPage = 300;

        private static readonly HashSet<string> AllowedElementTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "text", "shape", "icon", "image"
        };

        private static readonly HashSet<string> AllowedShapeTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            // Cơ bản & đường kẻ
            "rectangle", "rounded-rect", "pill", "line", "circle", "oval",
            "triangle", "triangle-down", "triangle-right", "diamond",
            "parallelogram", "parallelogram-l", "trapezoid", "trapezoid-down", "arch",
            // Đa giác & khung thẻ
            "pentagon", "hexagon", "hexagon-v", "heptagon", "octagon", "decagon", "bevel-box", "leaf-box",
            // Mũi tên & tiến độ
            "arrow-right", "arrow-left", "arrow-up", "arrow-down", "arrow-both", "chevron", "tag-arrow", "ribbon-arrow",
            // Ngôi sao & huy hiệu
            "star", "star-4", "star-6", "star-8", "star-12", "burst", "shield", "plus-shape",
            // Ghi chú & bong bóng
            "callout", "speech-round", "thought-bubble", "ribbon", "ribbon-slant",
            // Trang trí tinh tế
            "semicircle", "quarter-circle", "cloud", "heart", "droplet"
        };

        private static readonly HashSet<string> AllowedStyleKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "fontFamily", "fontSize", "fontWeight", "fontStyle", "color", "backgroundColor",
            "fill", "stroke", "strokeWidth", "strokeStyle", "borderRadius", "opacity",
            "textAlign", "lineHeight", "letterSpacing", "textDecoration", "objectFit"
        };

        private static readonly Regex IconClassRegex = new(
            @"^fa-(solid|regular|brands)\s+fa-[a-z0-9-]+$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static CanvasValidationResult ValidateAndSanitize(string rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = "Payload JSON rỗng." };
            }

            if (System.Text.Encoding.UTF8.GetByteCount(rawJson) > MaxPayloadSizeBytes)
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = "Payload vượt quá giới hạn 2MB cho phép." };
            }

            JObject root;
            try
            {
                root = JObject.Parse(rawJson);
            }
            catch (Exception ex)
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = $"Cú pháp JSON không hợp lệ: {ex.Message}" };
            }

            // 1. Kiểm tra độ sâu JSON
            if (ComputeMaxDepth(root) > MaxJsonDepth)
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = "Độ sâu cấu trúc JSON vượt quá giới hạn an toàn (tối đa 10 tầng)." };
            }

            // 2. Kiểm tra Discriminator & Version (chấp nhận cả "canvas" chuẩn mới và "canvas-beta" lịch sử)
            string? editor = root["editor"]?.ToString();
            if (editor != "canvas" && editor != "canvas-beta")
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = "Trường 'editor' bắt buộc phải là 'canvas'." };
            }

            int schemaVersion = root["schemaVersion"]?.Value<int>() ?? 0;
            if (schemaVersion != 1 && schemaVersion != 2)
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = "Phiên bản schemaVersion không được hỗ trợ (chỉ hỗ trợ phiên bản 1 hoặc 2)." };
            }

            // 3. Kiểm tra cấu trúc designDocument
            if (root["designDocument"] is not JObject designDoc)
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = "Thiếu cấu trúc 'designDocument'." };
            }

            if (designDoc["pages"] is not JArray pages || pages.Count == 0)
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = "Tài liệu phải chứa ít nhất 1 trang trong 'designDocument.pages'." };
            }

            if (pages.Count > MaxPages)
            {
                return new CanvasValidationResult { IsValid = false, ErrorMessage = $"Số trang vượt quá giới hạn cho phép (tối đa {MaxPages} trang)." };
            }

            // 4. Kiểm tra từng trang và các phần tử con
            foreach (var pageToken in pages)
            {
                if (pageToken is not JObject page)
                {
                    return new CanvasValidationResult { IsValid = false, ErrorMessage = "Mỗi phần tử trong 'pages' phải là một object." };
                }

                if (page["elements"] is not JArray elements) continue;

                if (elements.Count > MaxElementsPerPage)
                {
                    return new CanvasValidationResult { IsValid = false, ErrorMessage = $"Số lượng phần tử trên trang vượt quá giới hạn ({MaxElementsPerPage})." };
                }

                foreach (var elToken in elements)
                {
                    if (elToken is not JObject el)
                    {
                        return new CanvasValidationResult { IsValid = false, ErrorMessage = "Phần tử trang phải là một object." };
                    }

                    string type = el["type"]?.ToString() ?? "";
                    if (!AllowedElementTypes.Contains(type))
                    {
                        return new CanvasValidationResult { IsValid = false, ErrorMessage = $"Loại phần tử không hợp lệ: '{type}'." };
                    }

                    if (!ValidateFiniteNumber(el["x"], out _) ||
                        !ValidateFiniteNumber(el["y"], out _) ||
                        !ValidateFiniteNumber(el["width"], out double w) ||
                        !ValidateFiniteNumber(el["height"], out double h))
                    {
                        return new CanvasValidationResult { IsValid = false, ErrorMessage = $"Tọa độ hoặc kích thước của phần tử #{el["id"]} không phải số thực hữu hạn." };
                    }

                    if (w <= 0 || h <= 0)
                    {
                        return new CanvasValidationResult { IsValid = false, ErrorMessage = $"Kích thước phần tử #{el["id"]} phải lớn hơn 0 (width: {w}, height: {h})." };
                    }

                    if (el["rotation"] != null && !ValidateFiniteNumber(el["rotation"], out _))
                    {
                        return new CanvasValidationResult { IsValid = false, ErrorMessage = $"Góc xoay của phần tử #{el["id"]} không hợp lệ." };
                    }

                    if (type.Equals("shape", StringComparison.OrdinalIgnoreCase))
                    {
                        string shapeType = el["shapeType"]?.ToString() ?? "rectangle";
                        if (!AllowedShapeTypes.Contains(shapeType))
                        {
                            return new CanvasValidationResult { IsValid = false, ErrorMessage = $"shapeType không hợp lệ: '{shapeType}'." };
                        }
                    }
                    else if (type.Equals("icon", StringComparison.OrdinalIgnoreCase))
                    {
                        string iconClass = el["iconClass"]?.ToString() ?? "";
                        if (!IconClassRegex.IsMatch(iconClass))
                        {
                            return new CanvasValidationResult { IsValid = false, ErrorMessage = $"iconClass '{iconClass}' không khớp định dạng FontAwesome an toàn." };
                        }
                    }
                    else if (type.Equals("image", StringComparison.OrdinalIgnoreCase))
                    {
                        string src = el["src"]?.ToString() ?? "";
                        if (!IsSafeImageUrl(src))
                        {
                            return new CanvasValidationResult { IsValid = false, ErrorMessage = $"URL ảnh '{src}' không an toàn hoặc không được phép." };
                        }
                    }

                    if (el["style"] is JObject styleObj)
                    {
                        foreach (var prop in styleObj.Properties())
                        {
                            if (!AllowedStyleKeys.Contains(prop.Name))
                            {
                                return new CanvasValidationResult { IsValid = false, ErrorMessage = $"Thuộc tính style không được phép: '{prop.Name}'." };
                            }
                        }
                    }
                }
            }

            // 5. Làm sạch XSS đệ quy qua HtmlSanitizer
            var sanitizer = new HtmlSanitizer();
            SanitizeJToken(root, sanitizer);

            return new CanvasValidationResult
            {
                IsValid = true,
                Root = root
            };
        }

        private static bool ValidateFiniteNumber(JToken? token, out double val)
        {
            val = 0;
            if (token == null) return false;
            try
            {
                val = token.Value<double>();
                return !double.IsNaN(val) && !double.IsInfinity(val);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsSafeImageUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;

            string trimmed = url.Trim();

            if (trimmed.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("vbscript:", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Chấp nhận cả route mới (/api/canvas-studio/asset/), route avatar Kho cá nhân (/api/profile-blocks/avatar/) và route lịch sử (/api/cvbuilder-beta/asset/)
            if (trimmed.StartsWith("/api/canvas-studio/asset/", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("/api/cvbuilder-beta/asset/", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("/api/profile-blocks/avatar/", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("/uploads/canvas_assets/", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("/images/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static int ComputeMaxDepth(JToken token)
        {
            if (token is JObject obj)
            {
                int max = 0;
                foreach (var prop in obj.Properties())
                {
                    max = Math.Max(max, ComputeMaxDepth(prop.Value));
                }
                return 1 + max;
            }
            if (token is JArray arr)
            {
                int max = 0;
                foreach (var item in arr)
                {
                    max = Math.Max(max, ComputeMaxDepth(item));
                }
                return 1 + max;
            }
            return 1;
        }

        private static void SanitizeJToken(JToken token, HtmlSanitizer sanitizer)
        {
            if (token is JObject obj)
            {
                foreach (var property in obj.Properties())
                {
                    if (property.Value.Type == JTokenType.String)
                    {
                        var val = property.Value.ToString();
                        property.Value = sanitizer.Sanitize(val);
                    }
                    else
                    {
                        SanitizeJToken(property.Value, sanitizer);
                    }
                }
            }
            else if (token is JArray arr)
            {
                for (int i = 0; i < arr.Count; i++)
                {
                    if (arr[i].Type == JTokenType.String)
                    {
                        var val = arr[i].ToString();
                        arr[i] = sanitizer.Sanitize(val);
                    }
                    else
                    {
                        SanitizeJToken(arr[i], sanitizer);
                    }
                }
            }
        }
    }
}
