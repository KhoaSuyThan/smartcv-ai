using System;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace DoAnCS.Services
{
    public sealed class InterviewConfigUpdateRequest
    {
        public int QuizQuestionCount { get; set; } = 10;
        public int QuizMaxQuestionCount { get; set; } = 30;
        public decimal QuizMinutesPerQuestion { get; set; } = 1.0m;

        public int CodeQuestionCount { get; set; } = 3;
        public int CodeMaxQuestionCount { get; set; } = 10;
        public decimal CodeMinutesPerQuestion { get; set; } = 5.0m;

        public int CaseQuestionCount { get; set; } = 2;
        public int CaseMaxQuestionCount { get; set; } = 5;
        public decimal CaseMinutesPerQuestion { get; set; } = 5.0m;

        public int StarQuestionCount { get; set; } = 3;
        public int StarMaxQuestionCount { get; set; } = 6;
        public decimal StarMinutesPerQuestion { get; set; } = 4.0m;

        public int PassThresholdPercent { get; set; } = 70;
        public int MaxRetriesPerRun { get; set; } = 1;
        public int DailySessionLimit { get; set; } = 3;
        public int LevelPromoteThreshold { get; set; } = 70;
        public int LevelDemoteThreshold { get; set; } = 55;
        public int LevelStreakRequired { get; set; } = 2;
        public bool RequireMultiRound { get; set; } = false;
        public bool EnableEmotionTracking { get; set; } = true;
        public int EnterpriseMaxOutCount { get; set; } = 3;
        public int EnterpriseMaxOutSeconds { get; set; } = 30;
    }

    public interface IInterviewConfigService
    {
        Task<InterviewConfig> GetAsync(CancellationToken ct = default);
        Task<InterviewConfig> SaveAsync(InterviewConfigUpdateRequest req, int? adminUserId, CancellationToken ct = default);
        Task<(byte MaxOutCount, int MaxOutSeconds)> GetEnterpriseProctorPolicyAsync(CancellationToken ct = default);
        void InvalidateCache();
    }

    /// <summary>
    /// Quản lý cấu hình phòng luyện phỏng vấn động (`InterviewConfigs`, Id = 1) với RAM cache 60s.
    /// Xóa cache tức thì khi Admin lưu và đồng bộ hai chiều công tắc Webcam FACS với IInterviewEmotionConfigService.
    /// </summary>
    public sealed class InterviewConfigService : IInterviewConfigService
    {
        private const string CacheKey = "scv_interview_config_v1";

        private readonly AppDbContext _db;
        private readonly IMemoryCache _cache;
        private readonly IInterviewEmotionConfigService _emotionConfigService;

        public InterviewConfigService(
            AppDbContext db,
            IMemoryCache cache,
            IInterviewEmotionConfigService emotionConfigService)
        {
            _db = db;
            _cache = cache;
            _emotionConfigService = emotionConfigService;
        }

        public async Task<InterviewConfig> GetAsync(CancellationToken ct = default)
        {
            if (_cache.TryGetValue(CacheKey, out InterviewConfig? cached) && cached != null)
            {
                return cached;
            }

            InterviewConfig? row = null;
            try
            {
                row = await _db.InterviewConfigs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1, ct);
            }
            catch
            {
                // Fallback mặc định an toàn nếu CSDL chưa kịp đồng bộ bảng InterviewConfigs
            }

            if (row == null)
            {
                row = new InterviewConfig
                {
                    Id = 1,
                    EnableEmotionTracking = _emotionConfigService.IsEmotionTrackingEnabled()
                };
            }

            _cache.Set(CacheKey, row, TimeSpan.FromSeconds(60));
            return row;
        }

        public async Task<InterviewConfig> SaveAsync(InterviewConfigUpdateRequest req, int? adminUserId, CancellationToken ct = default)
        {
            var row = await _db.InterviewConfigs.FirstOrDefaultAsync(x => x.Id == 1, ct);
            if (row == null)
            {
                row = new InterviewConfig { Id = 1 };
                _db.InterviewConfigs.Add(row);
            }

            // Clamp an toàn từng phần thi và tự tính tổng thời lượng gợi ý
            row.QuizMaxQuestionCount = Math.Clamp(req.QuizMaxQuestionCount, 1, 50);
            row.QuizQuestionCount = Math.Clamp(req.QuizQuestionCount, 0, row.QuizMaxQuestionCount);
            row.QuizMinutesPerQuestion = Math.Clamp(Math.Round(req.QuizMinutesPerQuestion, 1), 0.5m, 10.0m);
            row.QuizDurationMinutes = row.QuizQuestionCount > 0
                ? (int)Math.Ceiling(row.QuizQuestionCount * row.QuizMinutesPerQuestion)
                : 0;

            row.CodeMaxQuestionCount = Math.Clamp(req.CodeMaxQuestionCount, 1, 30);
            row.CodeQuestionCount = Math.Clamp(req.CodeQuestionCount, 0, row.CodeMaxQuestionCount);
            row.CodeMinutesPerQuestion = Math.Clamp(Math.Round(req.CodeMinutesPerQuestion, 1), 1.0m, 30.0m);
            row.CodeDurationMinutes = row.CodeQuestionCount > 0
                ? (int)Math.Ceiling(row.CodeQuestionCount * row.CodeMinutesPerQuestion)
                : 0;

            row.CaseMaxQuestionCount = Math.Clamp(req.CaseMaxQuestionCount, 1, 30);
            row.CaseQuestionCount = Math.Clamp(req.CaseQuestionCount, 0, row.CaseMaxQuestionCount);
            row.CaseMinutesPerQuestion = Math.Clamp(Math.Round(req.CaseMinutesPerQuestion, 1), 1.0m, 30.0m);
            row.CaseDurationMinutes = row.CaseQuestionCount > 0
                ? (int)Math.Ceiling(row.CaseQuestionCount * row.CaseMinutesPerQuestion)
                : 0;

            row.StarMaxQuestionCount = Math.Clamp(req.StarMaxQuestionCount, 1, 15);
            row.StarQuestionCount = Math.Clamp(req.StarQuestionCount, 1, row.StarMaxQuestionCount);
            row.StarMinutesPerQuestion = Math.Clamp(Math.Round(req.StarMinutesPerQuestion, 1), 1.0m, 15.0m);
            row.StarDurationMinutes = (int)Math.Ceiling(row.StarQuestionCount * row.StarMinutesPerQuestion);

            // Luật phiên & adaptive level
            row.PassThresholdPercent = Math.Clamp(req.PassThresholdPercent, 30, 100);
            row.MaxRetriesPerRun = Math.Clamp(req.MaxRetriesPerRun, 0, 5);
            row.DailySessionLimit = Math.Clamp(req.DailySessionLimit, 1, 20);
            row.LevelPromoteThreshold = Math.Clamp(req.LevelPromoteThreshold, 50, 95);
            row.LevelDemoteThreshold = Math.Clamp(req.LevelDemoteThreshold, 20, Math.Min(65, row.LevelPromoteThreshold - 1));
            row.LevelStreakRequired = Math.Clamp(req.LevelStreakRequired, 1, 5);
            row.RequireMultiRound = req.RequireMultiRound;
            row.EnableEmotionTracking = req.EnableEmotionTracking;
            row.EnterpriseMaxOutCount = Math.Clamp(req.EnterpriseMaxOutCount, 1, 10);
            row.EnterpriseMaxOutSeconds = Math.Clamp(req.EnterpriseMaxOutSeconds, 10, 120);
            row.UpdatedBy = adminUserId;
            row.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);

            // Đồng bộ 2 chiều với công tắc EmotionTracking (SMARTCV-83) và xóa cache RAM tức thì
            _emotionConfigService.SetEmotionTrackingEnabled(row.EnableEmotionTracking);
            _cache.Remove(CacheKey);
            _cache.Set(CacheKey, row, TimeSpan.FromSeconds(60));
            return row;
        }

        public async Task<(byte MaxOutCount, int MaxOutSeconds)> GetEnterpriseProctorPolicyAsync(CancellationToken ct = default)
        {
            var cfg = await GetAsync(ct);
            byte maxOut = (byte)Math.Clamp(cfg.EnterpriseMaxOutCount > 0 ? cfg.EnterpriseMaxOutCount : 3, 1, 10);
            int maxSec = Math.Clamp(cfg.EnterpriseMaxOutSeconds >= 10 ? cfg.EnterpriseMaxOutSeconds : 30, 10, 120);
            return (maxOut, maxSec);
        }

        public void InvalidateCache() => _cache.Remove(CacheKey);
    }
}
