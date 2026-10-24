using System.Collections.Generic;

namespace DoAnCS.Models
{
    public enum JobMatchStatus
    {
        Matched,          // Có từ khóa / ngữ nghĩa khớp
        NoMatch,          // Có kỹ năng nhưng không tìm thấy điểm tương đồng
        InsufficientData  // CV thiếu thông tin kỹ năng/kinh nghiệm để phân tích
    }

    /// <summary>
    /// Chứa thông tin giải thích chi tiết về mức độ tương thích giữa CV và Công việc (Semantic + Evidence Scorer)
    /// </summary>
    public class JobMatchDetail
    {
        public int Score { get; set; }
        public JobMatchStatus Status { get; set; } = JobMatchStatus.NoMatch;
        public string MatchLevel { get; set; } = "Liên quan thấp"; // "Phù hợp cao" | "Phù hợp một phần" | "Liên quan thấp" | "Chưa đủ dữ liệu"
        public double SemanticSimilarity { get; set; } = 0.0;
        public double EvidenceScore { get; set; } = 0.0;
        public bool IsAiEvaluated { get; set; } = false;
        public string AlgorithmVersion { get; set; } = string.Empty;
        public List<string> MatchedSkills { get; set; } = new();
        public List<string> JobKeywords { get; set; } = new();
        public List<string> MissingSkills { get; set; } = new();
        public List<string> ProvenInProjects { get; set; } = new();
        public int TotalCvSkills { get; set; }
        public string SummaryText { get; set; } = string.Empty;
    }
}
