using System.Collections.Generic;

namespace DoAnCS.Models
{
    /// <summary>
    /// Trạng thái hiển thị của Thẻ AI So khớp CV–JD tại trang chi tiết việc làm
    /// </summary>
    public enum JobMatchCardStatus
    {
        NotLoggedIn,      // Khách chưa đăng nhập
        NoResume,         // Đã đăng nhập nhưng chưa có CV trong hệ thống
        InsufficientData, // CV chưa có đủ thông tin (văn bản quá ngắn và không có kỹ năng) để đối soát
        Ready,            // Đã so khớp thành công từ dịch vụ AI
        Unavailable       // Dịch vụ AI offline, timeout hoặc gặp lỗi xử lý
    }

    /// <summary>
    /// ViewModel cho Thẻ AI So khớp CV–JD tại trang chi tiết việc làm (Home/Details)
    /// </summary>
    public class JobMatchCardViewModel
    {
        public JobMatchCardStatus Status { get; set; } = JobMatchCardStatus.NotLoggedIn;

        // Thông tin CV dùng để so khớp
        public int? ResumeId { get; set; }
        public string? ResumeTitle { get; set; }

        // Điểm số và mức độ tương thích
        public int MatchScore { get; set; }
        public string MatchLevel { get; set; } = "Chưa đủ dữ liệu";
        public double? SemanticSimilarity { get; set; }
        public double? EvidenceCoverage { get; set; }
        public string? Explanation { get; set; }

        // Bằng chứng kỹ năng đối sánh giữa CV và JD
        public List<string> MatchedSkills { get; set; } = new();
        public List<string> MissingSkills { get; set; } = new();
        public List<string> ProvenInProjects { get; set; } = new();

        // Thông số kỹ thuật đo lường
        public string? AlgorithmVersion { get; set; }
        public double LatencyMs { get; set; }
    }
}
