using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Đề Phỏng vấn Online Chính thức của Doanh nghiệp (2 Vòng + Proctoring 7 lớp).
    /// Tách biệt hoàn toàn khỏi Phòng Luyện tập tự do (InterviewSessions / InterviewRuns).
    /// </summary>
    [Table("EnterpriseAssessments")]
    public class EnterpriseAssessment
    {
        public const string StatusDraft = "draft";
        public const string StatusSent = "sent";
        public const string StatusInProgress = "in_progress";
        public const string StatusSubmitted = "submitted";
        public const string StatusDisqualified = "disqualified";

        [Key]
        public int Id { get; set; }

        public int CompanyID { get; set; }
        public int RecruiterUserID { get; set; }
        public int? ApplicationID { get; set; }
        public int CandidateUserID { get; set; }
        public int? JobID { get; set; }

        [Required]
        [StringLength(255)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string Status { get; set; } = StatusDraft; // draft | sent | in_progress | submitted | disqualified

        public int TimeLimitMinutes { get; set; } = 30;
        public byte MaxOutCount { get; set; } = 3;
        public int MaxOutSeconds { get; set; } = 30;

        public DateTime? ExpiresAt { get; set; }
        public DateTime? SentAt { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }

        [StringLength(120)]
        public string? SubmitReason { get; set; }

        // Điểm năng lực (tách bạch tuyệt đối khỏi điểm toàn vẹn)
        public int? Round1Score { get; set; }
        public int? Round2Score { get; set; }
        public int? OverallScore { get; set; }

        // Điểm toàn vẹn & Nhật ký Proctoring 7 lớp
        public int IntegrityScore { get; set; } = 100;

        [Required]
        [StringLength(30)]
        public string IntegrityVerdict { get; set; } = "clean"; // clean | warning | high_risk

        public int OutOfFocusCount { get; set; }
        public int TotalOutSeconds { get; set; }
        public string? ProctoringLogJson { get; set; }
        public string? ViolationSnapshotsJson { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties (ON DELETE NO ACTION tránh Multiple Cascade Paths của SQL Server)
        public Company? Company { get; set; }
        public User? RecruiterUser { get; set; }
        public Application? Application { get; set; }
        public User? CandidateUser { get; set; }
        public Job? Job { get; set; }

        public ICollection<EnterpriseAssessmentQuestion> Questions { get; set; } = new List<EnterpriseAssessmentQuestion>();
    }

    /// <summary>
    /// Từng câu hỏi trong Đề Phỏng vấn Online Doanh nghiệp (gom từ 4 nguồn: GitHub Live Code, GitHub Xoáy code, CV Deep, HR tự thêm).
    /// </summary>
    [Table("EnterpriseAssessmentQuestions")]
    public class EnterpriseAssessmentQuestion
    {
        [Key]
        public long Id { get; set; }

        public int AssessmentId { get; set; }

        [Required]
        [StringLength(30)]
        public string SourceType { get; set; } = "hr_custom"; // github_live_code | github_qa | cv_deep | hr_custom

        [Required]
        [StringLength(30)]
        public string RoundType { get; set; } = "star_qa"; // quiz | live_code | case_study | star_qa

        public byte RoundNumber { get; set; } = 2;
        public int SortOrder { get; set; }

        [StringLength(180)]
        public string? Topic { get; set; }

        [Required]
        public string QuestionText { get; set; } = string.Empty;

        public string? PayloadJson { get; set; }
        public string? CandidateAnswerJson { get; set; }
        public int? AiScore { get; set; }
        public string? AiFeedback { get; set; }
        public DateTime? GradedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey(nameof(AssessmentId))]
        public EnterpriseAssessment? Assessment { get; set; }
    }
}
