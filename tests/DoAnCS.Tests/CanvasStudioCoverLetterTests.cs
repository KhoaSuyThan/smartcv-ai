using System.Security.Claims;
using DoAnCS.Controllers;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Kiểm thử tự động cho lối tạo nhanh Cover Letter AI 5 ngôn ngữ &amp; Xuất PDF A4 trong Canvas Studio.
/// </summary>
public class CanvasStudioCoverLetterTests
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
                Message = AllowNext ? null : "Bạn đã đạt hạn mức gọi AI trong ngày."
            });
        }

        public Task RecordUsageAsync(int userId, string requestType, string inputText, string outputText, int usedTokens, string apiProvider)
        {
            RecordCount++;
            LastRequestType = requestType;
            return Task.CompletedTask;
        }
    }

    private sealed class CaptureAiService : IAIService
    {
        public string? LastPrompt { get; private set; }
        public string? LastSystemInstruction { get; private set; }
        public string ResponseContent { get; set; } = "```markdown\n**Thư Xin Việc**\n---\nKính gửi Bộ phận Tuyển dụng,\n\nTôi rất mong được ứng tuyển vị trí Backend .NET.\n\nTrân trọng,\nNguyễn Văn A\n```";

        public Task<AiModelSelection> GetActiveModelSelectionAsync(bool isPro = false)
            => Task.FromResult(new AiModelSelection(AiProviderCatalog.Ollama, "qwen2.5:3b"));

        public Task<bool> IsCloudFallbackEnabledAsync() => Task.FromResult(true);

        public Task<string> GenerateContent(string prompt, bool isPro = false, string? systemInstruction = null, double? temperature = null, bool responseJson = false)
            => Task.FromResult(ResponseContent);

        public Task<AiGenerationMetadataResult> GenerateContentWithMetadataAsync(
            string prompt,
            bool isPro = false,
            string? systemInstruction = null,
            double? temperature = null,
            bool responseJson = false,
            bool preferGroqFallback = false,
            bool? allowCloudFallbackOverride = null)
        {
            LastPrompt = prompt;
            LastSystemInstruction = systemInstruction;
            return Task.FromResult(new AiGenerationMetadataResult
            {
                Content = ResponseContent,
                Provider = "Ollama",
                ModelId = "qwen2.5:3b",
                ProviderLabel = "Ollama Local (qwen2.5:3b)",
                LatencyMs = 350,
                IsError = false
            });
        }

        public Task<SpeechTranscriptionResult> TranscribeAudioWithGroqAsync(
            Stream audioStream,
            string fileName,
            string language = "vi",
            string? prompt = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new SpeechTranscriptionResult { Success = true, Transcript = "ok" });

        public Task<float[]> GenerateEmbeddingAsync(string text) => Task.FromResult(Array.Empty<float>());
        public Task<List<float[]>> GenerateEmbeddingsAsync(List<string> texts) => Task.FromResult(new List<float[]>());
    }

    private sealed class StubPdfService : IPdfExportSyncService
    {
        public string? LastHtml { get; private set; }
        public Task<byte[]> RenderHtmlToPdfBytesAsync(string html, CancellationToken ct = default)
        {
            LastHtml = html;
            return Task.FromResult(System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n%stub\n"));
        }
    }

    [Fact]
    public async Task GenerateCoverLetter_UserA_CannotAccessUserBResume()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Users.AddRange(
            new User { UserID = 1, FullName = "User A", Email = "a@test.com", PasswordHash = "h", Role = "User" },
            new User { UserID = 2, FullName = "User B", Email = "b@test.com", PasswordHash = "h", Role = "User" }
        );
        db.Resumes.Add(new Resume { ResumeID = 77, UserID = 2, Title = "CV B", EditorType = "canvas" });
        await db.SaveChangesAsync();

        var quota = new TrackingQuotaService();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var controller = new CanvasStudioApiController(
            db, cache, new FakeWebHostEnvironment(), TestHelpers.CreateConfiguration(),
            new CaptureAiService(), new StubOllamaService(), quota, new StubPdfService());
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        var res = await controller.GenerateCoverLetter(77, new CanvasCoverLetterRequest
        {
            CustomJdText = "Tuyển kỹ sư Backend .NET có kinh nghiệm SQL Server và REST API.",
            Language = "vi"
        });

        Assert.Equal(403, Assert.IsType<ObjectResult>(res).StatusCode);
        Assert.Equal(0, quota.CheckCount);
    }

    [Fact]
    public async Task GenerateCoverLetter_ChecksQuota_AndReturns429WhenExceeded()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Resumes.Add(new Resume { ResumeID = 80, UserID = 1, Title = "CV A", FullName = "Nguyễn Văn A", EditorType = "canvas" });
        await db.SaveChangesAsync();

        var quota = new TrackingQuotaService { AllowNext = false };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var controller = new CanvasStudioApiController(
            db, cache, new FakeWebHostEnvironment(), TestHelpers.CreateConfiguration(),
            new CaptureAiService(), new StubOllamaService(), quota, new StubPdfService());
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        var res = await controller.GenerateCoverLetter(80, new CanvasCoverLetterRequest
        {
            CustomJdText = "Tuyển kỹ sư Backend .NET có kinh nghiệm SQL Server và Docker.",
            LivePlainText = "Kỹ sư .NET với kinh nghiệm ASP.NET Core và SQL Server.",
            Language = "vi"
        });

        Assert.Equal(429, Assert.IsType<ObjectResult>(res).StatusCode);
        Assert.Equal(1, quota.CheckCount);
        Assert.Equal(0, quota.RecordCount);
    }

    [Theory]
    [InlineData("vi", "TIẾNG VIỆT")]
    [InlineData("en", "TIẾNG ANH")]
    [InlineData("ja", "TIẾNG NHẬT")]
    [InlineData("ko", "TIẾNG HÀN")]
    [InlineData("zh", "TIẾNG TRUNG GIẢN THỂ")]
    public async Task GenerateCoverLetter_SupportsAllFiveLanguages_RedactsPii_AndCleansMarkdown(string lang, string expectedDirective)
    {
        using var db = TestHelpers.CreateInMemoryDb();
        var comp = new Company { CompanyID = 20, Name = "FPT Software", Description = "IT" };
        db.Companies.Add(comp);
        db.Resumes.Add(new Resume { ResumeID = 81, UserID = 1, Title = "CV Fullstack", FullName = "Nguyễn Văn A", EditorType = "canvas" });
        db.Jobs.Add(new Job
        {
            JobID = 301,
            RecruiterID = 2,
            CompanyID = 20,
            Company = comp,
            Title = "Backend .NET Developer",
            Description = "Phát triển API REST bằng ASP.NET Core.",
            Requirements = "C#, SQL Server, Docker",
            Salary = "18M",
            Deadline = DateTime.Now.AddDays(30),
            Location = "TP.HCM",
            Status = 1
        });
        await db.SaveChangesAsync();

        var ai = new CaptureAiService();
        var quota = new TrackingQuotaService { AllowNext = true };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var controller = new CanvasStudioApiController(
            db, cache, new FakeWebHostEnvironment(), TestHelpers.CreateConfiguration(),
            ai, new StubOllamaService(), quota, new StubPdfService());
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        var ok = Assert.IsType<OkObjectResult>(await controller.GenerateCoverLetter(81, new CanvasCoverLetterRequest
        {
            JobId = 301,
            Language = lang,
            Tone = "concise",
            LivePlainText = "Liên hệ: private@mail.com | 0987654321. Xây dựng hệ thống ASP.NET Core và SQL Server."
        }));

        var json = JObject.Parse(JsonConvert.SerializeObject(ok.Value));
        Assert.True(json["success"]!.Value<bool>());
        Assert.Equal(lang, json["language"]!.Value<string>());
        Assert.Equal("Backend .NET Developer", json["jobTitle"]!.Value<string>());
        Assert.Equal("FPT Software", json["companyName"]!.Value<string>());

        string content = json["content"]!.Value<string>()!;
        Assert.DoesNotContain("```", content);
        Assert.DoesNotContain("**Thư Xin Việc**", content);
        Assert.DoesNotContain("---", content);
        Assert.StartsWith("Kính gửi Bộ phận Tuyển dụng,", content);

        Assert.Contains(expectedDirective, ai.LastSystemInstruction!);
        Assert.DoesNotContain("private@mail.com", ai.LastPrompt!);
        Assert.DoesNotContain("0987654321", ai.LastPrompt!);
        Assert.Equal(1, quota.RecordCount);
        Assert.Equal("canvas_studio_cover_letter", quota.LastRequestType);
    }

    [Fact]
    public async Task ExportCoverLetterPdf_ValidatesInput_EscapesXss_AndReturnsPdfFile()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var pdfStub = new StubPdfService();
        var controller = new CanvasStudioApiController(
            db, cache, new FakeWebHostEnvironment(), TestHelpers.CreateConfiguration(),
            new CaptureAiService(), new StubOllamaService(), new TrackingQuotaService(), pdfStub);
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        var badRes = await controller.ExportCoverLetterPdf(new CanvasCoverLetterExportPdfRequest { Content = "   " });
        Assert.IsType<BadRequestObjectResult>(badRes);

        var fileRes = Assert.IsType<FileContentResult>(await controller.ExportCoverLetterPdf(new CanvasCoverLetterExportPdfRequest
        {
            Content = "拝啓 採用ご担当者様\n\n<script>alert('xss')</script>\n\nTiếng Việt có dấu & 한국어 & 简体中文",
            Language = "ja",
            CandidateName = "Nguyễn Văn A",
            JobTitle = "Software Engineer",
            CompanyName = "SmartCV Corp"
        }));

        Assert.Equal("application/pdf", fileRes.ContentType);
        Assert.True(PdfExportSyncService.HasPdfSignature(fileRes.FileContents));
        Assert.EndsWith(".pdf", fileRes.FileDownloadName);
        Assert.NotNull(pdfStub.LastHtml);
        Assert.Contains("<html lang=\"ja\">", pdfStub.LastHtml!);
        Assert.Contains("Noto Sans JP", pdfStub.LastHtml!);
        Assert.DoesNotContain("<script>alert('xss')</script>", pdfStub.LastHtml!);
        Assert.Contains("&lt;script&gt;alert(&#39;xss&#39;)&lt;/script&gt;", pdfStub.LastHtml!);
    }

    [Fact]
    public async Task PdfExportSyncService_RendersRealA4Pdf_WithVietnameseAndCjkCharacters()
    {
        string html = PdfExportSyncService.BuildCoverLetterA4Html(new CoverLetterPdfModel
        {
            Language = "vi",
            CandidateName = "Nguyễn Đức Huy",
            CandidateTitle = "Kỹ sư Phần mềm (.NET & AI)",
            CandidateEmail = "huy@smartcv.vn",
            JobTitle = "Fullstack Engineer",
            CompanyName = "HUTECH Tech Lab",
            Content = "Kính gửi Bộ phận Tuyển dụng,\n\nTôi có kinh nghiệm phát triển ASP.NET Core, SQL Server và AI.\n\nĐa ngôn ngữ CJK: 日本語の志望動機テスト / 한국어 자기소개서 테스트 / 简体中文求职信测试。\n\nTrân trọng,\nNguyễn Đức Huy"
        });

        var service = new PdfExportSyncService();
        byte[] pdfBytes = await service.RenderHtmlToPdfBytesAsync(html);

        Assert.True(PdfExportSyncService.HasPdfSignature(pdfBytes));
        Assert.True(pdfBytes.Length > 5000, $"Kích thước PDF quá nhỏ: {pdfBytes.Length} bytes");
    }
}
