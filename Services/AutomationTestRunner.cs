using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Playwright;
using DoAnCS.Data;
using DoAnCS.Models;

namespace DoAnCS.Services
{
    // Cấu trúc kết quả của từng ca kiểm thử nhỏ
    public class TestCaseResult
    {
        public string Name { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Expected { get; set; } = string.Empty;
        public string Actual { get; set; } = string.Empty;
        public long ResponseTimeMs { get; set; }
        public string Status { get; set; } = "Failed"; // "Success" hoặc "Failed"
        public string? ErrorMessage { get; set; }
    }

    // Cấu trúc kết quả của cả bộ kiểm thử
    public class TestSuiteResult
    {
        public string SuiteName { get; set; } = string.Empty;
        public List<TestCaseResult> TestCases { get; set; } = new List<TestCaseResult>();
    }

    // Giao diện điều phối kiểm thử tự động
    public interface IAutomationTestRunner
    {
        Task<List<TestSuiteResult>> RunAllTestsAsync(string localBaseUrl);
        Task<TestSuiteResult> RunSystemHealthSuiteAsync();
        Task<TestSuiteResult> RunApiVerificationSuiteAsync(string localBaseUrl);
        Task<TestSuiteResult> RunPerformanceSuiteAsync(string localBaseUrl);
        Task<TestSuiteResult> RunE2EFlowSuiteAsync(string localBaseUrl);
        Task<TestCaseResult> RunSingleE2EFlowAsync(string scenarioName, string localBaseUrl);
        Task SaveTestRunToDbAsync(TestSuiteResult suiteResult);
        Task<List<TestRun>> GetTestHistoryAsync();
        Task<bool> DeleteTestRunAsync(int testRunId);
    }

    public class AutomationTestRunner : IAutomationTestRunner
    {
        private readonly AppDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IAIService _aiService;
        private readonly IConfiguration _config;
        private readonly IInterviewQuestionBankService? _questionBank;

        public AutomationTestRunner(
            AppDbContext context,
            IHttpClientFactory httpClientFactory,
            IAIService aiService,
            IConfiguration config,
            IInterviewQuestionBankService? questionBank = null)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _aiService = aiService;
            _config = config;
            _questionBank = questionBank;
        }

        public async Task<List<TestSuiteResult>> RunAllTestsAsync(string localBaseUrl)
        {
            var results = new List<TestSuiteResult>();

            var healthSuite = await RunSystemHealthSuiteAsync();
            results.Add(healthSuite);
            await SaveTestRunToDbAsync(healthSuite);

            var apiSuite = await RunApiVerificationSuiteAsync(localBaseUrl);
            results.Add(apiSuite);
            await SaveTestRunToDbAsync(apiSuite);

            var perfSuite = await RunPerformanceSuiteAsync(localBaseUrl);
            results.Add(perfSuite);
            await SaveTestRunToDbAsync(perfSuite);

            return results;
        }

        /// <summary>
        /// Kiểm tra 4 trụ cột hạ tầng: SQL Server, Python FastAPI (ONNX & AST), Ollama Local SLM và Cổng AI Gateway đa nhà cung cấp.
        /// </summary>
        public async Task<TestSuiteResult> RunSystemHealthSuiteAsync()
        {
            var suite = new TestSuiteResult { SuiteName = "System Health Check" };
            var client = _httpClientFactory.CreateClient();

            // 1. Cơ sở dữ liệu SQL Server
            var dbTest = new TestCaseResult
            {
                Name = "Cơ sở dữ liệu SQL Server",
                Method = "EF Core",
                Url = "SQL Server Connection",
                Expected = "Kết nối thành công tới SQL Server và sẵn sàng truy vấn các bảng cốt lõi."
            };
            var sw = Stopwatch.StartNew();
            try
            {
                if (await _context.Database.CanConnectAsync())
                {
                    dbTest.Status = "Success";
                    dbTest.Actual = "Kết nối SQL Server ổn định và sẵn sàng phục vụ truy vấn.";
                }
                else
                {
                    dbTest.Status = "Failed";
                    dbTest.Actual = "Không thể thiết lập kết nối đến SQL Server.";
                }
            }
            catch (Exception ex)
            {
                dbTest.Status = "Failed";
                dbTest.Actual = "Lỗi kết nối database: " + ex.Message;
                dbTest.ErrorMessage = ex.ToString();
            }
            dbTest.ResponseTimeMs = sw.ElapsedMilliseconds;
            suite.TestCases.Add(dbTest);

            // 2. Dịch vụ Python FastAPI AI (ONNX Embedding, Lá chắn PDF & AST Code Evidence)
            var pythonBaseUrl = (_config["PythonAI:BaseUrl"] ?? "http://127.0.0.1:8000").TrimEnd('/');
            var pythonTest = new TestCaseResult
            {
                Name = "Dịch vụ Python FastAPI AI (ONNX & AST)",
                Method = "GET",
                Url = pythonBaseUrl + "/health",
                Expected = "HTTP 200 OK từ động cơ Python FastAPI (Vector ONNX, Lá chắn PDF, AST Code Evidence)."
            };
            sw.Restart();
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                var response = await client.GetAsync(pythonTest.Url, cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    pythonTest.Status = "Success";
                    pythonTest.Actual = $"FastAPI AI hoạt động ổn định (HTTP {(int)response.StatusCode}).";
                }
                else
                {
                    pythonTest.Status = "Failed";
                    pythonTest.Actual = $"FastAPI trả về mã lỗi HTTP {(int)response.StatusCode}.";
                }
            }
            catch (Exception ex)
            {
                pythonTest.Status = "Failed";
                pythonTest.Actual = "Chưa bật dịch vụ Python FastAPI (cổng 8000): " + ex.Message;
                pythonTest.ErrorMessage = ex.Message;
            }
            pythonTest.ResponseTimeMs = sw.ElapsedMilliseconds;
            suite.TestCases.Add(pythonTest);

            // 3. Dịch vụ Ollama Local SLM (smartcv-ats-3b / mô hình cục bộ)
            var ollamaBaseUrl = AppRuntimeHelper.GetOllamaBaseUrl(_config).TrimEnd('/');
            var ollamaTest = new TestCaseResult
            {
                Name = "Ollama Local SLM",
                Method = "GET",
                Url = ollamaBaseUrl + "/api/tags",
                Expected = "Kết nối dịch vụ Ollama cục bộ và nhận diện danh sách mô hình SLM đã nạp."
            };
            sw.Restart();
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                var response = await client.GetAsync(ollamaTest.Url, cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    string raw = await response.Content.ReadAsStringAsync();
                    int modelCount = 0;
                    bool hasAtsModel = false;
                    try
                    {
                        using var doc = JsonDocument.Parse(raw);
                        if (doc.RootElement.TryGetProperty("models", out var arr) && arr.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var m in arr.EnumerateArray())
                            {
                                modelCount++;
                                string mName = m.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? "") : "";
                                if (mName.StartsWith("smartcv-ats", StringComparison.OrdinalIgnoreCase))
                                    hasAtsModel = true;
                            }
                        }
                    }
                    catch { }

                    ollamaTest.Status = "Success";
                    ollamaTest.Actual = hasAtsModel
                        ? $"Ollama trực tuyến ({modelCount} model, đã sẵn sàng smartcv-ats-3b)."
                        : $"Ollama trực tuyến ({modelCount} model đã nạp).";
                }
                else
                {
                    ollamaTest.Status = "Failed";
                    ollamaTest.Actual = $"Ollama trả về HTTP {(int)response.StatusCode}.";
                }
            }
            catch (Exception ex)
            {
                ollamaTest.Status = "Failed";
                ollamaTest.Actual = $"Ollama cục bộ chưa khởi chạy tại {ollamaBaseUrl} (hệ thống sẽ dùng Cloud Fallback nếu bật).";
                ollamaTest.ErrorMessage = ex.Message;
            }
            ollamaTest.ResponseTimeMs = sw.ElapsedMilliseconds;
            suite.TestCases.Add(ollamaTest);

            // 4. Cổng AI Gateway đa nhà cung cấp (kiểm tra luồng suy luận thực tế theo cấu hình Admin)
            var gatewayTest = new TestCaseResult
            {
                Name = "Cổng AI Gateway đa nhà cung cấp",
                Method = "AI Gateway",
                Url = "/Admin/GeminiConfig",
                Expected = "AI Gateway điều phối thành công qua nhà cung cấp đang cấu hình (Local / Groq / Gemini)."
            };
            sw.Restart();
            try
            {
                var aiRes = await _aiService.GenerateContentWithMetadataAsync("Reply with one word: OK", isPro: false);
                if (!aiRes.IsError && !string.IsNullOrWhiteSpace(aiRes.Content))
                {
                    string preview = aiRes.Content.Trim();
                    if (preview.Length > 60) preview = preview[..60] + "…";
                    gatewayTest.Status = "Success";
                    gatewayTest.Actual = $"Nhà cung cấp [{aiRes.ProviderLabel}] phản hồi hợp lệ: '{preview}'";
                }
                else
                {
                    gatewayTest.Status = "Failed";
                    gatewayTest.Actual = $"AI Gateway chưa trả về phản hồi hợp lệ: {aiRes.Content}";
                }
            }
            catch (Exception ex)
            {
                gatewayTest.Status = "Failed";
                gatewayTest.Actual = "Lỗi điều phối AI Gateway: " + ex.Message;
                gatewayTest.ErrorMessage = ex.ToString();
            }
            gatewayTest.ResponseTimeMs = sw.ElapsedMilliseconds;
            suite.TestCases.Add(gatewayTest);

            return suite;
        }

        /// <summary>
        /// Kiểm tra tích hợp các phân hệ cốt lõi hiện hành của SmartCV.
        /// </summary>
        public async Task<TestSuiteResult> RunApiVerificationSuiteAsync(string localBaseUrl)
        {
            var suite = new TestSuiteResult { SuiteName = "API Integration Verification" };
            var client = _httpClientFactory.CreateClient();
            string baseClean = localBaseUrl.TrimEnd('/');

            var endpoints = new (string Name, string Path, string Expected)[]
            {
                ("Giao diện Trang chủ", "/", "HTTP 200 OK khi truy cập Trang chủ SmartCV."),
                ("Kho mẫu CV trực tuyến (Canvas Live A4)", "/Resume/CanvasTemplates", "HTTP 200 OK và kết xuất danh sách 20+ mẫu CV trực tuyến."),
                ("Kho mẫu CV Vue (Cổ điển)", "/Resume/VueTemplates", "HTTP 200 OK từ trang đối chiếu kho mẫu CV Vue."),
                ("Sàn việc làm IT-First (Job Board)", "/Home/Jobs", "HTTP 200 OK và nạp danh sách tin tuyển dụng đang mở."),
                ("Danh bạ & Đánh giá Công ty IT", "/Companies", "HTTP 200 OK từ phân hệ tra cứu doanh nghiệp IT.")
            };

            var sw = new Stopwatch();
            foreach (var ep in endpoints)
            {
                string fullUrl = baseClean + ep.Path;
                var tc = new TestCaseResult
                {
                    Name = ep.Name,
                    Method = "GET",
                    Url = fullUrl,
                    Expected = ep.Expected
                };
                sw.Restart();
                try
                {
                    var resp = await client.GetAsync(fullUrl);
                    if (resp.IsSuccessStatusCode)
                    {
                        var body = await resp.Content.ReadAsStringAsync();
                        tc.Status = "Success";
                        tc.Actual = $"Phản hồi HTTP {(int)resp.StatusCode} ({body.Length:N0} ký tự).";
                    }
                    else
                    {
                        tc.Status = "Failed";
                        tc.Actual = $"Phản hồi lỗi HTTP {(int)resp.StatusCode}.";
                    }
                }
                catch (Exception ex)
                {
                    tc.Status = "Failed";
                    tc.Actual = "Lỗi kết nối HTTP: " + ex.Message;
                    tc.ErrorMessage = ex.ToString();
                }
                tc.ResponseTimeMs = sw.ElapsedMilliseconds;
                suite.TestCases.Add(tc);
            }

            // Kiểm tra Ngân hàng Đề phỏng vấn IT (RAM Cache + SQL)
            var qbTest = new TestCaseResult
            {
                Name = "Ngân hàng Đề phỏng vấn IT (RAM Pool & SQL)",
                Method = "Service Check",
                Url = "/QuestionBank",
                Expected = "Kho câu hỏi đã duyệt (Status = approved) được nạp sẵn trong RAM > 0 câu."
            };
            sw.Restart();
            try
            {
                int dbApproved = await _context.QuestionBankItems.CountAsync(x => x.Status == QuestionBankItem.StatusApproved);
                int ramPool = _questionBank?.TotalPoolCount ?? dbApproved;
                if (dbApproved > 0 && ramPool > 0)
                {
                    qbTest.Status = "Success";
                    qbTest.Actual = $"Sẵn sàng {ramPool} câu trong RAM Pool / {dbApproved} câu APPROVED trong SQL.";
                }
                else
                {
                    qbTest.Status = "Failed";
                    qbTest.Actual = $"Kho đề đang trống (RAM: {ramPool}, SQL: {dbApproved}).";
                }
            }
            catch (Exception ex)
            {
                qbTest.Status = "Failed";
                qbTest.Actual = "Lỗi truy vấn Ngân hàng Đề: " + ex.Message;
                qbTest.ErrorMessage = ex.ToString();
            }
            qbTest.ResponseTimeMs = sw.ElapsedMilliseconds;
            suite.TestCases.Add(qbTest);

            // Kiểm tra Kho mẫu CV trực tuyến trong DB
            var canvasDbTest = new TestCaseResult
            {
                Name = "Đồng bộ Kho mẫu CV trực tuyến (CanvasTemplates)",
                Method = "EF Query",
                Url = "/TemplateAdmin",
                Expected = "Bảng CanvasTemplates có ít nhất 1 mẫu CV đang bật cho ứng viên."
            };
            sw.Restart();
            try
            {
                int activeCanvas = await _context.CanvasTemplates.CountAsync(t => t.IsActive);
                int totalCanvas = await _context.CanvasTemplates.CountAsync();
                canvasDbTest.Status = activeCanvas > 0 ? "Success" : "Failed";
                canvasDbTest.Actual = $"Đang bật {activeCanvas}/{totalCanvas} mẫu CV trực tuyến chuẩn A4.";
            }
            catch (Exception ex)
            {
                canvasDbTest.Status = "Failed";
                canvasDbTest.Actual = "Lỗi kiểm tra bảng CanvasTemplates: " + ex.Message;
                canvasDbTest.ErrorMessage = ex.ToString();
            }
            canvasDbTest.ResponseTimeMs = sw.ElapsedMilliseconds;
            suite.TestCases.Add(canvasDbTest);

            return suite;
        }

        /// <summary>
        /// Kiểm thử chịu tải HTTP đồng thời và độ trễ truy vấn EF Core trên các bảng thực tế.
        /// </summary>
        public async Task<TestSuiteResult> RunPerformanceSuiteAsync(string localBaseUrl)
        {
            var suite = new TestSuiteResult { SuiteName = "Performance & Stress Testing" };
            var client = _httpClientFactory.CreateClient();

            // 1. Stress Test 15 requests đồng thời
            var stressTest = new TestCaseResult
            {
                Name = "Stress Test: 15 Requests HTTP Đồng Thời",
                Method = "GET Concurrent",
                Url = localBaseUrl,
                Expected = "Xử lý thành công 15/15 request đồng thời (tỷ lệ đạt 100%)."
            };
            var sw = Stopwatch.StartNew();
            try
            {
                const int concurrentCount = 15;
                var tasks = Enumerable.Range(0, concurrentCount).Select(_ => client.GetAsync(localBaseUrl)).ToList();
                var responses = await Task.WhenAll(tasks);
                int successCount = responses.Count(r => r.IsSuccessStatusCode);

                stressTest.Status = successCount == concurrentCount ? "Success" : "Failed";
                stressTest.Actual = $"Thành công {successCount}/{concurrentCount} requests trong {sw.ElapsedMilliseconds} ms.";
            }
            catch (Exception ex)
            {
                stressTest.Status = "Failed";
                stressTest.Actual = "Lỗi khi chạy Stress Test: " + ex.Message;
                stressTest.ErrorMessage = ex.ToString();
            }
            stressTest.ResponseTimeMs = sw.ElapsedMilliseconds;
            suite.TestCases.Add(stressTest);

            // 2. Độ trễ truy vấn EF Core trên các bảng đang vận hành
            var dbLatencyTest = new TestCaseResult
            {
                Name = "Độ trễ truy vấn EF Core (Users, Canvas, Jobs, QuestionBank)",
                Method = "EF Count",
                Url = "SQL Server Query",
                Expected = "Tổng thời gian đếm 4 bảng cốt lõi dưới 150 ms."
            };
            sw.Restart();
            try
            {
                int userCount = await _context.Users.CountAsync();
                int canvasCount = await _context.CanvasTemplates.CountAsync();
                int jobCount = await _context.Jobs.CountAsync();
                int qbCount = await _context.QuestionBankItems.CountAsync();

                dbLatencyTest.Status = sw.ElapsedMilliseconds < 150 ? "Success" : "Failed";
                dbLatencyTest.Actual = $"Truy vấn 4 bảng (Users: {userCount}, Canvas: {canvasCount}, Jobs: {jobCount}, Đề: {qbCount}) hoàn tất trong {sw.ElapsedMilliseconds} ms.";
            }
            catch (Exception ex)
            {
                dbLatencyTest.Status = "Failed";
                dbLatencyTest.Actual = "Lỗi đo độ trễ EF Core: " + ex.Message;
                dbLatencyTest.ErrorMessage = ex.ToString();
            }
            dbLatencyTest.ResponseTimeMs = sw.ElapsedMilliseconds;
            suite.TestCases.Add(dbLatencyTest);

            return suite;
        }

        // Thực thi động từng bước Playwright E2E
        private async Task ExecuteDynamicStepsAsync(IPage page, List<TestStep> steps, string localBaseUrl)
        {
            string baseClean = localBaseUrl.TrimEnd('/');

            foreach (var step in steps)
            {
                switch (step.ActionType)
                {
                    case "Navigate":
                        if (string.Equals(step.Value, "/Account/Logout", StringComparison.OrdinalIgnoreCase))
                        {
                            await PerformSafePostLogoutAsync(page, baseClean);
                        }
                        else
                        {
                            string navTarget = (step.Value ?? "/").StartsWith("http", StringComparison.OrdinalIgnoreCase)
                                ? step.Value!
                                : baseClean + (step.Value?.StartsWith("/") == true ? step.Value : "/" + step.Value);
                            await page.GotoAsync(navTarget);
                        }
                        break;

                    case "PostLogout":
                        await PerformSafePostLogoutAsync(page, baseClean);
                        break;

                    case "Click":
                        if (step.Value == "ACCEPT_DIALOG")
                        {
                            page.Dialog += (_, dialog) => dialog.AcceptAsync();
                        }

                        string clickSelector = step.TargetSelector ?? string.Empty;
                        await page.WaitForSelectorAsync(clickSelector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
                        await page.ClickAsync(clickSelector);

                        if (int.TryParse(step.Value, out int timeoutClickMs) && timeoutClickMs > 0)
                        {
                            await page.WaitForTimeoutAsync(timeoutClickMs);
                        }
                        break;

                    case "EvalClick":
                        string evalClickSelector = step.TargetSelector ?? string.Empty;
                        await page.WaitForSelectorAsync(evalClickSelector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Attached, Timeout = 10000 });
                        await page.EvalOnSelectorAsync(evalClickSelector, "el => el.click()");
                        if (int.TryParse(step.Value, out int evalWaitMs) && evalWaitMs > 0)
                        {
                            await page.WaitForTimeoutAsync(evalWaitMs);
                        }
                        break;

                    case "Fill":
                        if (step.TargetSelector == ".otp-input")
                        {
                            await page.WaitForSelectorAsync(".otp-input", new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 8000 });
                            var otpInputs = await page.QuerySelectorAllAsync(".otp-input");
                            if (otpInputs.Count == 6)
                            {
                                string otp = step.Value ?? "123456";
                                for (int i = 0; i < 6; i++)
                                {
                                    await otpInputs[i].FillAsync(otp[i].ToString());
                                }
                            }
                            else
                            {
                                throw new Exception("Không tìm thấy đủ 6 ô nhập mã OTP trên màn hình xác thực.");
                            }
                        }
                        else
                        {
                            string fillValue = step.Value ?? "";
                            if (fillValue == "TOMORROW")
                            {
                                fillValue = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd");
                            }

                            string fillSelector = step.TargetSelector ?? string.Empty;
                            try
                            {
                                await page.WaitForSelectorAsync(fillSelector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 4000 });
                                await page.FillAsync(fillSelector, fillValue);
                            }
                            catch (TimeoutException)
                            {
                                await page.WaitForSelectorAsync(fillSelector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Attached, Timeout = 8000 });
                                await page.EvalOnSelectorAsync(
                                    fillSelector,
                                    "(el, val) => { el.value = val; el.dispatchEvent(new Event('input', {bubbles: true})); el.dispatchEvent(new Event('change', {bubbles: true})); }",
                                    fillValue);
                            }
                        }
                        break;

                    case "Select":
                        string selectSelector = step.TargetSelector ?? string.Empty;
                        await page.WaitForSelectorAsync(selectSelector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 8000 });
                        await page.SelectOptionAsync(selectSelector, new[] { step.Value ?? string.Empty });
                        if (selectSelector == "#roleSelect")
                        {
                            await page.WaitForTimeoutAsync(400);
                        }
                        break;

                    case "AssertUrl":
                        string expectedUrl = step.Value ?? "";
                        if (expectedUrl.Contains("**/"))
                        {
                            await page.WaitForURLAsync(expectedUrl, new PageWaitForURLOptions { Timeout = 12000 });
                        }
                        else
                        {
                            string fullExpected = expectedUrl.StartsWith("/") ? (baseClean + expectedUrl) : expectedUrl;
                            if (expectedUrl == "/" || expectedUrl == "")
                            {
                                await page.WaitForURLAsync(url => url == baseClean || url == baseClean + "/", new PageWaitForURLOptions { Timeout = 12000 });
                            }
                            else if (fullExpected.EndsWith("*"))
                            {
                                string prefix = fullExpected.TrimEnd('*');
                                await page.WaitForURLAsync(url => url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase), new PageWaitForURLOptions { Timeout = 12000 });
                            }
                            else
                            {
                                await page.WaitForURLAsync(url => url == fullExpected || url + "/" == fullExpected || fullExpected + "/" == url, new PageWaitForURLOptions { Timeout = 12000 });
                            }
                        }
                        break;

                    case "AssertText":
                        string assertSelector = step.TargetSelector ?? string.Empty;
                        await page.WaitForSelectorAsync(assertSelector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
                        var text = await page.Locator(assertSelector).First.InnerTextAsync();
                        if (!text.Contains(step.Value ?? "", StringComparison.OrdinalIgnoreCase))
                        {
                            throw new Exception($"Kiểm tra nội dung thất bại ở selector '{assertSelector}'. Mong đợi chứa: '{step.Value}'.");
                        }
                        break;

                    case "AssertTextNot":
                        string assertNotSelector = step.TargetSelector ?? string.Empty;
                        await page.WaitForSelectorAsync(assertNotSelector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
                        var textContent = await page.Locator(assertNotSelector).First.InnerTextAsync();
                        if (textContent.Contains(step.Value ?? "", StringComparison.OrdinalIgnoreCase))
                        {
                            throw new Exception($"Kiểm tra phủ định thất bại ở selector '{assertNotSelector}'. Không mong đợi chứa: '{step.Value}'.");
                        }
                        break;

                    default:
                        throw new Exception($"Hành động kiểm thử '{step.ActionType}' không được hỗ trợ.");
                }
            }
        }

        /// <summary>
        /// Thực hiện đăng xuất chuẩn POST + AntiForgeryToken trên trang hiện tại (tương thích SEC-06).
        /// </summary>
        private static async Task PerformSafePostLogoutAsync(IPage page, string baseClean)
        {
            bool submittedForm = await page.EvaluateAsync<bool>(@"() => {
                const form = document.querySelector(""form[action*='/Account/Logout']"");
                if (form) { form.submit(); return true; }
                return false;
            }");

            if (submittedForm)
            {
                await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                return;
            }

            // Fallback: gửi POST fetch kèm CSRF meta token rồi chuyển về trang chủ
            await page.EvaluateAsync(@"async () => {
                const token = document.querySelector('meta[name=""csrf-token""]')?.content
                    || document.querySelector('input[name=""__RequestVerificationToken""]')?.value || '';
                await fetch('/Account/Logout', {
                    method: 'POST',
                    headers: token ? { 'RequestVerificationToken': token } : {}
                });
            }");
            await page.GotoAsync(baseClean + "/");
        }

        private static (string Title, string UrlSuffix, string Expected) GetScenarioMetadata(string scenarioName) => scenarioName switch
        {
            "Auth E2E" => (
                "Luồng Đăng ký, OTP & Đăng nhập Ứng viên (Auth E2E)",
                "/Account/Login",
                "Đăng ký ứng viên mới -> Xác thực OTP 123456 -> Đăng nhập -> Đăng xuất an toàn qua POST CSRF."),
            "Jobs E2E" => (
                "Luồng Nhà tuyển dụng & Đăng tin việc làm (Jobs E2E)",
                "/Jobs/Create",
                "Đăng ký HR & Công ty -> OTP 123456 -> Đăng nhập -> Tạo tin tuyển dụng -> Kiểm tra hiển thị trên Quản lý tin."),
            "Auth Validation E2E" => (
                "Kiểm thử Ràng buộc & Bảo mật Đăng nhập (Auth Validation E2E)",
                "/Account/Login",
                "Chặn đăng ký trùng Email đã tồn tại và cảnh báo khi nhập sai mật khẩu."),
            "Jobs Validation E2E" => (
                "Kiểm thử Nghiệp vụ & Ràng buộc Đăng tin (Jobs Validation E2E)",
                "/Jobs/Create",
                "Chặn biểu mẫu đăng tin trống và từ chối hạn nộp hồ sơ trong quá khứ."),
            "Canvas CV E2E" => (
                "Luồng Kho mẫu Live A4 & Thiết kế CV Canvas Studio (Canvas CV E2E)",
                "/Resume/CanvasTemplates",
                "Ứng viên mở Kho mẫu CV trực tuyến -> Khởi tạo bản thiết kế trong Canvas Studio -> Xác nhận khung A4 & công cụ Xuất PDF."),
            "Interview Practice E2E" => (
                "Luồng Luyện phỏng vấn AI & Ngân hàng Đề Trắc nghiệm IT (Interview Practice E2E)",
                "/Interview/Practice",
                "Ứng viên vào Phòng luyện phỏng vấn thích ứng -> Mở nhanh đề ôn 5 câu từ Kho đề IT -> Tải thành công giao diện làm bài."),
            _ => (scenarioName, "/", "Thực thi kịch bản Playwright E2E cấu hình động từ CSDL.")
        };

        public async Task<TestSuiteResult> RunE2EFlowSuiteAsync(string localBaseUrl)
        {
            var suite = new TestSuiteResult { SuiteName = "E2E User Flow Testing" };

            try
            {
                Microsoft.Playwright.Program.Main(new[] { "install", "chromium" });
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Playwright E2E] Lưu ý cài đặt Chromium: " + ex.Message);
            }

            await TestingDatabaseInitializer.EnsureDefaultScenariosAsync(_context);

            foreach (var scenarioName in TestingDatabaseInitializer.AllScenarioNames)
            {
                var tc = await ExecuteScenarioInternalAsync(scenarioName, localBaseUrl, installBrowser: false);
                suite.TestCases.Add(tc);
            }

            await SaveTestRunToDbAsync(suite);
            return suite;
        }

        public async Task<TestCaseResult> RunSingleE2EFlowAsync(string scenarioName, string localBaseUrl)
        {
            try
            {
                Microsoft.Playwright.Program.Main(new[] { "install", "chromium" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Playwright E2E] Lưu ý cài đặt Chromium cho {scenarioName}: " + ex.Message);
            }

            await TestingDatabaseInitializer.EnsureDefaultScenariosAsync(_context);
            return await ExecuteScenarioInternalAsync(scenarioName, localBaseUrl, installBrowser: false);
        }

        private async Task<TestCaseResult> ExecuteScenarioInternalAsync(string scenarioName, string localBaseUrl, bool installBrowser)
        {
            await CleanE2ETestDataAsync();
            await EnsureE2EFixturesAsync();

            var steps = await _context.TestSteps
                .Where(s => s.ScenarioName == scenarioName)
                .OrderBy(s => s.StepOrder)
                .ToListAsync();

            var meta = GetScenarioMetadata(scenarioName);
            var testCase = new TestCaseResult
            {
                Name = meta.Title,
                Method = "Playwright E2E",
                Url = localBaseUrl.TrimEnd('/') + meta.UrlSuffix,
                Expected = meta.Expected
            };

            var sw = Stopwatch.StartNew();
            try
            {
                if (!steps.Any())
                {
                    throw new Exception($"Không tìm thấy cấu hình các bước kiểm thử cho kịch bản '{scenarioName}'.");
                }

                using var playwright = await Playwright.CreateAsync();
                await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
                var browserContext = await browser.NewContextAsync(new BrowserNewContextOptions { IgnoreHTTPSErrors = true });
                var page = await browserContext.NewPageAsync();

                await ExecuteDynamicStepsAsync(page, steps, localBaseUrl);

                testCase.Status = "Success";
                testCase.Actual = $"Hoàn tất thành công {steps.Count}/{steps.Count} bước kiểm thử Playwright.";
            }
            catch (Exception ex)
            {
                testCase.Status = "Failed";
                testCase.Actual = $"Dừng tại kịch bản '{scenarioName}': {ex.Message}";
                testCase.ErrorMessage = ex.Message + "\n" + ex.StackTrace;
            }
            finally
            {
                testCase.ResponseTimeMs = sw.ElapsedMilliseconds;
                await CleanE2ETestDataAsync();
            }

            return testCase;
        }

        /// <summary>
        /// Tạo tạm thời 2 tài khoản mẫu phục vụ kiểm thử Validation, Canvas Studio & Luyện phỏng vấn (sẽ tự dọn sạch ngay sau khi chạy xong).
        /// </summary>
        private async Task EnsureE2EFixturesAsync()
        {
            string hash = BCrypt.Net.BCrypt.HashPassword("Password123!");

            if (!await _context.Users.AnyAsync(u => u.Email == "test_e2e_fixture_user@smartcv.vn"))
            {
                _context.Users.Add(new User
                {
                    FullName = "E2E Fixture Candidate",
                    Email = "test_e2e_fixture_user@smartcv.vn",
                    PasswordHash = hash,
                    Role = "User",
                    IsLocked = false,
                    CreatedAt = DateTime.Now
                });
            }

            var fixtureCompany = await _context.Companies.FirstOrDefaultAsync(c => c.Name == "E2E Test Fixture Corp");
            if (fixtureCompany == null)
            {
                fixtureCompany = new Company
                {
                    Name = "E2E Test Fixture Corp",
                    TaxCode = "0318889999",
                    Industry = "Công nghệ thông tin",
                    Address = "TP. Hồ Chí Minh",
                    Website = "https://smartcv.local",
                    Description = "Doanh nghiệp mẫu phục vụ kiểm thử tự động E2E.",
                    LogoUrl = "/favicon.png",
                    CreatedAt = DateTime.Now
                };
                _context.Companies.Add(fixtureCompany);
                await _context.SaveChangesAsync();
            }

            if (!await _context.Users.AnyAsync(u => u.Email == "test_e2e_fixture_hr@smartcv.vn"))
            {
                _context.Users.Add(new User
                {
                    FullName = "E2E Fixture Recruiter",
                    Email = "test_e2e_fixture_hr@smartcv.vn",
                    PasswordHash = hash,
                    Phone = "0901234567",
                    AvatarUrl = "/favicon.png",
                    Role = "Recruiter",
                    CompanyID = fixtureCompany.CompanyID,
                    IsLocked = false,
                    CreatedAt = DateTime.Now
                });
            }

            await _context.SaveChangesAsync();
        }

        // Dọn dẹp toàn bộ dữ liệu sinh ra trong quá trình chạy Playwright E2E
        private async Task CleanE2ETestDataAsync()
        {
            try
            {
                var testUsers = await _context.Users.Where(u => u.Email.StartsWith("test_e2e_")).ToListAsync();
                if (testUsers.Any())
                {
                    var testUserIds = testUsers.Select(u => u.UserID).ToList();

                    // Dọn dữ liệu Luyện phỏng vấn (InterviewRuns, InterviewSessions, StudentTrackLevels)
                    var testRuns = await _context.InterviewRuns.Where(r => testUserIds.Contains(r.UserID)).ToListAsync();
                    if (testRuns.Any()) _context.InterviewRuns.RemoveRange(testRuns);

                    var testSessions = await _context.InterviewSessions.Where(s => testUserIds.Contains(s.UserID)).ToListAsync();
                    if (testSessions.Any()) _context.InterviewSessions.RemoveRange(testSessions);

                    var testLevels = await _context.StudentTrackLevels.Where(l => testUserIds.Contains(l.UserID)).ToListAsync();
                    if (testLevels.Any()) _context.StudentTrackLevels.RemoveRange(testLevels);

                    var testNotifs = await _context.Notifications.Where(n => testUserIds.Contains(n.UserID)).ToListAsync();
                    if (testNotifs.Any()) _context.Notifications.RemoveRange(testNotifs);

                    var testJoinReqs = await _context.CompanyJoinRequests.Where(jr => testUserIds.Contains(jr.UserID)).ToListAsync();
                    if (testJoinReqs.Any()) _context.CompanyJoinRequests.RemoveRange(testJoinReqs);

                    // Dọn Resumes & Canvas Documents của test user
                    var testResumes = await _context.Resumes.Where(r => testUserIds.Contains(r.UserID)).ToListAsync();
                    var testResumeIds = testResumes.Select(r => r.ResumeID).ToList();
                    if (testResumeIds.Any())
                    {
                        var canvasDocs = await _context.ResumeCanvasDocuments.Where(d => testResumeIds.Contains(d.ResumeID)).ToListAsync();
                        if (canvasDocs.Any()) _context.ResumeCanvasDocuments.RemoveRange(canvasDocs);

                        var canvasAssets = await _context.ResumeCanvasAssets.Where(a => testResumeIds.Contains(a.ResumeID)).ToListAsync();
                        if (canvasAssets.Any()) _context.ResumeCanvasAssets.RemoveRange(canvasAssets);
                    }

                    // Dọn Jobs & Applications
                    var testJobs = await _context.Jobs.Where(j => testUserIds.Contains(j.RecruiterID)).ToListAsync();
                    var testJobIds = testJobs.Select(j => j.JobID).ToList();

                    var testApps = await _context.Applications
                        .Where(a => testResumeIds.Contains(a.ResumeID) || testJobIds.Contains(a.JobID))
                        .ToListAsync();
                    if (testApps.Any()) _context.Applications.RemoveRange(testApps);

                    var testUpgrades = await _context.UpgradeRequests.Where(ur => testUserIds.Contains(ur.UserID)).ToListAsync();
                    if (testUpgrades.Any()) _context.UpgradeRequests.RemoveRange(testUpgrades);

                    if (testResumes.Any()) _context.Resumes.RemoveRange(testResumes);
                    if (testJobs.Any()) _context.Jobs.RemoveRange(testJobs);

                    // Gỡ OwnerUserID trước khi xóa Users/Companies
                    var ownedCompanies = await _context.Companies
                        .Where(c => c.OwnerUserID.HasValue && testUserIds.Contains(c.OwnerUserID.Value))
                        .ToListAsync();
                    foreach (var c in ownedCompanies) c.OwnerUserID = null;
                    await _context.SaveChangesAsync();

                    _context.Users.RemoveRange(testUsers);
                    await _context.SaveChangesAsync();
                }

                var testCompanies = await _context.Companies
                    .Where(c => c.Name.StartsWith("E2E Test Company") || c.Name == "E2E Test Fixture Corp")
                    .ToListAsync();
                if (testCompanies.Any())
                {
                    _context.Companies.RemoveRange(testCompanies);
                    await _context.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Playwright E2E] Lưu ý dọn dẹp dữ liệu E2E: " + ex.Message);
            }
        }

        public async Task SaveTestRunToDbAsync(TestSuiteResult suiteResult)
        {
            if (suiteResult == null || suiteResult.TestCases.Count == 0) return;

            int total = suiteResult.TestCases.Count;
            int passed = suiteResult.TestCases.Count(tc => tc.Status == "Success");
            int failed = total - passed;
            long avgResponseTime = total > 0 ? (long)suiteResult.TestCases.Average(tc => tc.ResponseTimeMs) : 0;

            var testRun = new TestRun
            {
                ExecutionTime = DateTime.Now,
                SuiteName = suiteResult.SuiteName,
                TotalCases = total,
                PassedCases = passed,
                FailedCases = failed,
                AvgResponseTimeMs = avgResponseTime,
                Details = suiteResult.TestCases.Select(tc => new TestCaseDetail
                {
                    Name = tc.Name,
                    Method = tc.Method,
                    Url = tc.Url,
                    Status = tc.Status,
                    ResponseTimeMs = tc.ResponseTimeMs,
                    ExpectedResult = tc.Expected,
                    ActualResult = tc.Actual,
                    ErrorMessage = tc.ErrorMessage
                }).ToList()
            };

            _context.TestRuns.Add(testRun);
            await _context.SaveChangesAsync();
        }

        public async Task<List<TestRun>> GetTestHistoryAsync()
        {
            return await _context.TestRuns
                .Include(tr => tr.Details)
                .OrderByDescending(tr => tr.ExecutionTime)
                .ToListAsync();
        }

        public async Task<bool> DeleteTestRunAsync(int testRunId)
        {
            var run = await _context.TestRuns.FindAsync(testRunId);
            if (run == null) return false;

            _context.TestRuns.Remove(run);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
