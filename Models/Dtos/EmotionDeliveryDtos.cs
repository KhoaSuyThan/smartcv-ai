using System;
using System.Collections.Generic;
using System.Linq;

namespace DoAnCS.Models.Dtos
{
    /// <summary>
    /// Chỉ số phong thái &amp; biểu cảm đa phương thức (FACS 52 Blendshapes + Giọng nói) của từng câu trả lời.
    /// Hoàn toàn phục vụ tự luyện phong thái, tuyệt đối không gắn nhãn gian lận.
    /// </summary>
    public class EmotionMetricsPayload
    {
        public int QuestionIndex { get; set; }
        public int EyeContactPct { get; set; }
        public int ConfidenceScore { get; set; }
        public int PositivityScore { get; set; }
        public int FramingPct { get; set; }
        public int DeliveryScore { get; set; }
        public int FaceVisiblePct { get; set; } = 100;
        public int ReadingCuePct { get; set; }
        public int SpeakingSamples { get; set; }
        public int TotalSamples { get; set; }
        public bool VoiceIncluded { get; set; }
        public int? Wpm { get; set; }
        public int? FillerCount { get; set; }
        public string DominantLabel { get; set; } = "Tự nhiên";
        public string? CoachingHint { get; set; }
    }

    /// <summary>
    /// Tổng hợp chỉ số phong thái toàn phiên luyện phỏng vấn Tự luận AI.
    /// Tương thích trực tiếp với biểu đồ Radar 5 trục (Giao tiếp mắt, Tự tin, Thân thiện, Khung hình, Nhịp nói).
    /// </summary>
    public class EmotionSessionSummary
    {
        public int AvgEyeContactPct { get; set; }
        public int AvgConfidenceScore { get; set; }
        public int AvgPositivityScore { get; set; }
        public int AvgFramingPct { get; set; }
        public int AvgDeliveryScore { get; set; }
        public int AvgFaceVisiblePct { get; set; } = 100;
        public int AvgReadingCuePct { get; set; }
        public int TotalSamples { get; set; }
        public int SpeakingSamples { get; set; }
        public int VoiceQuestionsCount { get; set; }
        public int? VoicePaceScore { get; set; }
        public bool HasVoicePace { get; set; }
        public string OverallLabel { get; set; } = "Tự nhiên";
        public List<string> Tips { get; set; } = new();
        public List<EmotionMetricsPayload> Timeline { get; set; } = new();

        /// <summary>
        /// Tính điểm trục thứ 5 (Nhịp nói, thang 30–100) dựa trên WPM trung bình các câu có giọng nói.
        /// Trả về null nếu người dùng chỉ gõ bàn phím (không bật Micro).
        /// </summary>
        public int? ComputeVoicePaceScore(double? fallbackAvgWpm = null)
        {
            var wpmVals = Timeline
                .Where(t => t.VoiceIncluded && t.Wpm.HasValue && t.Wpm.Value > 0)
                .Select(t => (double)t.Wpm!.Value)
                .ToList();

            double avgWpm;
            if (wpmVals.Count > 0)
            {
                avgWpm = wpmVals.Average();
            }
            else if (fallbackAvgWpm.HasValue && fallbackAvgWpm.Value > 0)
            {
                avgWpm = fallbackAvgWpm.Value;
            }
            else
            {
                return null;
            }

            double diff = avgWpm < 105 ? (105 - avgWpm) : (avgWpm > 155 ? (avgWpm - 155) : 0);
            return Math.Clamp((int)Math.Round(95 - diff * 0.9), 30, 100);
        }

        /// <summary>
        /// Tổng hợp chỉ số phong thái đa phương thức (Webcam + Giọng nói) toàn phiên luyện.
        /// </summary>
        public static EmotionSessionSummary Build(List<EmotionMetricsPayload> entries)
        {
            var valid = (entries ?? new List<EmotionMetricsPayload>())
                .Where(e => e != null && e.TotalSamples > 0)
                .OrderBy(e => e.QuestionIndex)
                .ToList();

            if (valid.Count == 0)
                return new EmotionSessionSummary();

            int avgEye = (int)Math.Round(valid.Average(e => Math.Clamp(e.EyeContactPct, 0, 100)));
            int avgConf = (int)Math.Round(valid.Average(e => Math.Clamp(e.ConfidenceScore, 0, 100)));
            int avgPos = (int)Math.Round(valid.Average(e => Math.Clamp(e.PositivityScore, 0, 100)));
            int avgFrame = (int)Math.Round(valid.Average(e => Math.Clamp(e.FramingPct, 0, 100)));
            int avgDelivery = (int)Math.Round(valid.Average(e => Math.Clamp(e.DeliveryScore, 0, 100)));
            int avgFaceVis = (int)Math.Round(valid.Average(e => Math.Clamp(e.FaceVisiblePct > 0 ? e.FaceVisiblePct : 100, 0, 100)));
            int avgReading = (int)Math.Round(valid.Average(e => Math.Clamp(e.ReadingCuePct, 0, 100)));
            int voiceQs = valid.Count(e => e.VoiceIncluded);

            bool strictConfident = avgDelivery >= 82 && avgEye >= 72 && avgConf >= 72 && avgFaceVis >= 85 && avgReading <= 25;
            string overallLabel = strictConfident ? "Tự tin & Chuyên nghiệp"
                : avgReading >= 35 ? "Khá rõ ý, cần hạn chế nhìn xuống ghi chú"
                : avgFaceVis < 75 ? "Thiếu hiện diện khung hình — giữ mặt rõ trước cam"
                : avgDelivery >= 68 ? "Ổn định & Khá tự nhiên"
                : avgDelivery >= 52 ? "Khá tập trung, cần thả lỏng thêm"
                : "Cần rèn luyện thêm phong thái trình bày";

            var tips = new List<string>();
            if (avgReading >= 30)
                tips.Add($"Phát hiện {avgReading}% thời lượng ánh mắt nhìn xuống hoặc liếc đọc ghi chú. Khi trả lời, hãy trình bày tự nhiên và nhìn thẳng về phía ống kính.");
            else if (avgEye >= 75)
                tips.Add($"Giao tiếp mắt rất tốt ({avgEye}%), tạo cảm giác tin cậy khi trình bày trước nhà tuyển dụng.");
            else if (avgEye < 62)
                tips.Add($"Tỷ lệ nhìn hướng camera đang ở mức {avgEye}%. Khi trình bày bằng giọng nói, hãy hướng mắt về phía webcam thay vì nhìn xuống bàn phím/giấy.");

            if (avgFaceVis < 85)
                tips.Add($"Khuôn mặt chỉ hiện diện rõ khoảng {avgFaceVis}% thời gian trả lời. Hạn chế cúi quá thấp, che mặt hoặc rời khỏi vùng camera.");

            if (avgConf >= 75)
                tips.Add($"Biểu cảm bình tĩnh và ổn định ({avgConf}/100), giữ nhịp đầu tốt trong suốt câu trả lời.");
            else if (avgConf < 62)
                tips.Add("Có một số khoảnh khắc cơ mặt hơi căng, nhíu mày hoặc tư thế đầu thiếu ổn định. Hãy hít thở nhẹ 2 giây trước khi bắt đầu trả lời.");

            if (avgPos < 50)
                tips.Add("Biểu cảm hơi cứng hoặc quá nghiêm túc; thả lỏng cơ mặt và mỉm cười nhẹ ở phần mở đầu sẽ tạo thiện cảm tốt hơn.");

            var wpmList = valid.Where(e => e.VoiceIncluded && (e.Wpm ?? 0) > 0).Select(e => e.Wpm!.Value).ToList();
            if (wpmList.Count > 0)
            {
                int avgWpm = (int)Math.Round(wpmList.Average());
                int totalFillers = valid.Where(e => e.VoiceIncluded).Sum(e => e.FillerCount ?? 0);
                if (avgWpm > 165)
                    tips.Add($"Tốc độ nói trung bình khá nhanh ({avgWpm} từ/phút). Giảm nhẹ về khoảng 120–155 từ/phút sẽ giúp bài trình bày mạch lạc và tự tin hơn.");
                else if (avgWpm < 95)
                    tips.Add($"Tốc độ nói hơi chậm ({avgWpm} từ/phút). Bạn có thể chuẩn bị sẵn khung ý STAR để diễn đạt liền mạch hơn.");
                else
                    tips.Add($"Nhịp nói rất tự nhiên ({avgWpm} từ/phút), kết hợp tốt với biểu cảm khuôn mặt.");

                if (totalFillers >= 4)
                    tips.Add($"Phát hiện {totalFillers} lần dùng từ thừa ('ừm', 'à', 'kiểu như'...). Nên ngắt nghỉ 1 giây thay vì lặp từ đệm.");
            }
            else
            {
                tips.Add("Bạn đang gõ chữ nên hệ thống đã nới nhẹ tiêu chí nhìn camera. Hãy thử kết hợp bật Micro trả lời trực tiếp để nhận đánh giá phong thái đầy đủ nhất.");
            }

            if (avgFrame < 65)
                tips.Add("Điều chỉnh lại góc máy để khuôn mặt nằm gọn ở phần giữa khung hình và đủ ánh sáng phía trước.");

            var summary = new EmotionSessionSummary
            {
                AvgEyeContactPct = avgEye,
                AvgConfidenceScore = avgConf,
                AvgPositivityScore = avgPos,
                AvgFramingPct = avgFrame,
                AvgDeliveryScore = avgDelivery,
                AvgFaceVisiblePct = avgFaceVis,
                AvgReadingCuePct = avgReading,
                TotalSamples = valid.Sum(e => e.TotalSamples),
                SpeakingSamples = valid.Sum(e => e.SpeakingSamples),
                VoiceQuestionsCount = voiceQs,
                OverallLabel = overallLabel,
                Tips = tips.Take(5).ToList(),
                Timeline = valid
            };

            var pace = summary.ComputeVoicePaceScore();
            summary.VoicePaceScore = pace;
            summary.HasVoicePace = pace.HasValue;
            return summary;
        }
    }
}
