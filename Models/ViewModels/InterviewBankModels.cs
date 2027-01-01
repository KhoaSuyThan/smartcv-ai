using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DoAnCS.Models
{
    // =========================================================================
    // 1. DTO ĐỌC TỪ 6 FILE NGÂN HÀNG ĐỀ JSON (Data/InterviewBanks/*.json)
    // =========================================================================

    public class McqBankItem
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("track")]
        public string Track { get; set; } = string.Empty;

        [JsonPropertyName("topic")]
        public string Topic { get; set; } = string.Empty;

        [JsonPropertyName("difficulty")]
        public string Difficulty { get; set; } = "medium";

        [JsonPropertyName("tags")]
        public List<string> Tags { get; set; } = new();

        [JsonPropertyName("question")]
        public string Question { get; set; } = string.Empty;

        [JsonPropertyName("codeSnippet")]
        public string? CodeSnippet { get; set; }

        [JsonPropertyName("options")]
        public List<string> Options { get; set; } = new();

        [JsonPropertyName("correctIndex")]
        public int CorrectIndex { get; set; }

        [JsonPropertyName("explanation")]
        public string Explanation { get; set; } = string.Empty;
    }

    public class JsTestCaseItem
    {
        [JsonPropertyName("input")]
        public List<JsonElement> Input { get; set; } = new();

        [JsonPropertyName("expected")]
        public JsonElement Expected { get; set; }

        [JsonPropertyName("hidden")]
        public bool Hidden { get; set; }
    }

    public class CodeJsBankItem
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("difficulty")]
        public string Difficulty { get; set; } = "Trung bình";

        [JsonPropertyName("tags")]
        public List<string> Tags { get; set; } = new();

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; } = string.Empty;

        [JsonPropertyName("functionName")]
        public string FunctionName { get; set; } = string.Empty;

        [JsonPropertyName("starterCode")]
        public string StarterCode { get; set; } = string.Empty;

        [JsonPropertyName("solutionCode")]
        public string SolutionCode { get; set; } = string.Empty;

        [JsonPropertyName("explanation")]
        public string Explanation { get; set; } = string.Empty;

        [JsonPropertyName("testCases")]
        public List<JsTestCaseItem> TestCases { get; set; } = new();
    }

    public class CodeSqlBankItem
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("difficulty")]
        public string Difficulty { get; set; } = "Trung bình";

        [JsonPropertyName("tags")]
        public List<string> Tags { get; set; } = new();

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; } = string.Empty;

        [JsonPropertyName("setupSql")]
        public string SetupSql { get; set; } = string.Empty;

        [JsonPropertyName("starterSql")]
        public string StarterSql { get; set; } = string.Empty;

        [JsonPropertyName("solutionSql")]
        public string SolutionSql { get; set; } = string.Empty;

        [JsonPropertyName("orderSensitive")]
        public bool OrderSensitive { get; set; }

        [JsonPropertyName("explanation")]
        public string Explanation { get; set; } = string.Empty;

        [JsonPropertyName("expectedColumns")]
        public List<string> ExpectedColumns { get; set; } = new();

        [JsonPropertyName("expectedRows")]
        public List<List<JsonElement>> ExpectedRows { get; set; } = new();

        [JsonPropertyName("hiddenSetupSql")]
        public string? HiddenSetupSql { get; set; }

        [JsonPropertyName("hiddenExpectedRows")]
        public List<List<JsonElement>>? HiddenExpectedRows { get; set; }
    }

    public class BugHuntBankItem
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("language")]
        public string Language { get; set; } = "csharp";

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("difficulty")]
        public string Difficulty { get; set; } = "Trung bình";

        [JsonPropertyName("tags")]
        public List<string> Tags { get; set; } = new();

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; } = string.Empty;

        [JsonPropertyName("codeLines")]
        public List<string> CodeLines { get; set; } = new();

        [JsonPropertyName("bugLine")]
        public int BugLine { get; set; }

        [JsonPropertyName("options")]
        public List<string> Options { get; set; } = new();

        [JsonPropertyName("correctOptionIndex")]
        public int CorrectOptionIndex { get; set; }

        [JsonPropertyName("fixedCode")]
        public string FixedCode { get; set; } = string.Empty;

        [JsonPropertyName("explanation")]
        public string Explanation { get; set; } = string.Empty;
    }

    public class CaseStudyOptionScore
    {
        [JsonPropertyName("analysis")]
        public int Analysis { get; set; }

        [JsonPropertyName("feasibility")]
        public int Feasibility { get; set; }

        [JsonPropertyName("risk")]
        public int Risk { get; set; }

        [JsonPropertyName("impact")]
        public int Impact { get; set; }

        public int Average => (int)Math.Round((Analysis + Feasibility + Risk + Impact) / 4.0);
    }

    public class CaseStudyOptionItem
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;

        [JsonPropertyName("scores")]
        public CaseStudyOptionScore Scores { get; set; } = new();

        [JsonPropertyName("consequence")]
        public string Consequence { get; set; } = string.Empty;
    }

    public class CaseStudyStepItem
    {
        [JsonPropertyName("question")]
        public string Question { get; set; } = string.Empty;

        [JsonPropertyName("options")]
        public List<CaseStudyOptionItem> Options { get; set; } = new();
    }

    public class CaseStudyBankItem
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("domain")]
        public string Domain { get; set; } = "IT";

        [JsonPropertyName("difficulty")]
        public string Difficulty { get; set; } = "Trung bình";

        [JsonPropertyName("tags")]
        public List<string> Tags { get; set; } = new();

        [JsonPropertyName("context")]
        public string Context { get; set; } = string.Empty;

        [JsonPropertyName("constraints")]
        public List<string> Constraints { get; set; } = new();

        [JsonPropertyName("steps")]
        public List<CaseStudyStepItem> Steps { get; set; } = new();

        [JsonPropertyName("bestSummary")]
        public string BestSummary { get; set; } = string.Empty;

        // SMARTCV-82: Nguồn kiểm chứng & mức Bloom gắn khi nạp từ QuestionBankItems
        public long? QuestionItemId { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? BloomLevel { get; set; }
    }

    // =========================================================================
    // 2. PAYLOAD LƯU TRỮ TRONG InterviewMessage.ChoicesJson & SelectedAnswer
    // =========================================================================

    /// <summary>
    /// Bọc thống nhất 1 câu hỏi cho phòng thi Thực hành Code & Săn lỗi (InterviewType = 3).
    /// </summary>
    public class CodeChallengeStoredItem
    {
        public string Kind { get; set; } = "bughunt"; // "code_js" | "code_python" | "code_sql" | "bughunt"
        public string BankId { get; set; } = string.Empty;
        public long? QuestionItemId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Difficulty { get; set; } = "Trung bình";
        public string Language { get; set; } = "javascript";
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? BloomLevel { get; set; }
        public List<string> Tags { get; set; } = new();
        public CodeJsBankItem? CodeJs { get; set; }
        public CodeJsBankItem? CodePython { get; set; }
        public CodeSqlBankItem? CodeSql { get; set; }
        public BugHuntBankItem? BugHunt { get; set; }
    }

    public class CodeSubmissionItemDto
    {
        public int MessageId { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string? SubmittedCode { get; set; }
        public int PassedTests { get; set; }
        public int TotalTests { get; set; }
        public string? RunOutput { get; set; }
        public int? SelectedLine { get; set; }
        public int? SelectedOptionIndex { get; set; }
    }

    public class SubmitPracticeCodeRequest
    {
        public int SessionId { get; set; }
        public bool IsAutoSubmit { get; set; }
        public List<CodeSubmissionItemDto> Answers { get; set; } = new();
        public FocusTelemetryPayload? FocusTelemetry { get; set; }
    }

    public class CaseStudyAnswerItemDto
    {
        public int MessageId { get; set; }
        public List<int> SelectedOptions { get; set; } = new(); // 3 phần tử (0..3), -1 nếu bỏ trống
    }

    public class SubmitPracticeCaseStudyRequest
    {
        public int SessionId { get; set; }
        public bool IsAutoSubmit { get; set; }
        public List<CaseStudyAnswerItemDto> Answers { get; set; } = new();
        public FocusTelemetryPayload? FocusTelemetry { get; set; }
    }

    // =========================================================================
    // 3. VIEWMODELS CHO 2 TRANG PHÒNG THI & BÁO CÁO KẾT QUẢ
    // =========================================================================

    public class BankSkillBreakdownItem
    {
        public string SkillName { get; set; } = string.Empty;
        public int TotalItems { get; set; }
        public int AverageScore { get; set; }
        public int PassedItems { get; set; }
    }

    public class PracticeCodeQuestionViewModel
    {
        public int MessageId { get; set; }
        public int Index { get; set; }
        public string Kind { get; set; } = "bughunt"; // code_js | code_sql | bughunt
        public string BankId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public List<string> Tags { get; set; } = new();
        public string Prompt { get; set; } = string.Empty;

        // Dữ liệu hiển thị khi làm bài (đã lọc bỏ đáp án nếu Status == 0)
        public string? FunctionName { get; set; }
        public string? StarterCode { get; set; }
        public string? SetupSql { get; set; }
        public bool OrderSensitive { get; set; }
        public List<JsTestCaseItem>? TestCases { get; set; }
        public List<string>? ExpectedColumns { get; set; }
        public List<List<JsonElement>>? ExpectedRows { get; set; }
        public string? HiddenSetupSql { get; set; }
        public List<List<JsonElement>>? HiddenExpectedRows { get; set; }

        public List<string>? CodeLines { get; set; }
        public List<string>? BugOptions { get; set; }

        // Bài làm của ứng viên (nếu đã nộp)
        public string? SubmittedCode { get; set; }
        public int? PassedTests { get; set; }
        public int? TotalTests { get; set; }
        public int? SelectedLine { get; set; }
        public int? SelectedOptionIndex { get; set; }

        // Kết quả & lời giải (CHỈ điền khi Status == 1)
        public int? Score { get; set; }
        public string? Feedback { get; set; }
        public string? SolutionCode { get; set; }
        public string? Explanation { get; set; }
        public int? CorrectBugLine { get; set; }
        public int? CorrectOptionIndex { get; set; }
        public string? FixedCode { get; set; }

        // SMARTCV-82: Nguồn tham khảo chính thống & nhãn Bloom (hiển thị sau khi nộp bài)
        public long? QuestionItemId { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? BloomLevel { get; set; }
    }

    public class PracticeCodeViewModel
    {
        public int SessionId { get; set; }
        public int ResumeId { get; set; }
        public string ResumeTitle { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public int Status { get; set; } // 0 = đang làm, 1 = đã nộp
        public int? OverallScore { get; set; }
        public string? AiEvaluation { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public bool IsStarted { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? Deadline { get; set; }
        public int TimeLimitSeconds { get; set; }
        public int RemainingSeconds { get; set; }
        public FocusTelemetryPayload? FocusTelemetry { get; set; }
        public List<string> DetectedTags { get; set; } = new();
        public List<PracticeCodeQuestionViewModel> Questions { get; set; } = new();
        public List<BankSkillBreakdownItem> SkillBreakdown { get; set; } = new();

        public int CodeJsCount { get; set; }
        public int CodePythonCount { get; set; }
        public int CodeSqlCount { get; set; }
        public int BugHuntCount { get; set; }
        public int PassedCount { get; set; }
        public string DurationFormatted { get; set; } = "00:00";
    }

    public class PracticeCaseStudyStepViewModel
    {
        public int StepIndex { get; set; }
        public string Question { get; set; } = string.Empty;
        public List<string> OptionTexts { get; set; } = new();

        // Chỉ điền khi Status == 1
        public int? SelectedOptionIndex { get; set; }
        public int? BestOptionIndex { get; set; }
        public int? StepScore { get; set; }
        public string? SelectedConsequence { get; set; }
        public string? BestConsequence { get; set; }
        public CaseStudyOptionScore? SelectedPillarScores { get; set; }
    }

    public class PracticeCaseStudyScenarioViewModel
    {
        public int MessageId { get; set; }
        public int Index { get; set; }
        public string BankId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Domain { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public List<string> Tags { get; set; } = new();
        public string Context { get; set; } = string.Empty;
        public List<string> Constraints { get; set; } = new();
        public List<PracticeCaseStudyStepViewModel> Steps { get; set; } = new();

        // Chỉ điền khi Status == 1
        public int? Score { get; set; }
        public string? BestSummary { get; set; }
        public string? Feedback { get; set; }
        public long? QuestionItemId { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? BloomLevel { get; set; }
    }

    public class PracticeCaseStudyViewModel
    {
        public int SessionId { get; set; }
        public int ResumeId { get; set; }
        public string ResumeTitle { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public int Status { get; set; }
        public int? OverallScore { get; set; }
        public string? AiEvaluation { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public bool IsStarted { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? Deadline { get; set; }
        public int TimeLimitSeconds { get; set; }
        public int RemainingSeconds { get; set; }
        public FocusTelemetryPayload? FocusTelemetry { get; set; }
        public List<string> DetectedTags { get; set; } = new();
        public List<PracticeCaseStudyScenarioViewModel> Scenarios { get; set; } = new();
        public List<BankSkillBreakdownItem> DomainBreakdown { get; set; } = new();

        // Điểm trung bình 4 trụ cột (0..100) cho biểu đồ Radar khi Status == 1
        public int PillarAnalysis { get; set; }
        public int PillarFeasibility { get; set; }
        public int PillarRisk { get; set; }
        public int PillarImpact { get; set; }
        public string DurationFormatted { get; set; } = "00:00";
    }
}
