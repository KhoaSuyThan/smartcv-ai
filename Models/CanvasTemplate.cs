using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Bảng lưu danh mục mẫu CV chuẩn ATS của SmartCV Canvas Studio.
    /// Đồng bộ tự động từ các tệp JSON Blueprint trong Data/CanvasTemplates/.
    /// </summary>
    [Table("CanvasTemplates")]
    public class CanvasTemplate
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(80)]
        public string TemplateKey { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string TemplateName { get; set; } = string.Empty;

        [StringLength(80)]
        public string IndustryCategory { get; set; } = "Đa ngành nghề";

        [StringLength(40)]
        public string LayoutType { get; set; } = "single-column";

        [StringLength(80)]
        public string Badge { get; set; } = "Chuẩn ATS";

        [StringLength(500)]
        public string? Description { get; set; }

        [StringLength(100)]
        public string PrimaryFont { get; set; } = "Inter, sans-serif";

        [StringLength(20)]
        public string AccentColor { get; set; } = "#0f172a";

        public string? ThumbnailSvg { get; set; }

        [StringLength(300)]
        public string? ThumbnailUrl { get; set; }

        /// <summary>
        /// Danh sách điểm nổi bật dạng mảng JSON chuỗi
        /// </summary>
        public string? FeaturesJson { get; set; }

        /// <summary>
        /// Biến màu & font chủ đề (Theme Tokens JSON)
        /// </summary>
        public string? ThemeJson { get; set; }

        /// <summary>
        /// Dữ liệu hồ sơ mẫu theo ngành nghề (Sample Data JSON)
        /// </summary>
        public string? SampleDataJson { get; set; }

        /// <summary>
        /// Cấu trúc bố cục trang A4 & các phần tử (Blueprint JSON)
        /// </summary>
        public string? BlueprintJson { get; set; }

        public bool IsPremium { get; set; } = false;

        public bool IsActive { get; set; } = true;

        public int SortOrder { get; set; } = 0;

        public int UsageCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
