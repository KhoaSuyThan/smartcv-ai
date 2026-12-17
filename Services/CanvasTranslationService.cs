using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Dịch vụ dịch thuật chuyên biệt cho Canvas Studio:
    /// Chỉ gửi Text-only DTO sang LLM, bảo toàn PII và 100% cấu trúc hình học designDocument.
    /// </summary>
    public class CanvasTranslationService
    {
        public static readonly Dictionary<string, string> StaticViToEnHeaders = new(StringComparer.OrdinalIgnoreCase)
        {
            { "TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP", "CAREER OBJECTIVE" },
            { "MỤC TIÊU NGHỀ NGHIỆP", "CAREER OBJECTIVE" },
            { "TÓM TẮT BẢN THÂN", "PROFESSIONAL SUMMARY" },
            { "HỒ SƠ CÁ NHÂN", "PERSONAL PROFILE" },
            { "KINH NGHIỆM LÀM VIỆC", "WORK EXPERIENCE" },
            { "KINH NGHIỆM", "WORK EXPERIENCE" },
            { "QUÁ TRÌNH HỌC VẤN", "EDUCATION" },
            { "HỌC VẤN & BẰNG CẤP", "EDUCATION" },
            { "HỌC VẤN", "EDUCATION" },
            { "KỸ NĂNG CHUYÊN MÔN", "PROFESSIONAL SKILLS" },
            { "KỸ NĂNG", "SKILLS" },
            { "DỰ ÁN TIÊU BIỂU", "KEY PROJECTS" },
            { "DỰ ÁN", "PROJECTS" },
            { "CHỨNG CHỈ & GIẢI THƯỞNG", "CERTIFICATIONS & AWARDS" },
            { "CHỨNG CHỈ", "CERTIFICATES" },
            { "NGÔN NGỮ", "LANGUAGES" },
            { "SỞ THÍCH", "HOBBIES" },
            { "NGƯỜI THAM CHIẾU", "REFERENCES" },
            { "THÔNG TIN LIÊN HỆ", "CONTACT INFORMATION" }
        };

        public static readonly Dictionary<string, string> StaticEnToViHeaders = new(StringComparer.OrdinalIgnoreCase)
        {
            { "CAREER OBJECTIVE", "MỤC TIÊU NGHỀ NGHIỆP" },
            { "PROFESSIONAL SUMMARY", "TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP" },
            { "PERSONAL PROFILE", "HỒ SƠ CÁ NHÂN" },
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
            { "REFERENCES", "NGƯỜI THAM CHIẾU" },
            { "CONTACT INFORMATION", "THÔNG TIN LIÊN HỆ" }
        };

        /// <summary>
        /// Bóc tách Text-only DTO: chỉ lấy các trường văn bản thuần túy được phép dịch, bỏ qua section ẩn và PII
        /// </summary>
        public static Dictionary<string, string> ExtractTranslatableFields(JObject envelope)
        {
            var textMap = new Dictionary<string, string>();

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

            void ExtractFromSection(string secKey, JObject secObj)
            {
                bool isVis = secObj["isVisible"] == null || (bool?)secObj["isVisible"] != false;
                if (!isVis) return;

                if (secObj["items"] is JArray items)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (items[i] is not JObject item) continue;

                        var roleVal = item["role"] ?? item["position"];
                        if (roleVal != null && !string.IsNullOrWhiteSpace(roleVal.ToString()))
                        {
                            textMap[$"sections.{secKey}.items.{i}.role"] = roleVal.ToString();
                        }

                        var majorVal = item["major"] ?? item["degree"];
                        if (majorVal != null && !string.IsNullOrWhiteSpace(majorVal.ToString()))
                        {
                            textMap[$"sections.{secKey}.items.{i}.major"] = majorVal.ToString();
                        }

                        if (item["name"] != null && !string.IsNullOrWhiteSpace(item["name"]!.ToString()))
                        {
                            textMap[$"sections.{secKey}.items.{i}.name"] = item["name"]!.ToString();
                        }

                        var descVal = item["description"] ?? item["desc"];
                        if (descVal != null && !string.IsNullOrWhiteSpace(descVal.ToString()))
                        {
                            textMap[$"sections.{secKey}.items.{i}.description"] = descVal.ToString();
                        }
                    }
                }
            }

            if (envelope["sections"] is JObject sectionsDict)
            {
                foreach (var prop in sectionsDict.Properties())
                {
                    if (prop.Value is JObject secObj)
                    {
                        ExtractFromSection(prop.Name, secObj);
                    }
                }
            }
            else if (envelope["sections"] is JArray sectionsArr)
            {
                foreach (var token in sectionsArr)
                {
                    if (token is JObject secObj)
                    {
                        string secKey = secObj["id"]?.ToString() ?? secObj["type"]?.ToString() ?? "";
                        if (!string.IsNullOrWhiteSpace(secKey))
                        {
                            ExtractFromSection(secKey, secObj);
                        }
                    }
                }
            }

            return textMap;
        }

        /// <summary>
        /// Áp dụng bản dịch vào envelope: cập nhật general, sections và canvas elements, bảo toàn 100% tọa độ hình học
        /// </summary>
        public static void ApplyTranslations(JObject envelope, Dictionary<string, string> translatedMap, string targetLanguage)
        {
            bool isTargetEn = targetLanguage.Equals("en", StringComparison.OrdinalIgnoreCase);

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

            void ApplyToSection(string secKey, JObject secObj)
            {
                string currentTitle = secObj["title"]?.ToString() ?? "";
                if (!string.IsNullOrWhiteSpace(currentTitle))
                {
                    var dict = isTargetEn ? StaticViToEnHeaders : StaticEnToViHeaders;
                    if (dict.TryGetValue(currentTitle.Trim(), out var staticTrans))
                    {
                        secObj["title"] = staticTrans;
                    }
                }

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

            if (envelope["sections"] is JObject sectionsDict)
            {
                foreach (var prop in sectionsDict.Properties())
                {
                    if (prop.Value is JObject secObj)
                    {
                        ApplyToSection(prop.Name, secObj);
                    }
                }
            }
            else if (envelope["sections"] is JArray sectionsArr)
            {
                foreach (var token in sectionsArr)
                {
                    if (token is JObject secObj)
                    {
                        string secKey = secObj["id"]?.ToString() ?? secObj["type"]?.ToString() ?? "";
                        if (!string.IsNullOrWhiteSpace(secKey))
                        {
                            ApplyToSection(secKey, secObj);
                        }
                    }
                }
            }

            if (envelope["designDocument"]?["pages"] is JArray pages)
            {
                foreach (var page in pages)
                {
                    if (page["elements"] is not JArray elements) continue;

                    foreach (var el in elements)
                    {
                        if (el is not JObject elObj) continue;

                        string? bindingTarget = elObj["binding"]?["target"]?.ToString();
                        if (!string.IsNullOrEmpty(bindingTarget))
                        {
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

        public static string BuildTranslationPrompt(Dictionary<string, string> textMap, string targetLanguage)
        {
            string langCode = (targetLanguage ?? "en").Trim().ToLowerInvariant();
            string langName = langCode switch
            {
                "vi" => "Tiếng Việt chuẩn mực, chuyên ngành CNTT tự nhiên, súc tích",
                "ja" => "Tiếng Nhật (日本語) chuẩn văn phong CV/Rirekisho chuyên ngành CNTT, lịch sự và súc tích",
                "ko" => "Tiếng Hàn (한국어) chuẩn văn phong hồ sơ xin việc (이력서) chuyên ngành CNTT, lịch sự và chuyên nghiệp",
                "zh" => "Tiếng Trung giản thể (简体中文) chuẩn văn phong CV chuyên ngành CNTT, súc tích và tự nhiên",
                _ => "Tiếng Anh chuyên nghiệp chuyên ngành CNTT (Professional English)"
            };

            var payload = new JObject();
            foreach (var kvp in textMap)
            {
                payload[kvp.Key] = kvp.Value;
            }

            return $@"Bạn là chuyên gia dịch thuật CV và nhân sự quốc tế. Hãy dịch các đoạn văn bản trong JSON dưới đây sang {langName}.
YÊU CẦU BẮT BUỘC:
1. Giữ nguyên 100% cấu trúc khóa (keys), giữ nguyên tên riêng, email, số điện thoại, link URL, tên công nghệ/ngôn ngữ lập trình (C#, .NET, React, SQL, Docker, Git...).
2. Dịch các giá trị chuỗi (values) một cách tự nhiên, súc tích, chuẩn văn phong CV quốc tế.
3. Chỉ trả về chuỗi JSON thô hợp lệ, KHÔNG bọc trong markdown ```json ... ```, KHÔNG kèm lời dẫn.
4. Xuất các ký tự UTF-8 trực tiếp, tuyệt đối không dùng escape Unicode sequence dạng '\uXXXX'.

Dữ liệu cần dịch:
{payload.ToString(Newtonsoft.Json.Formatting.None)}";
        }
    }
}
