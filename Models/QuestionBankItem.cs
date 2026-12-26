using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Câu hỏi chuẩn hóa trong Ngân hàng Đề Uy tín (SMARTCV-82):
    /// Hỗ trợ kiểm duyệt 2 bước (draft -> approved/rejected) và tự động rút câu khi bị báo lỗi >= 3 lần (needs_review).
    /// </summary>
    [Table("QuestionBankItems")]
    public class QuestionBankItem
    {
        public const string StatusApproved = "approved";
        public const string StatusDraft = "draft";
        public const string StatusNeedsReview = "needs_review";
        public const string StatusRejected = "rejected";

        public const string OriginSeed = "seed_verified";
        public const string OriginHuman = "human_authored";
        public const string OriginAiVariant = "ai_variant";

        [Key]
        public long Id { get; set; }

        [Required]
        [MaxLength(80)]
        public string ExternalKey { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string BankType { get; set; } = "mcq"; // mcq | code_js | code_python | code_sql | bughunt | casestudy

        [Required]
        [MaxLength(40)]
        public string TrackKey { get; set; } = "dotnet";

        [Required]
        [MaxLength(120)]
        public string Topic { get; set; } = string.Empty;

        public byte Difficulty { get; set; } = 2; // 1 = Cơ bản | 2 = Trung bình | 3 = Nâng cao

        [MaxLength(20)]
        public string BloomLevel { get; set; } = "Understand";

        public string? TagsJson { get; set; }

        [Required]
        public string PayloadJson { get; set; } = "{}";

        [Required]
        [MaxLength(160)]
        public string SourceName { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        public string SourceUrl { get; set; } = string.Empty;

        [MaxLength(30)]
        public string OriginType { get; set; } = OriginSeed;

        public long? ParentSeedId { get; set; }

        [MaxLength(20)]
        public string Status { get; set; } = StatusApproved;

        public int? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }

        [MaxLength(300)]
        public string? ReviewNote { get; set; }

        public int ReportCount { get; set; } = 0;
        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<QuestionReport> Reports { get; set; } = new();
    }

    /// <summary>
    /// Báo lỗi câu hỏi từ ứng viên sau khi nộp bài (SMARTCV-82).
    /// Khi đạt >= 3 báo lỗi mở từ các người dùng khác nhau, câu hỏi tự động chuyển sang needs_review và rút khỏi phòng thi.
    /// </summary>
    [Table("QuestionReports")]
    public class QuestionReport
    {
        public const string StatusOpen = "open";
        public const string StatusResolved = "resolved";
        public const string StatusDismissed = "dismissed";

        [Key]
        public long Id { get; set; }

        [Required]
        public long QuestionItemId { get; set; }

        [ForeignKey(nameof(QuestionItemId))]
        public QuestionBankItem? QuestionItem { get; set; }

        public int? SessionId { get; set; }

        [Required]
        public int UserID { get; set; }

        [MaxLength(40)]
        public string Reason { get; set; } = "other";

        [Required]
        [MaxLength(500)]
        public string Detail { get; set; } = string.Empty;

        [MaxLength(20)]
        public string Status { get; set; } = StatusOpen;

        public int? ResolvedBy { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
