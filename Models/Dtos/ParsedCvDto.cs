using System;
using System.Collections.Generic;

namespace DoAnCS.Models.Dtos
{
    /// <summary>
    /// DTO chứa thông tin chung của ứng viên từ CV
    /// </summary>
    public class ParsedCvGeneralDto
    {
        public string FullName { get; set; } = string.Empty;
        public string JobTitle { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string BirthDate { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Website { get; set; } = string.Empty;
    }

    /// <summary>
    /// DTO mục Học vấn
    /// </summary>
    public class ParsedCvEducationDto
    {
        public string School { get; set; } = string.Empty;
        public string Major { get; set; } = string.Empty;
        public string Year { get; set; } = string.Empty;
        public string GradType { get; set; } = string.Empty;
    }

    /// <summary>
    /// DTO mục Kinh nghiệm làm việc
    /// </summary>
    public class ParsedCvExperienceDto
    {
        public string Company { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;
        public string Desc { get; set; } = string.Empty;
    }

    /// <summary>
    /// DTO mục Kỹ năng
    /// </summary>
    public class ParsedCvSkillDto
    {
        public string Name { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty; // Thành thạo, Khá, Cơ bản...
    }

    /// <summary>
    /// DTO mục Dự án thực chiến
    /// </summary>
    public class ParsedCvProjectDto
    {
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;
        public string Desc { get; set; } = string.Empty;
    }

    /// <summary>
    /// DTO mục Chứng chỉ / Bằng cấp
    /// </summary>
    public class ParsedCvCertificationDto
    {
        public string Name { get; set; } = string.Empty;
        public string Year { get; set; } = string.Empty;
    }

    /// <summary>
    /// DTO tổng hợp kết quả bóc tách CV phục vụ màn hình Review và nạp vào Vue CV Builder
    /// </summary>
    public class ParsedCvDto
    {
        public ParsedCvGeneralDto General { get; set; } = new ParsedCvGeneralDto();
        public List<ParsedCvEducationDto> Educations { get; set; } = new List<ParsedCvEducationDto>();
        public List<ParsedCvExperienceDto> Experiences { get; set; } = new List<ParsedCvExperienceDto>();
        public List<ParsedCvSkillDto> Skills { get; set; } = new List<ParsedCvSkillDto>();
        public List<ParsedCvProjectDto> Projects { get; set; } = new List<ParsedCvProjectDto>();
        public List<ParsedCvCertificationDto> Certifications { get; set; } = new List<ParsedCvCertificationDto>();

        public int RawTextWordCount { get; set; } = 0;
        public bool IsScannedOrEmpty { get; set; } = false;
        public string? WarningMessage { get; set; }
        public string AiProvider { get; set; } = "Local AI (Qwen 2.5 3B)";
    }

    /// <summary>
    /// Request DTO khi người dùng xác nhận nạp CV sau khi review
    /// </summary>
    public class ConfirmImportCvRequest
    {
        public ParsedCvDto Dto { get; set; } = new ParsedCvDto();
        public ParsedCvDto? ParsedCv { get; set; }
        public int TemplateId { get; set; } = 39;
    }
}
