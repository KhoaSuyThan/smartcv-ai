using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    public class JobRankResponseDto
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("ranked_job_ids")]
        public List<string> RankedJobIds { get; set; } = new();

        [JsonPropertyName("indexed_count")]
        public int IndexedCount { get; set; }

        [JsonPropertyName("missing_count")]
        public int MissingCount { get; set; }

        [JsonPropertyName("total_indexed")]
        public int TotalIndexed { get; set; }

        [JsonPropertyName("latency_ms")]
        public double LatencyMs { get; set; }
    }

    public interface IJobVectorIndexService
    {
        bool IsWarmingUp { get; }
        bool IsWarmupCompleted { get; }
        Task<bool> SyncJobsBatchAsync(IEnumerable<Job> jobs, CancellationToken cancellationToken = default);
        Task<JobRankResponseDto?> RankJobIdsAsync(CandidateMatchProfile profile, List<int> candidateJobIds, CancellationToken cancellationToken = default);
        void MarkWarmupState(bool isWarmingUp, bool isCompleted);
    }

    /// <summary>
    /// Dịch vụ giao tiếp với chỉ mục vector tin tuyển dụng trên Python AiMatchService
    /// để xếp hạng toàn bộ kho việc làm (&lt; 50ms) mà không thay đổi Database.
    /// </summary>
    public class JobVectorIndexService : IJobVectorIndexService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;
        private readonly IMemoryCache _cache;
        private readonly ILogger<JobVectorIndexService> _logger;
        private volatile bool _isWarmingUp;
        private volatile bool _isWarmupCompleted;
        private long _indexVersion;

        public JobVectorIndexService(
            IHttpClientFactory httpClientFactory,
            IConfiguration config,
            IMemoryCache cache,
            ILogger<JobVectorIndexService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _config = config;
            _cache = cache;
            _logger = logger;
        }

        public bool IsWarmingUp => _isWarmingUp;
        public bool IsWarmupCompleted => _isWarmupCompleted;

        public void MarkWarmupState(bool isWarmingUp, bool isCompleted)
        {
            _isWarmingUp = isWarmingUp;
            _isWarmupCompleted = isCompleted;
            if (isCompleted)
            {
                Interlocked.Increment(ref _indexVersion);
            }
        }

        public async Task<bool> SyncJobsBatchAsync(IEnumerable<Job> jobs, CancellationToken cancellationToken = default)
        {
            var jobList = jobs?.ToList();
            if (jobList == null || jobList.Count == 0) return true;

            try
            {
                var baseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(25);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);

                var payload = new
                {
                    jobs = jobList.Select(j => new JobInputDto
                    {
                        JobId = j.JobID.ToString(),
                        Title = j.Title ?? string.Empty,
                        Requirements = j.Requirements ?? string.Empty,
                        Description = j.Description ?? string.Empty,
                        Location = j.Location ?? string.Empty
                    }).ToList()
                };

                var response = await client.PostAsJsonAsync($"{baseUrl}/api/jobs/index-sync", payload, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    Interlocked.Increment(ref _indexVersion);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "[JobVectorIndexService] Không thể đồng bộ lô {Count} tin sang AiMatchService.", jobList.Count);
                return false;
            }
        }

        private static string ComputeShortHash(string input)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input ?? string.Empty));
            return Convert.ToHexString(bytes.AsSpan(0, 8));
        }

        public async Task<JobRankResponseDto?> RankJobIdsAsync(
            CandidateMatchProfile profile,
            List<int> candidateJobIds,
            CancellationToken cancellationToken = default)
        {
            if (profile == null || !profile.HasSufficientData || candidateJobIds == null || candidateJobIds.Count == 0)
            {
                return null;
            }

            string cvExpForMatch = !string.IsNullOrWhiteSpace(profile.ProjectEvidenceText)
                ? profile.ProjectEvidenceText
                : (profile.ExperienceSummary ?? string.Empty);

            // Cache bảng xếp hạng toàn cục 3 phút theo (IndexVersion, ResumeId, CvFingerprint, FilterJobIdsHash)
            // -> chuyển trang 1 -> 2 -> 3... đạt 0ms ở Vòng 1 và giữ thứ tự điểm giảm dần nhất quán 100%
            long version = Interlocked.Read(ref _indexVersion);
            string cvFingerprint = ComputeShortHash($"{profile.Title}|{string.Join(",", profile.Skills)}|{profile.CleanTextForEmbedding}|{cvExpForMatch}");
            string idsFingerprint = ComputeShortHash(string.Join(",", candidateJobIds));
            string cacheKey = $"global_job_rank:v{version}:r{profile.ResumeId}:{cvFingerprint}:{idsFingerprint}";

            if (_cache.TryGetValue(cacheKey, out JobRankResponseDto? cached) && cached != null)
            {
                return cached;
            }

            try
            {
                var baseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
                var client = _httpClientFactory.CreateClient();
                // Timeout ngắn 2.5s để không bao giờ giữ chân người dùng trên /Home/Jobs
                client.Timeout = TimeSpan.FromMilliseconds(2500);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);

                var payload = new
                {
                    resume_id = profile.ResumeId,
                    cv_title = profile.Title ?? string.Empty,
                    cv_text = profile.CleanTextForEmbedding ?? string.Empty,
                    cv_skills = profile.Skills ?? new List<string>(),
                    cv_experience = cvExpForMatch,
                    candidate_job_ids = candidateJobIds.Select(id => id.ToString()).ToList()
                };

                var response = await client.PostAsJsonAsync($"{baseUrl}/api/match/rank-job-ids", payload, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                var result = await response.Content.ReadFromJsonAsync<JobRankResponseDto>(cancellationToken: cancellationToken);
                if (result != null && result.Success && result.IndexedCount > 0 && result.IndexedCount * 2 >= candidateJobIds.Count)
                {
                    _cache.Set(cacheKey, result, TimeSpan.FromMinutes(3));
                }
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "[JobVectorIndexService] Xếp hạng toàn cục tạm thời không khả dụng.");
                return null;
            }
        }
    }

    /// <summary>
    /// BackgroundService tự động đồng bộ vector toàn bộ tin tuyển dụng đang hoạt động (Status == 1)
    /// theo từng lô nhỏ 20 tin ngay sau khi ứng dụng khởi động, không gây đỉnh RAM trên VPS nhỏ.
    /// </summary>
    public class JobVectorIndexWarmupService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IJobVectorIndexService _indexService;
        private readonly ILogger<JobVectorIndexWarmupService> _logger;

        public JobVectorIndexWarmupService(
            IServiceScopeFactory scopeFactory,
            IJobVectorIndexService indexService,
            ILogger<JobVectorIndexWarmupService> logger)
        {
            _scopeFactory = scopeFactory;
            _indexService = indexService;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Chờ vài giây để web & Python AiMatchService khởi động ổn định
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

            const int maxAttempts = 5;
            for (int attempt = 1; attempt <= maxAttempts && !stoppingToken.IsCancellationRequested; attempt++)
            {
                _indexService.MarkWarmupState(isWarmingUp: true, isCompleted: false);
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    var activeJobs = await db.Jobs
                        .AsNoTracking()
                        .Where(j => j.Status == 1)
                        .OrderByDescending(j => j.CreatedAt)
                        .Select(j => new Job
                        {
                            JobID = j.JobID,
                            Title = j.Title,
                            Requirements = j.Requirements,
                            Description = j.Description,
                            Location = j.Location
                        })
                        .ToListAsync(stoppingToken);

                    if (activeJobs.Count == 0)
                    {
                        _indexService.MarkWarmupState(isWarmingUp: false, isCompleted: true);
                        return;
                    }

                    bool allOk = true;
                    const int batchSize = 20;
                    for (int i = 0; i < activeJobs.Count; i += batchSize)
                    {
                        stoppingToken.ThrowIfCancellationRequested();
                        var batch = activeJobs.Skip(i).Take(batchSize);
                        var ok = await _indexService.SyncJobsBatchAsync(batch, stoppingToken);
                        if (!ok)
                        {
                            allOk = false;
                            break;
                        }
                        // Nghỉ ngắn 50ms giữa các lô để không chiếm dụng CPU của request người dùng
                        await Task.Delay(50, stoppingToken);
                    }

                    if (allOk)
                    {
                        _indexService.MarkWarmupState(isWarmingUp: false, isCompleted: true);
                        _logger.LogInformation("[JobVectorIndexWarmupService] Đã đồng bộ xong chỉ mục vector cho {Count} tin tuyển dụng.", activeJobs.Count);
                        return;
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "[JobVectorIndexWarmupService] Lần thử {Attempt} chưa thể đồng bộ chỉ mục.", attempt);
                }

                _indexService.MarkWarmupState(isWarmingUp: false, isCompleted: false);
                // Nếu AiMatchService chưa bật lúc web mới lên, thử lại sau 15 giây
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
        }
    }
}
