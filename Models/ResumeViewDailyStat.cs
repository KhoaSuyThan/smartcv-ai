using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Bảng thống kê lượt xem CV tổng hợp theo ngày (Privacy-by-Design, không chứa PII).
    /// Tự động xóa bản ghi quá 90 ngày bởi CvViewAnalyticsRetentionService.
    /// </summary>
    public class ResumeViewDailyStat
    {
        [Key]
        public int StatID { get; set; }

        [Required]
        public int ResumeID { get; set; }

        [Required]
        [Column(TypeName = "date")]
        public DateTime ViewDateUtc { get; set; }

        [Required]
        [MaxLength(32)]
        public string SourceChannel { get; set; } = "portfolio";

        [Required]
        [MaxLength(32)]
        public string ReferrerGroup { get; set; } = "direct";

        [Required]
        [MaxLength(24)]
        public string ViewerType { get; set; } = "anonymous";

        [Required]
        [MaxLength(32)]
        public string RegionBucket { get; set; } = "disabled";

        public int TotalViews { get; set; } = 0;

        public int UniqueViews { get; set; } = 0;

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

        [ForeignKey(nameof(ResumeID))]
        public virtual Resume Resume { get; set; } = null!;
    }
}
