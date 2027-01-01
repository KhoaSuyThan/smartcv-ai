using System.Net;
using System.Security.Claims;
using DoAnCS.Controllers;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Bộ kiểm thử tự động cho Gói D (SMARTCV-77 &amp; SMARTCV-78):
/// - Phân tích URL GitHub/GitLab &amp; lọc reserved paths
/// - Chấm điểm độ tiêu biểu repo (ưu tiên CV/Pinned, hạ điểm bài tập môn học) &amp; tổng hợp trọng số Top 3–5
/// - Chống IDOR trên cả API Student (Studio) lẫn API Recruiter (/Jobs/Candidates)
/// - Miễn phí quota với rule_basic; trừ quota + ghi AILogs và trả 429 khi vượt hạn mức với ai_deep
/// </summary>
public class GitEvaluationTests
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
                Message = AllowNext ? null : "Đã hết hạn mức AI hôm nay."
            });
        }

        public Task RecordUsageAsync(int userId, string requestType, string inputText, string outputText, int usedTokens, string apiProvider)
        {
            RecordCount++;
            LastRequestType = requestType;
            return Task.CompletedTask;
        }
    }

    private sealed class StubGitEvalAiService : IAIService
    {
        public Task<AiModelSelection> GetActiveModelSelectionAsync(bool isPro = false)
            => Task.FromResult(new AiModelSelection(AiProviderCatalog.Ollama, "qwen2.5:3b"));

        public Task<bool> IsCloudFallbackEnabledAsync() => Task.FromResult(true);
        public Task<string> GenerateContent(string prompt, bool isPro = false, string? systemInstruction = null, double? temperature = null, bool responseJson = false)
            => Task.FromResult("{}");

        public Task<AiGenerationMetadataResult> GenerateContentWithMetadataAsync(
            string prompt,
            bool isPro = false,
            string? systemInstruction = null,
            double? temperature = null,
            bool responseJson = false,
            bool preferGroqFallback = false,
            bool? allowCloudFallbackOverride = null)
        {
            return Task.FromResult(new AiGenerationMetadataResult
            {
                IsError = false,
                Provider = "Ollama",
                ModelId = "qwen2.5:3b",
                ProviderLabel = "Ollama Local (qwen2.5:3b)",
                LatencyMs = 420,
                Content = """
                {
                  "executiveSummary": "Kho mã nguồn có cấu trúc phân tầng rõ ràng và lịch sử commit đều đặn.",
                  "cvConsistencyVerdict": "Phù hợp tốt với kỹ năng Backend .NET nêu trong CV.",
                  "strengths": ["Có Docker & CI", "Commit chuẩn Conventional"],
                  "risks": ["Cần bổ sung thêm unit test"],
                  "interviewQuestions": [
                    {"question": "Bạn thiết kế tầng Service như thế nào?", "reason": "Kiểm chứng kiến trúc"},
                    {"question": "Cách xử lý migration SQL Server?", "reason": "Kiểm chứng DB"},
                    {"question": "Bạn đã viết test cho luồng nào?", "reason": "Kiểm chứng chất lượng"}
                  ]
                }
                """
            });
        }

        public Task<SpeechTranscriptionResult> TranscribeAudioWithGroqAsync(Stream audioStream, string fileName, string language = "vi", string? prompt = null, CancellationToken cancellationToken = default)
            => Task.FromResult(new SpeechTranscriptionResult { Success = true });

        public Task<float[]> GenerateEmbeddingAsync(string text) => Task.FromResult(Array.Empty<float>());
        public Task<List<float[]>> GenerateEmbeddingsAsync(List<string> texts) => Task.FromResult(new List<float[]>());
    }

    [Fact]
    public void UrlParser_ExtractsAndValidatesGitHubAndGitLabTargets()
    {
        Assert.True(GitEvaluationService.TryParseGitTarget("https://github.com/octocat/smartcv.git", out string host, out string owner, out string? repo));
        Assert.Equal("github.com", host);
        Assert.Equal("octocat", owner);
        Assert.Equal("smartcv", repo);

        Assert.True(GitEvaluationService.TryParseGitTarget("gitlab.com/teamdev/api-core", out string glHost, out string glOwner, out string? glRepo));
        Assert.Equal("gitlab.com", glHost);
        Assert.Equal("teamdev", glOwner);
        Assert.Equal("api-core", glRepo);

        // Chặn reserved paths của GitHub
        Assert.False(GitEvaluationService.TryParseGitTarget("https://github.com/explore", out _, out _, out _));

        var extracted = GitEvaluationService.ExtractGitUrlsFromText(
            "Xem GitHub tại github.com/sinhvienit và repo https://github.com/sinhvienit/smartcv-ai.git hoặc https://github.com/settings");
        Assert.Equal(2, extracted.Count);
        Assert.Equal("https://github.com/sinhvienit/smartcv-ai", extracted[0]); // Ưu tiên link repo trước profile
        Assert.Equal("https://github.com/sinhvienit", extracted[1]);
    }

    [Fact]
    public void RepoImportanceAndProfileWeighting_PrioritizesRealProjectsOverHomework()
    {
        var now = DateTime.UtcNow;
        int cvRepoScore = GitEvaluationService.ComputeRepoImportanceScore(
            "smartcv-ai", "C#", "SmartCV ASP.NET Core", new[] { "dotnet" }, 1500, 3, 1, true, true, now.AddDays(-5), ".NET C# Backend", isListedInCv: true);
        int realProjectScore = GitEvaluationService.ComputeRepoImportanceScore(
            "ecommerce-api", "C#", "REST API ASP.NET Core", new[] { "dotnet" }, 1200, 2, 0, false, true, now.AddDays(-10), ".NET C# Backend", isListedInCv: false, isPinned: true);
        int homeworkScore = GitEvaluationService.ComputeRepoImportanceScore(
            "baitap-buoi3", "HTML", "", null, 80, 0, 0, false, false, now.AddDays(-10), ".NET C# Backend", isListedInCv: false, isPinned: false);

        Assert.Equal(100, cvRepoScore);
        Assert.True(realProjectScore > homeworkScore + 30);

        int weighted = GitEvaluationService.ComputeWeightedProfileScore(new[] { 90, 80, 70 });
        Assert.Equal(82, weighted); // (90*0.40 + 80*0.25 + 70*0.20) / 0.85 = 82.35 -> 82
    }

    [Fact]
    public async Task GitEvaluationController_BlocksCrossUserAndCrossCompanyIdor()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        var compA = new Company { CompanyID = 10, Name = "Company A", Description = "A" };
        var compB = new Company { CompanyID = 20, Name = "Company B", Description = "B" };
        db.Companies.AddRange(compA, compB);
        db.Users.AddRange(
            new User { UserID = 1, FullName = "Student A", Email = "sa@test.com", PasswordHash = "h", Role = "User" },
            new User { UserID = 2, FullName = "Student B", Email = "sb@test.com", PasswordHash = "h", Role = "User" },
            new User { UserID = 3, FullName = "Recruiter A", Email = "ra@test.com", PasswordHash = "h", Role = "Recruiter", CompanyID = 10 }
        );
        db.Resumes.Add(new Resume { ResumeID = 70, UserID = 2, Title = "CV Student B", EditorType = "canvas" });
        db.Jobs.Add(new Job { JobID = 301, RecruiterID = 9, CompanyID = 20, Company = compB, Title = "Dev B", Description = "Desc", Requirements = "Req", Salary = "15M", Deadline = DateTime.Now.AddDays(10), Location = "HCM", Status = 1 });
        db.Applications.Add(new Application { ApplicationID = 401, JobID = 301, ResumeID = 70, Status = "Pending" });
        await db.SaveChangesAsync();

        var quota = new TrackingQuotaService();
        var svc = new GitEvaluationService(
            db, new StubHttpClientFactory(), TestHelpers.CreateConfiguration(),
            new PassthroughEncryptionService(), new StubGitEvalAiService(), quota,
            new FakeWebHostEnvironment(), NullLogger<GitEvaluationService>.Instance);

        // 1. Student A cố chấm CV của Student B -> 403
        var studentCtrl = new GitEvaluationController(db, TestHelpers.CreateConfiguration(), svc, new StubHttpClientFactory(), new PassthroughEncryptionService());
        TestHelpers.AttachUser(studentCtrl, userId: 1, role: "User");
        var stuRes = await studentCtrl.StudioGitSelfCheck(new StudioGitSelfCheckRequest { ResumeId = 70, GithubUrl = "https://github.com/octocat/hello" }, CancellationToken.None);
        Assert.Equal(403, Assert.IsType<ObjectResult>(stuRes).StatusCode);

        // 2. Recruiter Công ty A (CompanyID=10) cố chấm ứng viên nộp vào Công ty B (CompanyID=20) -> 403
        var recCtrl = new GitEvaluationController(db, TestHelpers.CreateConfiguration(), svc, new StubHttpClientFactory(), new PassthroughEncryptionService());
        var recClaims = new List<Claim>
        {
            new("UserID", "3"),
            new(ClaimTypes.NameIdentifier, "3"),
            new(ClaimTypes.Role, "Recruiter"),
            new("CompanyID", "10")
        };
        recCtrl.ControllerContext = new ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(recClaims, "TestAuth"))
            }
        };
        var recRes = await recCtrl.EvaluateCandidateGit(new RecruiterGitEvalRequest { ApplicationId = 401 }, CancellationToken.None);
        Assert.Equal(403, Assert.IsType<ObjectResult>(recRes).StatusCode);
    }

    [Fact]
    public async Task GitEvaluationService_RuleBasicZeroQuota_AndAiDeepDeductsQuota()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Users.Add(new User { UserID = 1, FullName = "Dev", Email = "dev@test.com", PasswordHash = "h", Role = "User" });
        db.Resumes.Add(new Resume { ResumeID = 80, UserID = 1, Title = "CV Dev", EditorType = "canvas" });
        await db.SaveChangesAsync();

        var handler = new StubHttpMessageHandler((req, _) =>
        {
            string path = req.RequestUri!.AbsolutePath;
            if (path.EndsWith("/repos/devuser/smartcv"))
            {
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """
                {"name":"smartcv","default_branch":"main","description":"SmartCV ASP.NET Core","language":"C#","stargazers_count":5,"size":1400,"html_url":"https://github.com/devuser/smartcv","pushed_at":"2026-12-20T00:00:00Z","license":{"key":"mit"}}
                """));
            }
            if (path.EndsWith("/users/devuser/repos"))
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, "[]"));
            if (path.EndsWith("/commits"))
            {
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """
                [
                  {"commit":{"message":"feat(api): add ats scan endpoint","author":{"date":"2026-12-18T10:00:00Z"}}},
                  {"commit":{"message":"fix(studio): prevent overflow on a4","author":{"date":"2026-12-19T10:00:00Z"}}},
                  {"commit":{"message":"test(core): add unit tests for matcher","author":{"date":"2026-12-20T10:00:00Z"}}}
                ]
                """));
            }
            if (path.EndsWith("/branches"))
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """[{"name":"main"},{"name":"feat/ats-scan"}]"""));
            if (path.EndsWith("/pulls"))
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """[{"number":1}]"""));
            if (path.EndsWith("/readme"))
            {
                string b64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("# SmartCV\n## Install\nRun `dotnet run` and docker compose up."));
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, $"{{\"content\":\"{b64}\"}}"));
            }
            if (path.EndsWith("/contents"))
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """[{"name":".gitignore"},{"name":"Dockerfile"},{"name":"DoAnCS.csproj"},{"name":".env.example"}]"""));
            if (path.EndsWith("/contributors"))
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """[{"login":"devuser","contributions":20}]"""));
            if (path.Contains("/git/trees/"))
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """{"tree":[{"path":"Controllers/HomeController.cs"},{"path":"Services/GitEvaluationService.cs"},{"path":"tests/UnitTests.cs"}]}"""));

            return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.NotFound, "{}"));
        });

        var quota = new TrackingQuotaService { AllowNext = true };
        var svc = new GitEvaluationService(
            db, new StubHttpClientFactory(handler), TestHelpers.CreateConfiguration(),
            new PassthroughEncryptionService(), new StubGitEvalAiService(), quota,
            new FakeWebHostEnvironment(), NullLogger<GitEvaluationService>.Instance);

        var principal = TestHelpers.BuildUserPrincipal(1, "User");

        // 1. rule_basic -> 200 OK, 0 trừ quota, lưu cache GitEvaluations
        var ruleRes = await svc.EvaluateAsync(new GitEvaluateRequestDto
        {
            ResumeId = 80,
            GithubUrl = "https://github.com/devuser/smartcv",
            EvalMode = "rule_basic",
            RequestUserId = 1
        }, principal);

        Assert.Equal(200, ruleRes.StatusCode);
        var ruleJson = JObject.Parse(System.Text.Json.JsonSerializer.Serialize(ruleRes.Payload));
        Assert.True(ruleJson["success"]!.Value<bool>());
        Assert.True(ruleJson["evaluation"]!["overallScore"]!.Value<int>() >= 60);
        Assert.Equal(0, quota.CheckCount);
        Assert.Equal(0, quota.RecordCount);

        // 2. Nâng cấp từ cache rule_basic -> ai_deep: trừ quota, ghi AILogs và trả về 3 câu hỏi xoáy repo
        var deepRes = await svc.EvaluateAsync(new GitEvaluateRequestDto
        {
            ResumeId = 80,
            GithubUrl = "https://github.com/devuser/smartcv",
            EvalMode = "ai_deep",
            RequestUserId = 1
        }, principal);

        Assert.Equal(200, deepRes.StatusCode);
        var deepJson = JObject.Parse(System.Text.Json.JsonSerializer.Serialize(deepRes.Payload));
        Assert.Equal("ai_deep", deepJson["evaluation"]!["evalMode"]!.Value<string>());
        Assert.Equal(3, ((JArray)deepJson["evaluation"]!["aiReview"]!["interviewQuestions"]!).Count);
        Assert.Equal(1, quota.CheckCount);
        Assert.Equal(1, quota.RecordCount);
        Assert.Equal("git_deep_review", quota.LastRequestType);

        // 3. Khi vượt hạn mức ngày -> ai_deep (forceRefresh) trả 429 TooManyRequests
        quota.AllowNext = false;
        var blockedRes = await svc.EvaluateAsync(new GitEvaluateRequestDto
        {
            ResumeId = 80,
            GithubUrl = "https://github.com/devuser/smartcv",
            EvalMode = "ai_deep",
            ForceRefresh = true,
            RequestUserId = 1
        }, principal);
        Assert.Equal(429, blockedRes.StatusCode);

        // 4. Đánh giá độc lập (EvaluateStandaloneGit) -> ApplicationId = null, tuyệt đối không ghi đè ứng viên
        var recCtrl = new GitEvaluationController(db, TestHelpers.CreateConfiguration(), svc, new StubHttpClientFactory(handler), new PassthroughEncryptionService());
        TestHelpers.AttachUser(recCtrl, userId: 1, role: "Admin");
        var standaloneRes = Assert.IsType<ObjectResult>(await recCtrl.EvaluateStandaloneGit(
            new StandaloneGitEvalRequest { GithubUrl = "https://github.com/devuser/smartcv", EvalMode = "rule_basic" },
            CancellationToken.None));
        Assert.Equal(200, standaloneRes.StatusCode);
        var standaloneJson = JObject.Parse(System.Text.Json.JsonSerializer.Serialize(standaloneRes.Value));
        Assert.True(standaloneJson["success"]!.Value<bool>());
        Assert.True(standaloneJson["evaluation"]!["applicationId"]!.Type == JTokenType.Null);
    }
}
