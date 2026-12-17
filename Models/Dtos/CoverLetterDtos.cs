using System;
using System.ComponentModel.DataAnnotations;

namespace DoAnCS.Models.Dtos
{
    /// <summary>
    /// DTO yêu cầu AI sinh thư xin việc Cover Letter
    /// </summary>
    public class GenerateCoverLetterDto
    {
        public int? ResumeId { get; set; }           // ID hồ sơ CV trong hệ thống (nếu có)
        public string? RawResumeText { get; set; }    // Nội dung CV tùy biến (nếu không chọn CV lưu sẵn)
        public int? JobId { get; set; }               // ID việc làm trên SmartCV (nếu có)

        [MaxLength(8000, ErrorMessage = "Mô tả công việc không được vượt quá 8.000 ký tự.")]
        public string? JobDescription { get; set; }   // Nội dung JD mục tiêu

        [MaxLength(200)]
        public string? TargetJobTitle { get; set; }   // Tên vị trí (VD: Senior .NET Developer)

        // Bí danh tương thích linh hoạt giữa client gửi jobTitle hoặc targetJobTitle
        public string? JobTitle
        {
            get => TargetJobTitle;
            set { if (string.IsNullOrWhiteSpace(TargetJobTitle)) TargetJobTitle = value; }
        }

        [MaxLength(200)]
        public string? CompanyName { get; set; }      // Tên công ty (VD: FPT Software)

        [MaxLength(100)]
        public string? RecipientName { get; set; }    // Người nhận (VD: Ban Tuyển Dụng / HR Manager)

        public string Tone { get; set; } = "Professional"; // Professional | Confident | Creative | Concise

        [MaxLength(10)]
        public string Language { get; set; } = "vi"; // vi | en | ja | ko | zh
    }

    /// <summary>
    /// DTO lưu hoặc cập nhật Cover Letter vào CSDL
    /// </summary>
    public class SaveCoverLetterDto
    {
        public int? Id { get; set; }                  // Null nếu tạo mới, có giá trị nếu cập nhật
        public int? ResumeId { get; set; }
        public int? JobId { get; set; }

        [Required(ErrorMessage = "Tiêu đề thư không được để trống.")]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? TargetJobTitle { get; set; }

        // Bí danh tương thích linh hoạt giữa client gửi jobTitle hoặc targetJobTitle
        public string? JobTitle
        {
            get => TargetJobTitle;
            set { if (string.IsNullOrWhiteSpace(TargetJobTitle)) TargetJobTitle = value; }
        }

        [MaxLength(200)]
        public string? CompanyName { get; set; }

        public string? JobDescription { get; set; }

        [Required]
        [MaxLength(50)]
        public string Tone { get; set; } = "Professional";

        [Required(ErrorMessage = "Nội dung thư không được để trống.")]
        public string Content { get; set; } = string.Empty;
    }

    /// <summary>
    /// DTO phản hồi kết quả sinh Cover Letter cho Client
    /// </summary>
    public class CoverLetterResponseDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? GeneratedContent { get; set; }
        public string? Content => GeneratedContent;   // Bí danh tương thích Frontend
        public string? EngineUsed { get; set; }       // "Ollama-Qwen2.5" hoặc "Gemini-Cloud"
        public string? ModelUsed => EngineUsed;       // Bí danh tương thích Frontend
        public int? CoverLetterId { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    /// <summary>
    /// DTO tóm tắt danh sách Cover Letter của ứng viên
    /// </summary>
    public class CoverLetterSummaryDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? TargetJobTitle { get; set; }
        public string? CompanyName { get; set; }
        public string Tone { get; set; } = "Professional";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string Snippet { get; set; } = string.Empty;
    }
}
