using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Bảng lưu bộ nhớ đệm 24 giờ kết quả đánh giá kho mã nguồn GitHub / GitLab (SMARTCV-77 &amp; SMARTCV-78).
    /// Hỗ trợ gắn ngữ cảnh cả Nhà tuyển dụng (ApplicationId) lẫn Ứng viên tự kiểm tra (ResumeId).
    /// </summary>
    [Table("GitEvaluations")]
    public class GitEvaluation
    {
        [Key]
        public int Id { get; set; }

        /// <summary>Mã đơn ứng tuyển liên quan (nullable khi ứng viên tự chấm trong Studio).</summary>
        public int? ApplicationId { get; set; }

        /// <summary>Mã bản CV liên quan (nullable khi Nhà tuyển dụng dán link tay).</summary>
        public int? ResumeId { get; set; }

        /// <summary>Mã người dùng liên quan (FK nullable ON DELETE SET NULL).</summary>
        public int? UserId { get; set; }

        /// <summary>Mã công ty thực hiện chấm (null nếu ứng viên tự chấm).</summary>
        public int? CompanyId { get; set; }

        [Required]
        [MaxLength(500)]
        public string GithubUrl { get; set; } = string.Empty;

        /// <summary>Khóa chuẩn hóa dùng tra cứu cache 24h (vd: "username", "username/repo", "gitlab:owner/repo").</summary>
        [Required]
        [MaxLength(255)]
        public string NormalizedTarget { get; set; } = string.Empty;

        /// <summary>Chế độ chấm: "rule_basic" (0 token) hoặc "ai_deep" (AI nhận xét &amp; 3 câu hỏi xoáy repo).</summary>
        [Required]
        [MaxLength(20)]
        public string EvalMode { get; set; } = "rule_basic";

        /// <summary>Tổng điểm 0..100 (TINYINT trên SQL Server).</summary>
        public byte OverallScore { get; set; }

        /// <summary>Điểm Trụ cột 1: Tiến trình &amp; Kỷ luật Git (/25).</summary>
        public byte? CommitScore { get; set; }

        /// <summary>Điểm Trụ cột 2: Phân công &amp; Đóng góp thực tế (/25).</summary>
        public byte? BranchScore { get; set; }

        /// <summary>Điểm Trụ cột 4: Tài liệu &amp; Khả năng trình bày (/20).</summary>
        public byte? ReadmeScore { get; set; }

        /// <summary>Điểm Trụ cột 3: Kiến trúc, Tự động hóa &amp; An toàn (/30).</summary>
        public byte? HygieneScore { get; set; }

        /// <summary>Toàn bộ số liệu định lượng, 4 trụ cột · 12 tiêu chí và danh sách Top 3-5 repo (JSON).</summary>
        public string? MetricsJson { get; set; }

        /// <summary>Nhận xét AI &amp; 3 câu hỏi xoáy repo cho chế độ ai_deep (JSON).</summary>
        public string? AiReviewJson { get; set; }

        /// <summary>Mốc thời gian UTC lúc hoàn tất đánh giá (dùng tính TTL 24 giờ).</summary>
        public DateTime EvaluatedAt { get; set; } = DateTime.UtcNow;

        public virtual User? User { get; set; }
    }
}
