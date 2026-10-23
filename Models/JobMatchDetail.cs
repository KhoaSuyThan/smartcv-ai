namespace DoAnCS.Models
{
    public enum JobMatchStatus
    {
        Matched,          // Có từ khóa khớp (Score > 0%)
        NoMatch,          // Có kỹ năng nhưng không tìm thấy từ khóa trùng (Score == 0%)
        InsufficientData  // CV thiếu thông tin kỹ năng/kinh nghiệm để phân tích
    }

    /// <summary>
    /// Chứa thông tin giải thích chi tiết về điểm tương thích giữa CV và Công việc
    /// </summary>
    public class JobMatchDetail
    {
        public int Score { get; set; }
        public JobMatchStatus Status { get; set; } = JobMatchStatus.NoMatch;
        public List<string> MatchedSkills { get; set; } = new();
        public List<string> JobKeywords { get; set; } = new();
        public List<string> MissingSkills { get; set; } = new();
        public int TotalCvSkills { get; set; }
        public string SummaryText { get; set; } = string.Empty;
    }
}
