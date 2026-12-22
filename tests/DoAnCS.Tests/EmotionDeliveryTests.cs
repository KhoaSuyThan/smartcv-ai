using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Xunit;

namespace DoAnCS.Tests
{
    public class EmotionDeliveryTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        [Fact]
        public void SanitizeAndBuildSummary_ComputesFiveAxesAndSanitizesForbiddenLabel()
        {
            var svc = new EmotionDeliveryService();
            var rawJson = JsonSerializer.Serialize(new
            {
                questionIndex = 99,
                eyeContactPct = 120,
                confidenceScore = 84,
                positivityScore = 76,
                framingPct = 88,
                deliveryScore = 86,
                faceVisiblePct = 95,
                readingCuePct = 5,
                speakingSamples = 8,
                totalSamples = 10,
                voiceIncluded = true,
                dominantLabel = "Nghi gian lận"
            });

            var speechDto = new SpeechWpmMetricsDto
            {
                Status = "ok",
                Wpm = 135,
                WordCount = 45,
                EffectiveSpeakingSeconds = 20
            };

            var sanitized = svc.SanitizeClientMetrics(rawJson, 1, speechDto, 1);
            Assert.NotNull(sanitized);
            Assert.Equal(1, sanitized!.QuestionIndex);
            Assert.Equal(100, sanitized.EyeContactPct);
            Assert.Equal(135, sanitized.Wpm);
            Assert.Equal(1, sanitized.FillerCount);
            Assert.DoesNotContain("gian lận", sanitized.DominantLabel, StringComparison.OrdinalIgnoreCase);

            var summary = EmotionSessionSummary.Build(new List<EmotionMetricsPayload> { sanitized });
            Assert.True(summary.HasVoicePace);
            Assert.Equal(95, summary.VoicePaceScore);
            Assert.Equal(10, summary.TotalSamples);
            Assert.Equal("Tự tin & Chuyên nghiệp", summary.OverallLabel);
        }

        [Fact]
        public void MergeIntoSpeechMetricsJson_KeyboardOnlyDoesNotPolluteVoiceCount_AndSurvivesTranscriptEdit()
        {
            var wpmSvc = new SpeechWpmService(Options.Create(new VoiceWpmOptions()));
            var emSvc = new EmotionDeliveryService();

            var keyboardEmotion = new EmotionMetricsPayload
            {
                QuestionIndex = 1,
                EyeContactPct = 70,
                ConfidenceScore = 78,
                PositivityScore = 65,
                FramingPct = 85,
                DeliveryScore = 74,
                FaceVisiblePct = 92,
                TotalSamples = 6,
                VoiceIncluded = false,
                DominantLabel = "Khá tự tin"
            };

            string? kbMerged = emSvc.MergeIntoSpeechMetricsJson(null, keyboardEmotion, "Đây là câu trả lời gõ bàn phím");
            Assert.NotNull(kbMerged);

            var voiceSpeech = new SpeechWpmMetricsDto
            {
                Status = "ok",
                MeasurementMode = "estimated_timer",
                Language = "vi",
                WordCount = 30,
                TotalRecordingSeconds = 14,
                EffectiveSpeakingSeconds = 14,
                Wpm = 128.6
            };
            string voiceJson = JsonSerializer.Serialize(voiceSpeech, JsonOpts);
            var voiceEmotion = new EmotionMetricsPayload
            {
                QuestionIndex = 2,
                EyeContactPct = 88,
                ConfidenceScore = 86,
                PositivityScore = 78,
                FramingPct = 90,
                DeliveryScore = 87,
                FaceVisiblePct = 100,
                SpeakingSamples = 5,
                TotalSamples = 6,
                VoiceIncluded = true,
                Wpm = 129,
                DominantLabel = "Tự tin & Tự nhiên"
            };
            string? voiceMerged = emSvc.MergeIntoSpeechMetricsJson(voiceJson, voiceEmotion, "Đây là câu trả lời bằng giọng nói");

            // Khi người dùng sửa transcript, dữ liệu EmotionMetrics phải được bảo toàn nguyên vẹn
            string? afterEdit = wpmSvc.RecalculateForEditedTranscript("Đây là câu trả lời bằng giọng nói đã chỉnh sửa lại cho rõ nghĩa", voiceMerged);
            var parsedAfterEdit = wpmSvc.ParseStoredMetrics(afterEdit);
            Assert.NotNull(parsedAfterEdit?.EmotionMetrics);
            Assert.Equal(88, parsedAfterEdit!.EmotionMetrics!.EyeContactPct);

            var messages = new List<InterviewMessage>
            {
                new() { MessageID = 1, Role = "candidate", Content = "A1", SpeechMetricsJson = kbMerged, CreatedAt = DateTime.Now },
                new() { MessageID = 2, Role = "candidate", Content = "A2", SpeechMetricsJson = afterEdit, CreatedAt = DateTime.Now.AddMinutes(1) }
            };

            var wpmSummary = wpmSvc.AnalyzeSession(messages);
            Assert.Equal(1, wpmSummary.TotalVoiceAnswers);

            var emotionSummary = emSvc.BuildSessionSummary(messages);
            Assert.Equal(12, emotionSummary.TotalSamples);
            Assert.Equal(1, emotionSummary.VoiceQuestionsCount);
            Assert.Equal(2, emotionSummary.Timeline.Count);
        }

        [Fact]
        public void InterviewEmotionConfigService_PersistsToggleInRuntimeJson()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "smartcv_em_cfg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var cfg = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Interview:EnableEmotionTracking"] = "true"
                    })
                    .Build();

                var fakeEnv = new SimpleHostEnvironment(tempDir);
                var svc1 = new InterviewEmotionConfigService(cfg, fakeEnv);
                Assert.True(svc1.IsEmotionTrackingEnabled());

                svc1.SetEmotionTrackingEnabled(false);
                Assert.False(svc1.IsEmotionTrackingEnabled());

                // Đọc lại từ instance mới để xác nhận đã lưu xuống JSON runtime
                var svc2 = new InterviewEmotionConfigService(cfg, fakeEnv);
                Assert.False(svc2.IsEmotionTrackingEnabled());
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        private sealed class SimpleHostEnvironment : Microsoft.Extensions.Hosting.IHostEnvironment
        {
            public SimpleHostEnvironment(string contentRootPath)
            {
                ContentRootPath = contentRootPath;
                ContentRootFileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(contentRootPath);
            }
            public string EnvironmentName { get; set; } = "Development";
            public string ApplicationName { get; set; } = "DoAnCS.Tests";
            public string ContentRootPath { get; set; }
            public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
        }
    }
}
