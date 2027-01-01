using System.Net;
using System.Security.Claims;
using DoAnCS.Controllers;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Kiểm thử tự động cho Gói B (SMARTCV-73 & SMARTCV-74):
/// - Chống IDOR giữa 2 tài khoản
/// - Chấm nhanh ATS & So khớp việc làm không trừ quota ngày (0 token LLM)
/// - Chấm chuyên sâu ATS kiểm tra quota ngày, ẩn danh PII và hậu kiểm Grounding
/// </summary>
public class CanvasStudioAiMatchTests
{
    private sealed class TrackingQuotaService : IAiQuotaService
    {
        public bool AllowNext { get; set; } = true;
        public int CheckCount { get; private set; }
        public int RecordCount { get; private set; }
        public string? LastRequestType { get; private set; }

        public Task<AiQuotaCheckResult> CheckQuotaAsync(int userId, ClaimsPrincipal? user = null)
        {
            CheckCount++;
            return Task.FromResult(new AiQuotaCheckResult
            {
                Allowed = AllowNext,
                IsPro = false,
                DailyLimit = 10,
                UsedToday = AllowNext ? 1 : 10,
                Message = AllowNext ? null : "Đã đạt hạn mức gọi AI hôm nay."
            });
        }

        public Task RecordUsageAsync(int userId, string requestType, string inputText, string outputText, int usedTokens, string apiProvider)
        {
            RecordCount++;
            LastRequestType = requestType;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeVectorIndexService : IJobVectorIndexService
    {
        private readonly List<string> _rankedIds;
        public FakeVectorIndexService(params int[] rankedIds) => _rankedIds = rankedIds.Select(i => i.ToString()).ToList();

        public bool IsWarmingUp => false;
        public bool IsWarmupCompleted => true;
        public void MarkWarmupState(bool isWarmingUp, bool isCompleted) { }
        public Task<bool> SyncJobsBatchAsync(IEnumerable<Job> jobs, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<JobRankResponseDto?> RankJobIdsAsync(CandidateMatchProfile profile, List<int> candidateJobIds, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<JobRankResponseDto?>(new JobRankResponseDto
            {
                Success = true,
                RankedJobIds = _rankedIds,
                IndexedCount = _rankedIds.Count,
                TotalIndexed = _rankedIds.Count,
                LatencyMs = 8.5
            });
        }
    }

    private sealed class FakeJobMatchingAiService : IJobMatchingAiService
    {
        public Task<CandidateJobMatchResponseDto?> MatchJobsAsync(CandidateMatchProfile profile, List<Job> jobs, CancellationToken cancellationToken = default)
        {
            var results = jobs.Select((j, idx) => new JobMatchResultDto
            {
                JobId = j.JobID.ToString(),
                MatchScore = 88 - idx * 10,
                MatchLevel = idx == 0 ? "Phù hợp cao" : "Phù hợp một phần",
                SemanticSimilarity = 0.84,
                EvidenceScore = 0.78,
                MatchedEvidence = new List<string> { "ASP.NET Core", "SQL Server" },
                MissingEvidence = new List<string> { "Docker" },
                ProvenInProjects = new List<string> { "ASP.NET Core" },
                Explanation = "Kỹ năng khớp tốt với yêu cầu vị trí."
            }).ToList();

            return Task.FromResult<CandidateJobMatchResponseDto?>(new CandidateJobMatchResponseDto
            {
                Success = true,
                ResumeId = profile.ResumeId,
                ReceivedJobsCount = jobs.Count,
                ProcessedJobsCount = jobs.Count,
                HasSufficientData = true,
                LatencyMs = 32.0,
                Results = results
            });
        }
    }

    private sealed class MockDeepAtsOllamaService : IOllamaService
    {
        public string RawJsonToReturn { get; set; } = string.Empty;
        public string? LastPrompt { get; private set; }

        public Task<bool> IsAvailableAsync() => Task.FromResult(true);
        public Task<string?> GetActiveModelAsync() => Task.FromResult<string?>("smartcv-ats-3b");
        public Task<List<string>> GetInstalledModelsAsync() => Task.FromResult(new List<string> { "smartcv-ats-3b" });
        public Task<List<string>> GetLoadedModelsAsync() => Task.FromResult(new List<string> { "smartcv-ats-3b" });
        public Task<string> GenerateJsonAsync(string prompt, string? systemInstruction = null, double temperature = 0.15, int timeoutSeconds = 45)
            => Task.FromResult(RawJsonToReturn);

        public Task<OllamaGenerationResult> GenerateJsonWithPreferredModelAsync(
            IEnumerable<string> preferredModels,
            string prompt,
            string? systemInstruction = null,
            double temperature = 0.1,
            int timeoutSeconds = 90)
        {
            LastPrompt = prompt;
            return Task.FromResult(new OllamaGenerationResult
            {
                RawResponse = RawJsonToReturn,
                ModelUsed = "smartcv-ats-3b",
                LatencyMs = 950
            });
        }

        public Task<string> GenerateTextAsync(string prompt, string? systemInstruction = null, double temperature = 0.7, int timeoutSeconds = 45)
            => Task.FromResult("ok");

        public Task<string> GenerateCoverLetterAsync(string resumeContext, string jobDescription, string tone, string? targetJobTitle = null, string? companyName = null, string? candidateName = null, string? recipientName = null)
            => Task.FromResult("ok");

        public Task PreloadModelAsync(string keepAlive = "5m", string? preferredModel = null) => Task.CompletedTask;
        public Task UnloadModelAsync() => Task.CompletedTask;
    }

    [Fact]
    public async Task CanvasStudioAiMatch_UserA_CannotScanOrMatchUserBResume()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Users.AddRange(
            new User { UserID = 1, FullName = "User A", Email = "a@test.com", PasswordHash = "h", Role = "User" },
            new User { UserID = 2, FullName = "User B", Email = "b@test.com", PasswordHash = "h", Role = "User" }
        );
        db.Resumes.Add(new Resume { ResumeID = 99, UserID = 2, Title = "CV Riêng Tư B", EditorType = "canvas" });
        await db.SaveChangesAsync();

        var quota = new TrackingQuotaService();
        var controller = new CanvasStudioAiMatchController(
            db,
            TestHelpers.CreateConfiguration(),
            new StubHttpClientFactory(),
            new FakeJobMatchingAiService(),
            new FakeVectorIndexService(),
            new AtsGroundingService(),
            new StubOllamaService(),
            new StubAiService(),
            quota,
            new ResumeDataExtractor());
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        var fastRes = await controller.ScanAtsFast(99, new StudioAtsScanRequest { CustomJdText = "Yêu cầu ASP.NET Core và SQL Server tối thiểu 1 năm" });
        var deepRes = await controller.ScanAtsDeep(99, new StudioAtsScanRequest { CustomJdText = "Yêu cầu ASP.NET Core và SQL Server tối thiểu 1 năm" });
        var matchRes = await controller.MatchStudioJobs(99, new StudioJobMatchRequest { LiveCvText = "Kỹ sư .NET có kinh nghiệm ASP.NET Core SQL Server" });

        Assert.Equal(403, Assert.IsType<ObjectResult>(fastRes).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(deepRes).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(matchRes).StatusCode);
        Assert.Equal(0, quota.CheckCount);
    }

    [Fact]
    public async Task GetActiveJobs_FiltersByStatusAndKeyword()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        var comp = new Company { CompanyID = 10, Name = "FPT Software", Description = "IT" };
        db.Companies.Add(comp);
        db.Jobs.AddRange(
            new Job { JobID = 101, RecruiterID = 2, CompanyID = 10, Company = comp, Title = "Backend .NET Developer", Description = new string('A', 220), Requirements = "C#, ASP.NET Core", Salary = "15M", Deadline = DateTime.Now.AddDays(30), Location = "TP.HCM", Status = 1 },
            new Job { JobID = 102, RecruiterID = 2, CompanyID = 10, Company = comp, Title = "Closed Job", Description = "Closed", Requirements = "None", Salary = "10M", Deadline = DateTime.Now.AddDays(30), Location = "Hà Nội", Status = 0 }
        );
        await db.SaveChangesAsync();

        var controller = new CanvasStudioAiMatchController(
            db,
            TestHelpers.CreateConfiguration(),
            new StubHttpClientFactory(),
            new FakeJobMatchingAiService(),
            new FakeVectorIndexService(),
            new AtsGroundingService(),
            new StubOllamaService(),
            new StubAiService(),
            new TrackingQuotaService());
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        var ok = Assert.IsType<OkObjectResult>(await controller.GetActiveJobs("Backend", 50));
        var json = JObject.Parse(JsonConvert.SerializeObject(ok.Value));
        Assert.True(json["success"]!.Value<bool>());
        Assert.Equal(1, json["total"]!.Value<int>());
        Assert.Equal("/Home/Details/101", json["jobs"]![0]!["detailUrl"]!.Value<string>());
    }

    [Fact]
    public async Task FastAtsAndJobMatch_DoNotDeductQuota_AndReturnExpectedScores()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        var comp = new Company { CompanyID = 11, Name = "VNG Cloud", Description = "Tech" };
        db.Companies.Add(comp);
        db.Resumes.Add(new Resume { ResumeID = 50, UserID = 1, Title = "CV Backend", JobTitle = "Backend Developer", EditorType = "canvas" });
        db.Jobs.Add(new Job { JobID = 201, RecruiterID = 2, CompanyID = 11, Company = comp, Title = "Backend .NET Engineer", Description = new string('B', 250), Requirements = "ASP.NET Core, SQL Server, Docker", Salary = "20M", Deadline = DateTime.Now.AddDays(30), Location = "TP.HCM", Status = 1 });
        await db.SaveChangesAsync();

        var httpHandler = new StubHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/api/ats/evaluate"))
            {
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """
                {
                  "success": true,
                  "latency_ms": 18.4,
                  "ats_score": 82.5,
                  "semantic_score": 79.2,
                  "matched_skills": ["ASP.NET Core", "SQL Server"],
                  "missing_skills": ["Docker"],
                  "proven_skills": ["ASP.NET Core"],
                  "unverified_skills": ["SQL Server"],
                  "knockout_passed": true,
                  "strengths": "Kinh nghiệm tốt với .NET",
                  "suggestions": "Bổ sung dự án triển khai Docker",
                  "summary": "Khớp tốt với vị trí Backend .NET",
                  "recommendation": "strong_match"
                }
                """));
            }
            return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.NotFound, "{}"));
        });

        var quota = new TrackingQuotaService();
        var controller = new CanvasStudioAiMatchController(
            db,
            TestHelpers.CreateConfiguration(),
            new StubHttpClientFactory(httpHandler),
            new FakeJobMatchingAiService(),
            new FakeVectorIndexService(201),
            new AtsGroundingService(),
            new StubOllamaService(),
            new StubAiService(),
            quota,
            new ResumeDataExtractor());
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        var fastResult = Assert.IsType<OkObjectResult>(await controller.ScanAtsFast(50, new StudioAtsScanRequest
        {
            JobId = 201,
            LiveCvText = "Phát triển API hệ thống tuyển dụng bằng ASP.NET Core và SQL Server với 5000 người dùng."
        }));
        var fastJson = JObject.Parse(JsonConvert.SerializeObject(fastResult.Value));
        Assert.Equal(82.5, fastJson["atsScore"]!.Value<double>());
        Assert.Equal("ASP.NET Core", fastJson["provenSkills"]![0]!.Value<string>());

        var matchResult = Assert.IsType<OkObjectResult>(await controller.MatchStudioJobs(50, new StudioJobMatchRequest
        {
            LiveCvText = "Phát triển API hệ thống tuyển dụng bằng ASP.NET Core và SQL Server với 5000 người dùng.",
            TopK = 10
        }));
        var matchJson = JObject.Parse(JsonConvert.SerializeObject(matchResult.Value));
        Assert.True(matchJson["isGlobalRanked"]!.Value<bool>());
        Assert.Equal(88, matchJson["jobs"]![0]!["score"]!.Value<int>());
        Assert.Equal("/Home/Details/201", matchJson["jobs"]![0]!["detailUrl"]!.Value<string>());

        // Khẳng định cả 2 endpoint ONNX đều không trừ quota LLM
        Assert.Equal(0, quota.CheckCount);
        Assert.Equal(0, quota.RecordCount);
    }

    [Fact]
    public async Task DeepAtsScan_ChecksQuota_RedactsPii_AndVerifiesGrounding()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Resumes.Add(new Resume { ResumeID = 55, UserID = 1, Title = "CV Fullstack", EditorType = "canvas" });
        await db.SaveChangesAsync();

        var ollama = new MockDeepAtsOllamaService
        {
            RawJsonToReturn = """
            {
              "sub_scores": {
                "hard_skills_40": 32,
                "experience_projects_30": 24,
                "role_seniority_fit_20": 16,
                "presentation_evidence_10": 8
              },
              "match_score": 80,
              "matched_skills": [
                {"skill": "ASP.NET Core", "evidence_quote": "Xây dựng REST API bằng ASP.NET Core và SQL Server"},
                {"skill": "Kubernetes", "evidence_quote": "Triển khai cluster Kubernetes trên AWS"}
              ],
              "missing_skills": ["Docker"],
              "strengths": ["Có dự án thực tế ASP.NET Core"],
              "gaps_and_suggestions": ["Bổ sung kinh nghiệm đóng gói Docker"],
              "recommendation": "Strong Fit"
            }
            """
        };

        var quota = new TrackingQuotaService { AllowNext = true };
        var controller = new CanvasStudioAiMatchController(
            db,
            TestHelpers.CreateConfiguration(),
            new StubHttpClientFactory(),
            new FakeJobMatchingAiService(),
            new FakeVectorIndexService(),
            new AtsGroundingService(),
            ollama,
            new StubAiService(),
            quota);
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        var deepRes = Assert.IsType<OkObjectResult>(await controller.ScanAtsDeep(55, new StudioAtsScanRequest
        {
            CustomJdTitle = "Backend .NET Developer",
            CustomJdText = "Tuyển kỹ sư Backend thành thạo ASP.NET Core, SQL Server và Docker.",
            LiveCvText = "Liên hệ: secret@example.com | 0912345678. Dự án SmartCV: Xây dựng REST API bằng ASP.NET Core và SQL Server."
        }));

        var json = JObject.Parse(JsonConvert.SerializeObject(deepRes.Value));
        Assert.Equal(80, json["overallScore"]!.Value<int>());
        Assert.Equal(1, quota.CheckCount);
        Assert.Equal(1, quota.RecordCount);
        Assert.Equal("canvas_studio_ats_deep", quota.LastRequestType);

        // Xác nhận PII đã bị che trước khi gửi prompt sang LLM
        Assert.DoesNotContain("secret@example.com", ollama.LastPrompt!);
        Assert.DoesNotContain("0912345678", ollama.LastPrompt!);

        // Xác nhận AtsGroundingService phân biệt đúng skill khớp nguyên văn (ASP.NET Core) vs ảo giác (Kubernetes)
        Assert.True(json["matchedSkills"]![0]!["isFullyGrounded"]!.Value<bool>());
        Assert.False(json["matchedSkills"]![1]!["isFullyGrounded"]!.Value<bool>());
        Assert.Equal(1, json["groundingSummary"]!["hallucinatedClaims"]!.Value<int>());

        // Kiểm tra trả 429 khi hết hạn mức ngày
        quota.AllowNext = false;
        var limitedRes = await controller.ScanAtsDeep(55, new StudioAtsScanRequest
        {
            CustomJdText = "Tuyển kỹ sư Backend thành thạo ASP.NET Core, SQL Server và Docker.",
            LiveCvText = "Xây dựng REST API bằng ASP.NET Core và SQL Server cho hệ thống doanh nghiệp."
        });
        Assert.Equal(429, Assert.IsType<ObjectResult>(limitedRes).StatusCode);
    }
}
