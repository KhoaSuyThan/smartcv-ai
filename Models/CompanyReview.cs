using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Đánh giá Công ty IT ẩn danh theo 5 tiêu chí cốt lõi (Lương thưởng, Văn hóa, OT, Đào tạo, Quản lý)
    /// </summary>
    public class CompanyReview
    {
        [Key]
        public int ReviewID { get; set; }

        [Required]
        public int CompanyID { get; set; }

        [ForeignKey(nameof(CompanyID))]
        public virtual Company Company { get; set; } = null!;

        [Required]
        public int UserID { get; set; }

        [ForeignKey(nameof(UserID))]
        public virtual User User { get; set; } = null!;

        /// <summary>
        /// Chức danh / vai trò hiển thị ẩn danh (VD: "Backend Developer", "Intern / Fresher IT")
        /// </summary>
        [StringLength(120)]
        public string JobTitleRole { get; set; } = "Nhân sự IT";

        [Range(1.0, 5.0)]
        public double SalaryRating { get; set; } = 4.0;

        [Range(1.0, 5.0)]
        public double CultureRating { get; set; } = 4.0;

        [Range(1.0, 5.0)]
        public double OvertimeRating { get; set; } = 4.0;

        [Range(1.0, 5.0)]
        public double TrainingRating { get; set; } = 4.0;

        [Range(1.0, 5.0)]
        public double ManagementRating { get; set; } = 4.0;

        /// <summary>
        /// Điểm trung bình 5 tiêu chí (làm tròn 1 chữ số thập phân)
        /// </summary>
        public double OverallRating { get; set; } = 4.0;

        /// <summary>
        /// Có khuyến nghị bạn bè làm việc tại công ty này không
        /// </summary>
        public bool RecommendToFriend { get; set; } = true;

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        [StringLength(2000)]
        public string? Pros { get; set; }

        [StringLength(2000)]
        public string? Cons { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
