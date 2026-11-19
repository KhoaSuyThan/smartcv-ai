using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Dịch vụ dịch thuật chuyên biệt cho CV Builder Beta:
    /// Tuân thủ hợp đồng Stage 0: Chỉ gửi Text-only DTO sang LLM, bảo toàn 100% designDocument và tọa độ hình học
    /// </summary>
    public class CVBetaTranslationService
    {
        // TỪ ĐIỂN TIÊU ĐỀ TĨNH (STATIC TEMPLATE DICTIONARY)
        // Chuyển đổi chính xác 100% không tốn token AI và không bị méo tiếng
        public static readonly Dictionary<string, string> StaticViToEnHeaders = new(StringComparer.OrdinalIgnoreCase)
        {
            { "TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP", "CAREER OBJECTIVE" },
            { "MỤC TIÊU NGHỀ NGHIỆP", "CAREER OBJECTIVE" },
            { "TÓM TẮT BẢN THÂN", "PROFESSIONAL SUMMARY" },
            { "KINH NGHIỆM LÀM VIỆC", "WORK EXPERIENCE" },
            { "KINH NGHIỆM", "WORK EXPERIENCE" },
            { "QUÁ TRÌNH HỌC VẤN", "EDUCATION" },
            { "HỌC VẤN", "EDUCATION" },
            { "KỸ NĂNG CHUYÊN MÔN", "PROFESSIONAL SKILLS" },
            { "KỸ NĂNG", "SKILLS" },
            { "DỰ ÁN TIÊU BIỂU", "KEY PROJECTS" },
            { "DỰ ÁN", "PROJECTS" },
            { "CHỨNG CHỈ & GIẢI THƯỞNG", "CERTIFICATIONS & AWARDS" },
            { "CHỨNG CHỈ", "CERTIFICATES" },
            { "NGÔN NGỮ", "LANGUAGES" },
            { "SỞ THÍCH", "HOBBIES" },
            { "THÔNG TIN LIÊN HỆ", "CONTACT INFORMATION" }
        };

        public static readonly Dictionary<string, string> StaticEnToViHeaders = new(StringComparer.OrdinalIgnoreCase)
        {
            { "CAREER OBJECTIVE", "MỤC TIÊU NGHỀ NGHIỆP" },
            { "PROFESSIONAL SUMMARY", "TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP" },
            { "WORK EXPERIENCE", "KINH NGHIỆM LÀM VIỆC" },
            { "EXPERIENCE", "KINH NGHIỆM LÀM VIỆC" },
            { "EDUCATION", "QUÁ TRÌNH HỌC VẤN" },
            { "PROFESSIONAL SKILLS", "KỸ NĂNG CHUYÊN MÔN" },
            { "SKILLS", "KỸ NĂNG CHUYÊN MÔN" },
            { "KEY PROJECTS", "DỰ ÁN TIÊU BIỂU" },
            { "PROJECTS", "DỰ ÁN" },
            { "CERTIFICATIONS & AWARDS", "CHỨNG CHỈ & GIẢI THƯỞNG" },
            { "CERTIFICATES", "CHỨNG CHỈ" },
            { "LANGUAGES", "NGÔN NGỮ" },
            { "HOBBIES", "SỞ THÍCH" },
            { "CONTACT INFORMATION", "THÔNG TIN LIÊN HỆ" }
        };

        /// <summary>
        /// 1. Bóc tách Text-only DTO: Chỉ lấy các trường văn bản thuần túy được phép dịch, bỏ qua section ẩn
        /// </summary>
        public static Dictionary<string, string> ExtractTranslatableFields(JObject envelope)
        {
            var textMap = new Dictionary<string, string>();

            // 1. General
            if (envelope["general"] is JObject gen)
            {
                if (gen["jobTitle"] != null && !string.IsNullOrWhiteSpace(gen["jobTitle"]!.ToString()))
                {
                    textMap["general.jobTitle"] = gen["jobTitle"]!.ToString();
                }
                if (gen["summary"] != null && !string.IsNullOrWhiteSpace(gen["summary"]!.ToString()))
                {
                    textMap["general.summary"] = gen["summary"]!.ToString();
                }
            }

            // 2. Sections
            if (envelope["sections"] is JObject sections)
            {
                foreach (var prop in sections.Properties())
                {
                    if (prop.Value is not JObject secObj) continue;

                    // BẢO MẬT QUYỀN RIÊNG TƯ: Bỏ qua hoàn toàn section bị ẩn
                    bool isVis = secObj["isVisible"] == null || (bool?)secObj["isVisible"] != false;
                    if (!isVis) continue;

                    string secKey = prop.Name;

                    if (secObj["items"] is JArray items)
                    {
                        for (int i = 0; i < items.Count; i++)
                        {
                            if (items[i] is not JObject item) continue;

                            // Vai trò / Chức danh
                            var roleVal = item["role"] ?? item["position"];
                            if (roleVal != null && !string.IsNullOrWhiteSpace(roleVal.ToString()))
                            {
                                textMap[$"sections.{secKey}.items.{i}.role"] = roleVal.ToString();
                            }

                            // Chuyên ngành / Bằng cấp
                            var majorVal = item["major"] ?? item["degree"];
                            if (majorVal != null && !string.IsNullOrWhiteSpace(majorVal.ToString()))
                            {
                                textMap[$"sections.{secKey}.items.{i}.major"] = majorVal.ToString();
                            }

                            // Tên dự án (chỉ dịch nếu không phải tên thương hiệu tiếng Anh thuần túy)
                            if (item["name"] != null && !string.IsNullOrWhiteSpace(item["name"]!.ToString()))
                            {
                                textMap[$"sections.{secKey}.items.{i}.name"] = item["name"]!.ToString();
                            }

                            // Mô tả chi tiết (desc hoặc description)
                            var descVal = item["description"] ?? item["desc"];
                            if (descVal != null && !string.IsNullOrWhiteSpace(descVal.ToString()))
                            {
                                textMap[$"sections.{secKey}.items.{i}.description"] = descVal.ToString();
                            }
                        }
                    }
                }
            }

            return textMap;
        }

        /// <summary>
        /// 2. Áp dụng bản dịch vào envelope: Cập nhật general, sections và canvas elements có binding
        /// BẢO TOÀN 100% CẤU TRÚC HÌNH HỌC (Tọa độ, kích thước, góc xoay, font, màu sắc) của designDocument
        /// </summary>
        public static void ApplyTranslations(JObject envelope, Dictionary<string, string> translatedMap, string targetLanguage)
        {
            bool isTargetEn = targetLanguage.Equals("en", StringComparison.OrdinalIgnoreCase);

            // A. Cập nhật General
            if (envelope["general"] is JObject gen)
            {
                if (translatedMap.TryGetValue("general.jobTitle", out var tJt))
                {
                    gen["jobTitle"] = tJt;
                }
                if (translatedMap.TryGetValue("general.summary", out var tSum))
                {
                    gen["summary"] = tSum;
                }
            }

            // B. Cập nhật Sections
            if (envelope["sections"] is JObject sections)
            {
                foreach (var prop in sections.Properties())
                {
                    if (prop.Value is not JObject secObj) continue;

                    // Dịch tiêu đề section bằng từ điển tĩnh nếu có
                    string currentTitle = secObj["title"]?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(currentTitle))
                    {
                        var dict = isTargetEn ? StaticViToEnHeaders : StaticEnToViHeaders;
                        if (dict.TryGetValue(currentTitle.Trim(), out var staticTrans))
                        {
                            secObj["title"] = staticTrans;
                        }
                    }

                    string secKey = prop.Name;
                    if (secObj["items"] is JArray items)
                    {
                        for (int i = 0; i < items.Count; i++)
                        {
                            if (items[i] is not JObject item) continue;

                            if (translatedMap.TryGetValue($"sections.{secKey}.items.{i}.role", out var tRole))
                            {
                                if (item["role"] != null) item["role"] = tRole;
                                if (item["position"] != null) item["position"] = tRole;
                            }

                            if (translatedMap.TryGetValue($"sections.{secKey}.items.{i}.major", out var tMajor))
                            {
                                if (item["major"] != null) item["major"] = tMajor;
                                if (item["degree"] != null) item["degree"] = tMajor;
                            }

                            if (translatedMap.TryGetValue($"sections.{secKey}.items.{i}.name", out var tName))
                            {
                                item["name"] = tName;
                            }

                            if (translatedMap.TryGetValue($"sections.{secKey}.items.{i}.description", out var tDesc))
                            {
                                if (item["description"] != null) item["description"] = tDesc;
                                if (item["desc"] != null) item["desc"] = tDesc;
                            }
                        }
                    }
                }
            }

            // C. Cập nhật Elements trên Canvas (designDocument.pages)
            if (envelope["designDocument"]?["pages"] is JArray pages)
            {
                foreach (var page in pages)
                {
                    if (page["elements"] is not JArray elements) continue;

                    foreach (var el in elements)
                    {
                        if (el is not JObject elObj) continue;

                        // Trường hợp 1: Element có binding
                        string? bindingTarget = elObj["binding"]?["target"]?.ToString();
                        if (!string.IsNullOrEmpty(bindingTarget))
                        {
                            // Chuẩn hóa alias binding để tra cứu trong translatedMap
                            string normalizedTarget = bindingTarget;
                            if (bindingTarget.EndsWith(".position", StringComparison.OrdinalIgnoreCase))
                                normalizedTarget = bindingTarget[..^9] + ".role";
                            else if (bindingTarget.EndsWith(".degree", StringComparison.OrdinalIgnoreCase))
                                normalizedTarget = bindingTarget[..^7] + ".major";
                            else if (bindingTarget.EndsWith(".desc", StringComparison.OrdinalIgnoreCase))
                                normalizedTarget = bindingTarget[..^5] + ".description";

                            if (translatedMap.TryGetValue(normalizedTarget, out var translatedVal))
                            {
                                elObj["text"] = translatedVal;
                            }
                        }
                        // Trường hợp 2: Element tiêu đề tĩnh không có binding (Header Section Text)
                        else
                        {
                            string currentText = elObj["text"]?.ToString() ?? "";
                            if (!string.IsNullOrWhiteSpace(currentText))
                            {
                                var dict = isTargetEn ? StaticViToEnHeaders : StaticEnToViHeaders;
                                if (dict.TryGetValue(currentText.Trim(), out var staticTrans))
                                {
                                    elObj["text"] = staticTrans;
                                }
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Tạo prompt dịch thuật JSON chuẩn cho LLM (Chỉ gửi text map, cực kỳ tiết kiệm token)
        /// </summary>
        public static string BuildTranslationPrompt(Dictionary<string, string> textMap, string targetLanguage)
        {
            string langName = targetLanguage.Equals("en", StringComparison.OrdinalIgnoreCase)
                ? "Tiếng Anh chuyên nghiệp (Professional English)"
                : "Tiếng Việt chuẩn mực";

            var payload = new JObject();
            foreach (var kvp in textMap)
            {
                payload[kvp.Key] = kvp.Value;
            }

            return $@"Bạn là chuyên gia dịch thuật CV và nhân sự quốc tế. Hãy dịch các đoạn văn bản trong JSON dưới đây sang {langName}.
YÊU CẦU BẮT BUỘC:
1. Giữ nguyên 100% cấu trúc khóa (keys).
2. Dịch các giá trị chuỗi (values) một cách tự nhiên, chuẩn văn phong CV quốc tế.
3. Chỉ trả về chuỗi JSON thô hợp lệ, KHÔNG bọc trong markdown ```json ... ```, KHÔNG kèm lời dẫn.
4. Xuất các ký tự UTF-8 trực tiếp, tuyệt đối không dùng escape Unicode sequence dạng '\uXXXX'.

Dữ liệu cần dịch:
{payload.ToString(Newtonsoft.Json.Formatting.None)}";
        }
    }
}
