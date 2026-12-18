using System;

namespace DoAnCS.Models
{
    public class Application
    {
        public int ApplicationID { get; set; }
        public int JobID { get; set; }
        public Job Job { get; set; } = null!;

        public int ResumeID { get; set; }
        public Resume Resume { get; set; } = null!;

        public DateTime AppliedAt { get; set; } = DateTime.Now;
        public string Status { get; set; } = "Pending";

        // Các thông tin bổ sung sau khi duyệt
        public InterviewSchedule? InterviewSchedule { get; set; }
        public JobOffer? JobOffer { get; set; }

        /// <summary>
        /// Câu trả lời của ứng viên cho các câu hỏi sàng lọc của tin tuyển dụng (JSON, Nullable)
        /// </summary>
        public string? ScreeningAnswersJson { get; set; }
    }
}