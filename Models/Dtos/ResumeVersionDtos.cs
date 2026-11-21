using System;
using System.ComponentModel.DataAnnotations;

namespace DoAnCS.Models.Dtos
{
    /// <summary>
    /// DTO yêu cầu tạo bản sao CV gắn với vị trí ứng tuyển / nhà tuyển dụng (SMARTCV-7)
    /// </summary>
    public class CreateJobVersionDto
    {
        [Required(ErrorMessage = "Mã CV gốc là bắt buộc.")]
        public int RootResumeId { get; set; }

        [Required(ErrorMessage = "Tên phiên bản CV là bắt buộc.")]
        [MaxLength(200, ErrorMessage = "Tên phiên bản không được vượt quá 200 ký tự.")]
        public string VersionTitle { get; set; } = string.Empty;

        public int? TargetJobId { get; set; }

        [MaxLength(255, ErrorMessage = "Tên nhà tuyển dụng không được vượt quá 255 ký tự.")]
        public string? TargetCompanyName { get; set; }

        [MaxLength(200, ErrorMessage = "Tên vị trí ứng tuyển không được vượt quá 200 ký tự.")]
        public string? TargetJobTitle { get; set; }
    }

    /// <summary>
    /// DTO tóm tắt thông tin phiên bản CV con
    /// </summary>
    public class ResumeVersionSummaryDto
    {
        public int ResumeId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public string? TargetCompanyName { get; set; }
        public int? TargetJobId { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool HasApplications { get; set; }
    }
}
