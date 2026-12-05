using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Yêu cầu gia nhập doanh nghiệp đã tồn tại của HR mới (SEC-02: chống chiếm quyền doanh nghiệp).
    /// Status: 0 = Pending (Chờ duyệt), 1 = Approved (Đã duyệt), 2 = Rejected (Từ chối), 3 = Cancelled (Người gửi hủy).
    /// </summary>
    public class CompanyJoinRequest
    {
        [Key]
        public int RequestID { get; set; }

        [Required]
        public int UserID { get; set; }

        [ForeignKey("UserID")]
        public virtual User? User { get; set; }

        [Required]
        public int CompanyID { get; set; }

        [ForeignKey("CompanyID")]
        public virtual Company? Company { get; set; }

        // 0: Pending, 1: Approved, 2: Rejected, 3: Cancelled
        public int Status { get; set; } = 0;

        [MaxLength(500)]
        public string? Note { get; set; }

        public int? ReviewedByUserID { get; set; }

        [ForeignKey("ReviewedByUserID")]
        public virtual User? ReviewedByUser { get; set; }

        [MaxLength(500)]
        public string? DecisionNote { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? ReviewedAt { get; set; }
    }
}
