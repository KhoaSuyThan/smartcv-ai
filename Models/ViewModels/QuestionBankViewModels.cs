using System;
using System.Collections.Generic;
using DoAnCS.Models;

namespace DoAnCS.Models.ViewModels
{
    /// <summary>
    /// ViewModel &amp; Request DTOs cho Cổng quản lý &amp; kiểm duyệt 2 bước Ngân hàng Đề (/QuestionBank) (SMARTCV-82).
    /// </summary>
    public sealed class QuestionBankIndexViewModel
    {
        public string ActiveTab { get; set; } = "approved"; // approved | pending | reports
        public string? FilterBankType { get; set; }
        public string? FilterTrackKey { get; set; }
        public byte? FilterDifficulty { get; set; }
        public string? FilterOrigin { get; set; }
        public string? SearchQuery { get; set; }
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int FilteredCount { get; set; }

        public int TotalApproved { get; set; }
        public int TotalDraft { get; set; }
        public int TotalNeedsReview { get; set; }
        public int TotalRejected { get; set; }
        public int OpenReportsCount { get; set; }
        public int EasyApprovedCount { get; set; }
        public int MediumApprovedCount { get; set; }
        public int HardApprovedCount { get; set; }

        public List<InterviewTrackOption> Tracks { get; set; } = new();
        public List<QuestionBankItem> ApprovedItems { get; set; } = new();
        public List<QuestionBankItem> PendingItems { get; set; } = new();
        public Dictionary<long, QuestionBankItem> ParentSeedMap { get; set; } = new();
        public List<QuestionReportRowDto> Reports { get; set; } = new();
        public Dictionary<int, string> ReviewerNames { get; set; } = new();
    }

    public sealed class QuestionReportRowDto
    {
        public long ReportId { get; set; }
        public long QuestionItemId { get; set; }
        public string ExternalKey { get; set; } = string.Empty;
        public string BankType { get; set; } = "mcq";
        public string TrackKey { get; set; } = string.Empty;
        public string Topic { get; set; } = string.Empty;
        public string ItemStatus { get; set; } = string.Empty;
        public int ItemReportCount { get; set; }
        public string ReporterName { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public string Status { get; set; } = "open";
        public DateTime CreatedAt { get; set; }
    }

    public sealed class CreateManualQuestionRequest
    {
        public string BankType { get; set; } = "mcq";
        public string TrackKey { get; set; } = "dotnet";
        public string Topic { get; set; } = string.Empty;
        public byte Difficulty { get; set; } = 2;
        public string BloomLevel { get; set; } = "Apply";
        public string? TagsCsv { get; set; }
        public string SourceName { get; set; } = string.Empty;
        public string SourceUrl { get; set; } = string.Empty;

        public string? Question { get; set; }
        public string? CodeSnippet { get; set; }
        public string? OptionA { get; set; }
        public string? OptionB { get; set; }
        public string? OptionC { get; set; }
        public string? OptionD { get; set; }
        public int CorrectIndex { get; set; }
        public string? Explanation { get; set; }

        public string? RawPayloadJson { get; set; }
    }

    public sealed class ImportQuestionJsonRequest
    {
        public string JsonText { get; set; } = string.Empty;
        public bool ImportAsDraft { get; set; } = false;
    }

    public sealed class GenerateVariantRequest
    {
        public byte? TargetDifficulty { get; set; }
    }

    public sealed class ReviewQuestionRequest
    {
        public string Decision { get; set; } = "approve"; // approve | reject
        public string? ReviewNote { get; set; }
        public string? Topic { get; set; }
        public byte? Difficulty { get; set; }
        public string? BloomLevel { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? PayloadJson { get; set; }
    }

    public sealed class UpdateQuestionRequest
    {
        public string? TrackKey { get; set; }
        public string? Topic { get; set; }
        public byte? Difficulty { get; set; }
        public string? BloomLevel { get; set; }
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
        public string? PayloadJson { get; set; }
        public string? Status { get; set; }
    }

    public sealed class ResolveReportRequest
    {
        public string Action { get; set; } = "resolved"; // resolved | dismissed
        public bool ReapproveItem { get; set; } = false;
    }

    public sealed class ReportQuestionRequest
    {
        public long? QuestionItemId { get; set; }
        public string? BankKey { get; set; }
        public int? SessionId { get; set; }
        public string Reason { get; set; } = "wrong_answer";
        public string Detail { get; set; } = string.Empty;
    }

    public sealed class StartWeakTopicDrillRequest
    {
        public int? RunId { get; set; }
        public int? ResumeId { get; set; }
        public string? TrackKey { get; set; }
        public byte? TargetLevel { get; set; }
        public int? RoadmapDay { get; set; }
        public List<string>? WeakTopics { get; set; }
    }
}
