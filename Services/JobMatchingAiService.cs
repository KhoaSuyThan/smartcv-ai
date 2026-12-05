using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    public class JobInputDto
    {
        [JsonPropertyName("job_id")]
        public string JobId { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("requirements")]
        public string Requirements { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;

        [JsonPropertyName("location")]
        public string Location { get; set; } = string.Empty;
    }

    public class CandidateJobMatchRequestDto
    {
        [JsonPropertyName("resume_id")]
        public int ResumeId { get; set; }

        [JsonPropertyName("cv_title")]
        public string CvTitle { get; set; } = string.Empty;

        [JsonPropertyName("cv_text")]
        public string CvText { get; set; } = string.Empty;

        [JsonPropertyName("cv_skills")]
        public List<string> CvSkills { get; set; } = new List<string>();

        [JsonPropertyName("cv_experience")]
        public string CvExperience { get; set; } = string.Empty;

        [JsonPropertyName("jobs")]
        public List<JobInputDto> Jobs { get; set; } = new List<JobInputDto>();
    }

    public class JobMatchResultDto
    {
        [JsonPropertyName("job_id")]
        public string JobId { get; set; } = string.Empty;

        [JsonPropertyName("match_score")]
        public int MatchScore { get; set; }

        [JsonPropertyName("match_level")]
        public string MatchLevel { get; set; } = string.Empty; // "Phù hợp cao" | "Phù hợp một phần" | "Liên quan thấp" | "Chưa đủ dữ liệu"

        [JsonPropertyName("semantic_similarity")]
        public double SemanticSimilarity { get; set; }

        [JsonPropertyName("evidence_score")]
        public double EvidenceScore { get; set; }

        [JsonPropertyName("matched_evidence")]
        public List<string> MatchedEvidence { get; set; } = new List<string>();

        [JsonPropertyName("missing_evidence")]
        public List<string> MissingEvidence { get; set; } = new List<string>();

        [JsonPropertyName("proven_in_projects")]
        public List<string> ProvenInProjects { get; set; } = new List<string>();

        [JsonPropertyName("explanation")]
        public string Explanation { get; set; } = string.Empty;
    }

    public class CandidateJobMatchResponseDto
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("algorithm_version")]
        public string AlgorithmVersion { get; set; } = string.Empty;

        [JsonPropertyName("model_name")]
        public string ModelName { get; set; } = string.Empty;

        [JsonPropertyName("resume_id")]
        public int ResumeId { get; set; }

        [JsonPropertyName("received_jobs_count")]
        public int ReceivedJobsCount { get; set; }

        [JsonPropertyName("processed_jobs_count")]
        public int ProcessedJobsCount { get; set; }

        [JsonPropertyName("is_truncated")]
        public bool IsTruncated { get; set; }

        [JsonPropertyName("latency_ms")]
        public double LatencyMs { get; set; }

        [JsonPropertyName("has_sufficient_data")]
        public bool HasSufficientData { get; set; }

        [JsonPropertyName("results")]
        public List<JobMatchResultDto> Results { get; set; } = new List<JobMatchResultDto>();
    }

    public interface IJobMatchingAiService
    {
        Task<CandidateJobMatchResponseDto?> MatchJobsAsync(CandidateMatchProfile profile, List<Job> jobs, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Service giao tiếp với FastAPI Python AI Service qua HTTP với timeout chặt chẽ và fallback an toàn
    /// </summary>
    public class JobMatchingAiService : IJobMatchingAiService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<JobMatchingAiService> _logger;

        public JobMatchingAiService(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<JobMatchingAiService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<CandidateJobMatchResponseDto?> MatchJobsAsync(
            CandidateMatchProfile profile, 
            List<Job> jobs, 
            CancellationToken cancellationToken = default)
        {
            if (profile == null || jobs == null || jobs.Count == 0)
            {
                return null;
            }

            // Giới hạn số lượng tin xử lý trong 1 batch (tối đa 20 tin)
            var batchJobs = jobs.Take(20).Select(j => new JobInputDto
            {
                JobId = j.JobID.ToString(),
                Title = j.Title ?? string.Empty,
                Requirements = StripHtml(j.Requirements),
                Description = StripHtml(j.Description),
                Location = j.Location ?? string.Empty
            }).ToList();

            var payload = new CandidateJobMatchRequestDto
            {
                ResumeId = profile.ResumeId,
                CvTitle = profile.Title,
                CvText = profile.CleanTextForEmbedding,
                CvSkills = profile.Skills ?? new List<string>(),
                CvExperience = !string.IsNullOrWhiteSpace(profile.ProjectEvidenceText) 
                    ? profile.ProjectEvidenceText 
                    : profile.ExperienceSummary,
                Jobs = batchJobs
            };

            var baseUrl = _configuration["AiMatchService:BaseUrl"] ?? _configuration["PythonAI:BaseUrl"] ?? "http://127.0.0.1:8000";
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(3.5); // Timeout 3.5s để không làm treo giao diện
            PythonAiAuthHelper.ApplyInternalApiKey(client, _configuration);

            try
            {
                var response = await client.PostAsJsonAsync($"{baseUrl.TrimEnd('/')}/api/match/candidate-jobs", payload, cancellationToken);
                
                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<CandidateJobMatchResponseDto>(cancellationToken: cancellationToken);
                    if (result != null)
                    {
                        _logger.LogInformation(
                            "[JobMatchingAiService] Khớp nối thành công {ProcessedCount}/{TotalCount} tin cho Resume #{ResumeId} trong {Latency}ms (Mô hình: {Model})",
                            result.ProcessedJobsCount, batchJobs.Count, profile.ResumeId, result.LatencyMs, result.ModelName);
                        return result;
                    }
                }
                else
                {
                    _logger.LogWarning("[JobMatchingAiService] AI Service trả về lỗi HTTP {StatusCode}", response.StatusCode);
                }
            }
            catch (TaskCanceledException)
            {
                _logger.LogWarning("[JobMatchingAiService] Timeout khi gọi FastAPI Python AI Service (>3.5s). Áp dụng fallback an toàn.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[JobMatchingAiService] Không thể kết nối AI Service ({Message}). Áp dụng fallback an toàn.", ex.Message);
            }

            return null;
        }

        private static string StripHtml(string? input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            return System.Text.RegularExpressions.Regex.Replace(input, "<[^>]*>", "").Replace("&nbsp;", " ").Trim();
        }
    }
}
