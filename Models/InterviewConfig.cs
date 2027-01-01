using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Cấu hình phòng luyện phỏng vấn động tập trung (bản ghi đơn nhất Id = 1).
    /// Cho phép Admin điều chỉnh số câu mặc định/tối đa, thời gian mỗi câu, ngưỡng pass,
    /// số lượt làm lại, quota phiên/ngày, bắt buộc 2 vòng và công tắc Webcam FACS ngay trên giao diện quản trị.
    /// </summary>
    [Table("InterviewConfigs")]
    public class InterviewConfig
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; } = 1;

        // 1. Phần Trắc nghiệm IT (Quiz - InterviewType = 1)
        public int QuizQuestionCount { get; set; } = 10;
        public int QuizMaxQuestionCount { get; set; } = 30;
        [Column(TypeName = "decimal(4, 1)")]
        public decimal QuizMinutesPerQuestion { get; set; } = 1.0m;
        public int QuizDurationMinutes { get; set; } = 10;

        // 2. Phần Code & Săn lỗi (InterviewType = 3)
        public int CodeQuestionCount { get; set; } = 3;
        public int CodeMaxQuestionCount { get; set; } = 10;
        [Column(TypeName = "decimal(4, 1)")]
        public decimal CodeMinutesPerQuestion { get; set; } = 5.0m;
        public int CodeDurationMinutes { get; set; } = 15;

        // 3. Phần Tình huống thực tế / Case Study (InterviewType = 4)
        public int CaseQuestionCount { get; set; } = 2;
        public int CaseMaxQuestionCount { get; set; } = 5;
        [Column(TypeName = "decimal(4, 1)")]
        public decimal CaseMinutesPerQuestion { get; set; } = 5.0m;
        public int CaseDurationMinutes { get; set; } = 10;

        // 4. Phần Tự luận 1-1 STAR (InterviewType = 0)
        public int StarQuestionCount { get; set; } = 3;
        public int StarMaxQuestionCount { get; set; } = 6;
        [Column(TypeName = "decimal(4, 1)")]
        public decimal StarMinutesPerQuestion { get; set; } = 4.0m;
        public int StarDurationMinutes { get; set; } = 12;

        // 5. Luật phiên phỏng vấn, quota & thích ứng độ khó
        public int PassThresholdPercent { get; set; } = 70;
        public int MaxRetriesPerRun { get; set; } = 1;
        public int DailySessionLimit { get; set; } = 3;
        public int LevelPromoteThreshold { get; set; } = 70;
        public int LevelDemoteThreshold { get; set; } = 55;
        public int LevelStreakRequired { get; set; } = 2;
        public bool RequireMultiRound { get; set; } = false;
        public bool EnableEmotionTracking { get; set; } = true;

        // 6. Quy chế Chống gian lận PV Online Doanh nghiệp (khóa tập trung bởi Admin — PHẦN IV)
        public int EnterpriseMaxOutCount { get; set; } = 3;
        public int EnterpriseMaxOutSeconds { get; set; } = 30;

        public int? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
