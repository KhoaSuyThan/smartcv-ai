using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Bộ tiện ích phân tích và tự động khôi phục JSON bị cắt cụt đuôi (Truncated JSON Auto-Repair)
    /// khi các mô hình ngôn ngữ cục bộ (như smartcv-ats-3b / qwen2.5:3b) chạm trần num_predict ở cuối phản hồi tiếng Việt dài.
    /// </summary>
    public static class LlmJsonRepairHelper
    {
        private static readonly Regex MarkdownFenceRegex = new(
            @"^```(?:json)?\s*|\s*```$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static string StripJsonFence(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim();
            s = MarkdownFenceRegex.Replace(s, string.Empty).Trim();
            return s;
        }

        /// <summary>
        /// Phân tích chuỗi đầu ra LLM sang <see cref="JObject"/>.
        /// Nếu chuỗi JSON bị thừa ký tự bao ngoài hoặc bị cụt ở cuối (chưa khép dấu nháy kép, thừa dấu phẩy/hai chấm,
        /// chưa đóng ngoặc vuông/ngoặc nhọn), hàm sẽ tự động khép cấu trúc hợp lệ theo đúng thứ tự ngăn xếp.
        /// </summary>
        public static JObject ParseOrRepairJsonObject(string? rawContent)
        {
            if (TryParseOrRepairJsonObject(rawContent, out var parsed, out _) && parsed != null)
            {
                return parsed;
            }

            throw new FormatException("Không thể phân tích hoặc khôi phục đối tượng JSON từ phản hồi của mô hình AI.");
        }

        public static bool TryParseOrRepairJsonObject(string? rawContent, out JObject? parsed, out bool wasRepaired)
        {
            parsed = null;
            wasRepaired = false;

            if (string.IsNullOrWhiteSpace(rawContent))
                return false;

            string trimmed = rawContent.Trim();
            try
            {
                parsed = JObject.Parse(trimmed);
                return true;
            }
            catch
            {
                // Tiếp tục gỡ fence / cắt biên / khôi phục JSON cụt đuôi
            }

            string cleaned = StripJsonFence(trimmed);
            int firstBrace = cleaned.IndexOf('{');
            if (firstBrace < 0)
                return false;
            if (firstBrace > 0)
                cleaned = cleaned[firstBrace..];

            try
            {
                parsed = JObject.Parse(cleaned);
                wasRepaired = true;
                return true;
            }
            catch
            {
                // Nếu có văn bản giải thích thừa sau dấu `}` cuối cùng thì thử cắt về `}` cuối
                int lastBrace = cleaned.LastIndexOf('}');
                if (lastBrace > 0 && lastBrace < cleaned.Length - 1)
                {
                    try
                    {
                        parsed = JObject.Parse(cleaned[..(lastBrace + 1)]);
                        wasRepaired = true;
                        return true;
                    }
                    catch
                    {
                        // Vẫn lỗi -> chuyển sang bộ khép ngăn xếp bên dưới
                    }
                }
            }

            try
            {
                string repaired = RepairTruncatedJsonCore(cleaned);
                parsed = JObject.Parse(repaired);
                wasRepaired = true;
                return true;
            }
            catch
            {
                parsed = null;
                wasRepaired = false;
                return false;
            }
        }

        private static string RepairTruncatedJsonCore(string cleaned)
        {
            var stack = new Stack<char>();
            bool inStr = false;
            bool esc = false;
            var sb = new StringBuilder(cleaned.Length + 24);

            foreach (char c in cleaned)
            {
                // Thay ký tự xuống dòng thô bên trong chuỗi JSON thành khoảng trắng để tránh JsonReaderException
                if (inStr && (c == '\r' || c == '\n'))
                {
                    sb.Append(' ');
                    esc = false;
                    continue;
                }

                sb.Append(c);
                if (inStr)
                {
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') inStr = false;
                }
                else
                {
                    if (c == '"') inStr = true;
                    else if (c == '{') stack.Push('}');
                    else if (c == '[') stack.Push(']');
                    else if ((c == '}' || c == ']') && stack.Count > 0 && stack.Peek() == c) stack.Pop();
                }
            }

            if (inStr)
            {
                // Nếu kết thúc đúng vào dấu backslash lẻ ở cuối chuỗi thì bỏ dấu backslash treo trước khi đóng nháy
                if (esc && sb.Length > 0 && sb[^1] == '\\')
                    sb.Length -= 1;
                sb.Append('"');
            }

            string repaired = sb.ToString().TrimEnd();

            // Dọn các token bị cắt nửa chừng ở cuối (dấu phẩy, dấu hai chấm, hoặc khóa object chưa kịp có dấu `:`)
            for (int guard = 0; guard < 6 && repaired.Length > 1; guard++)
            {
                char tail = repaired[^1];
                if (tail == ',')
                {
                    repaired = repaired[..^1].TrimEnd();
                    continue;
                }
                if (tail == ':')
                {
                    repaired += " null";
                    break;
                }

                // Trường hợp đang trong Object `{ ... , "key_dang_mo"` mà chưa có dấu `:` -> gỡ luôn cặp `"key_dang_mo"` lơ lửng
                if (tail == '"' && stack.Count > 0 && stack.Peek() == '}')
                {
                    int prevQuote = FindOpeningQuoteIndex(repaired, repaired.Length - 1);
                    if (prevQuote > 0)
                    {
                        string beforeKey = repaired[..prevQuote].TrimEnd();
                        if (beforeKey.EndsWith("{", StringComparison.Ordinal) || beforeKey.EndsWith(",", StringComparison.Ordinal))
                        {
                            repaired = beforeKey.EndsWith(",", StringComparison.Ordinal)
                                ? beforeKey[..^1].TrimEnd()
                                : beforeKey;
                            continue;
                        }
                    }
                }

                // Trường hợp literal boolean/null bị cắt dở (ví dụ `: tru`, `: fal`, `: nul`)
                var danglingLiteral = Regex.Match(repaired, @":\s*(?:t(?:r(?:u)?)?|f(?:a(?:l(?:s)?)?)?|n(?:u(?:l)?)?)$");
                if (danglingLiteral.Success)
                {
                    repaired = repaired[..danglingLiteral.Index] + ": null";
                }
                break;
            }

            while (stack.Count > 0)
            {
                repaired += stack.Pop();
            }

            return repaired;
        }

        private static int FindOpeningQuoteIndex(string text, int closingQuoteIndex)
        {
            for (int i = closingQuoteIndex - 1; i >= 0; i--)
            {
                if (text[i] != '"') continue;
                int backslashes = 0;
                for (int b = i - 1; b >= 0 && text[b] == '\\'; b--)
                    backslashes++;
                if (backslashes % 2 == 0)
                    return i;
            }
            return -1;
        }
    }
}
