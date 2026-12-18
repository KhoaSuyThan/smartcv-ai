using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace DoAnCS.Models.Dtos
{
    /// <summary>
    /// Cấu trúc 1 câu hỏi sàng lọc nhanh do Nhà tuyển dụng gắn vào tin tuyển dụng (Easy Apply)
    /// </summary>
    public class ScreeningQuestionItem
    {
        public string Id { get; set; } = string.Empty;
        public string Question { get; set; } = string.Empty;
        /// <summary>
        /// "text" (Văn bản ngắn), "yesno" (Có / Không), "checkbox" (Chọn nhiều), "radio" (Chọn 1)
        /// </summary>
        public string Type { get; set; } = "text";
        public bool Required { get; set; } = true;
        /// <summary>
        /// Danh sách lựa chọn khi Type là "checkbox" hoặc "radio" (tối đa 8 lựa chọn)
        /// </summary>
        public List<string> Options { get; set; } = new();
    }

    /// <summary>
    /// Câu trả lời sàng lọc của Ứng viên khi nộp CV ứng tuyển
    /// </summary>
    public class ScreeningAnswerItem
    {
        public string QuestionId { get; set; } = string.Empty;
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
    }

    /// <summary>
    /// Helper chuẩn hóa, parse và kiểm tra hợp lệ JSON câu hỏi/câu trả lời sàng lọc
    /// </summary>
    public static class ScreeningQuestionHelper
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public const int MaxQuestionsPerJob = 5;
        public const int MaxOptionsPerQuestion = 8;

        private static string NormalizeType(string? rawType)
        {
            return (rawType ?? "text").Trim().ToLowerInvariant() switch
            {
                "yesno" => "yesno",
                "checkbox" => "checkbox",
                "radio" => "radio",
                _ => "text"
            };
        }

        public static List<ScreeningQuestionItem> ParseQuestions(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<ScreeningQuestionItem>();
            try
            {
                var items = JsonSerializer.Deserialize<List<ScreeningQuestionItem>>(json, JsonOptions);
                if (items == null) return new List<ScreeningQuestionItem>();

                return items
                    .Where(q => q != null && !string.IsNullOrWhiteSpace(q.Question))
                    .Take(MaxQuestionsPerJob)
                    .Select((q, idx) =>
                    {
                        var normType = NormalizeType(q.Type);
                        var opts = (normType == "checkbox" || normType == "radio") && q.Options != null
                            ? q.Options
                                .Where(o => !string.IsNullOrWhiteSpace(o))
                                .Select(o => o.Trim().Length > 100 ? o.Trim().Substring(0, 100) : o.Trim())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .Take(MaxOptionsPerQuestion)
                                .ToList()
                            : new List<string>();

                        // Nếu NTD chọn checkbox/radio nhưng chưa nhập lựa chọn nào -> rơi an toàn về "text"
                        if ((normType == "checkbox" || normType == "radio") && opts.Count == 0)
                        {
                            normType = "text";
                        }

                        return new ScreeningQuestionItem
                        {
                            Id = string.IsNullOrWhiteSpace(q.Id) ? $"q{idx + 1}" : q.Id.Trim(),
                            Question = q.Question.Trim().Length > 300 ? q.Question.Trim().Substring(0, 300) : q.Question.Trim(),
                            Type = normType,
                            Required = q.Required,
                            Options = opts
                        };
                    })
                    .ToList();
            }
            catch
            {
                return new List<ScreeningQuestionItem>();
            }
        }

        public static string? NormalizeQuestionsJson(string? rawJson)
        {
            var parsed = ParseQuestions(rawJson);
            if (parsed.Count == 0) return null;
            return JsonSerializer.Serialize(parsed, JsonOptions);
        }

        public static List<ScreeningAnswerItem> ParseAnswers(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<ScreeningAnswerItem>();
            try
            {
                var items = JsonSerializer.Deserialize<List<ScreeningAnswerItem>>(json, JsonOptions);
                if (items == null) return new List<ScreeningAnswerItem>();
                return items
                    .Where(a => a != null && (!string.IsNullOrWhiteSpace(a.Question) || !string.IsNullOrWhiteSpace(a.Answer)))
                    .Select(a => new ScreeningAnswerItem
                    {
                        QuestionId = (a.QuestionId ?? string.Empty).Trim(),
                        Question = (a.Question ?? string.Empty).Trim(),
                        Answer = (a.Answer ?? string.Empty).Trim()
                    })
                    .ToList();
            }
            catch
            {
                return new List<ScreeningAnswerItem>();
            }
        }

        /// <summary>
        /// Kiểm tra câu trả lời sàng lọc của ứng viên khớp với danh sách câu hỏi bắt buộc của tin tuyển dụng
        /// </summary>
        public static (bool IsValid, string? ErrorMessage, string? NormalizedJson) ValidateAndNormalizeAnswers(
            string? jobQuestionsJson,
            string? candidateAnswersJson)
        {
            var questions = ParseQuestions(jobQuestionsJson);
            if (questions.Count == 0)
            {
                return (true, null, null);
            }

            var rawAnswers = ParseAnswers(candidateAnswersJson);
            var answerById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in rawAnswers)
            {
                if (!string.IsNullOrWhiteSpace(a.QuestionId))
                {
                    answerById[a.QuestionId] = a.Answer;
                }
            }

            var normalized = new List<ScreeningAnswerItem>();
            for (int i = 0; i < questions.Count; i++)
            {
                var q = questions[i];
                string ans = answerById.TryGetValue(q.Id, out var found)
                    ? found.Trim()
                    : (i < rawAnswers.Count ? rawAnswers[i].Answer.Trim() : string.Empty);

                if (ans.Length > 1000)
                {
                    ans = ans.Substring(0, 1000);
                }

                if (q.Required && string.IsNullOrWhiteSpace(ans))
                {
                    return (false, $"Vui lòng trả lời câu hỏi sàng lọc bắt buộc: \"{q.Question}\"", null);
                }

                normalized.Add(new ScreeningAnswerItem
                {
                    QuestionId = q.Id,
                    Question = q.Question,
                    Answer = string.IsNullOrWhiteSpace(ans) ? "(Không trả lời)" : ans
                });
            }

            return (true, null, JsonSerializer.Serialize(normalized, JsonOptions));
        }
    }
}
