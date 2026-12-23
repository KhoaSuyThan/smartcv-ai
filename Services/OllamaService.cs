using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Dịch vụ kết nối và suy luận trực tiếp với Ollama Local AI Engine
    /// Hỗ trợ nạp mô hình Qwen 2.5 cục bộ không tốn chi phí Token
    /// </summary>
    public class OllamaService : IOllamaService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<OllamaService> _logger;
        private readonly bool _isEnabled;
        private readonly IOllamaConcurrencyGate? _concurrencyGate;
        private static string? _cachedModel = null;
        private static DateTime _lastModelCheck = DateTime.MinValue;
        private static readonly string[] PriorityModels = new[]
        {
            "qwen2.5:3b",
            "qwen2.5:1.5b",
            "qwen2.5-coder:7b",
            "qwen2.5:7b",
            "llama3.1:8b",
            "deepseek-r1:7b"
        };

        public OllamaService(
            IHttpClientFactory httpClientFactory,
            ILogger<OllamaService> logger,
            IConfiguration? configuration = null,
            IOllamaConcurrencyGate? concurrencyGate = null)
        {
            _httpClient = httpClientFactory.CreateClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(180); // Đảm bảo đủ thời gian cho tác vụ suy luận LLM
            // Cờ bật/tắt Ollama Local (false khi triển khai VPS yếu để bỏ qua độ trễ ping 5s)
            _isEnabled = configuration?.GetValue<bool>("Ollama:Enabled", true) ?? true;
            // OPS-01: Đọc URL Ollama từ cấu hình tập trung (Ollama:BaseUrl, mặc định http://127.0.0.1:11434)
            var baseUrl = AppRuntimeHelper.GetOllamaBaseUrl(configuration).TrimEnd('/') + "/";
            _httpClient.BaseAddress = new Uri(baseUrl);
            _logger = logger;
            _concurrencyGate = concurrencyGate;
        }

        private async Task<IDisposable?> AcquireSlotOrThrowAsync(CancellationToken ct)
        {
            if (_concurrencyGate == null) return null;
            var lease = await _concurrencyGate.TryAcquireAsync(ct);
            if (lease == null)
            {
                throw new TimeoutException(
                    $"Ollama Local đang quá tải (đạt giới hạn {_concurrencyGate.MaxConcurrentRequests} luồng song song).");
            }
            return lease;
        }

        public async Task<bool> IsAvailableAsync()
        {
            if (!_isEnabled) return false;
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var res = await _httpClient.GetAsync("api/tags", cts.Token);
                return res.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[OllamaService] Kiểm tra IsAvailableAsync thất bại: {Message}", ex.Message);
                return false;
            }
        }

        public async Task<List<string>> GetInstalledModelsAsync()
        {
            if (!_isEnabled) return new List<string>();
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var res = await _httpClient.GetAsync("api/tags", cts.Token);
                if (!res.IsSuccessStatusCode) return new List<string>();

                string jsonStr = await res.Content.ReadAsStringAsync(cts.Token);
                var data = JObject.Parse(jsonStr);
                var modelsArr = data["models"] as JArray;
                if (modelsArr == null || !modelsArr.Any()) return new List<string>();

                return modelsArr
                    .Select(m => m["name"]?.ToString())
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Select(n => n!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[OllamaService] Không thể đọc danh sách model đã cài: {Message}", ex.Message);
                return new List<string>();
            }
        }

        public async Task<List<string>> GetLoadedModelsAsync()
        {
            if (!_isEnabled) return new List<string>();
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                var res = await _httpClient.GetAsync("api/ps", cts.Token);
                if (!res.IsSuccessStatusCode) return new List<string>();

                string jsonStr = await res.Content.ReadAsStringAsync(cts.Token);
                var data = JObject.Parse(jsonStr);
                var modelsArr = data["models"] as JArray;
                if (modelsArr == null || !modelsArr.Any()) return new List<string>();

                return modelsArr
                    .Select(m => m["name"]?.ToString())
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Select(n => n!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogDebug("[OllamaService] Không thể đọc /api/ps: {Message}", ex.Message);
                return new List<string>();
            }
        }

        public async Task<string?> GetActiveModelAsync()
        {
            if (!_isEnabled) return null;
            // Cache model name trong 2 phút để giảm tải truy vấn lặp lại
            if (_cachedModel != null && (DateTime.Now - _lastModelCheck).TotalMinutes < 2)
            {
                return _cachedModel;
            }

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(6));
                var res = await _httpClient.GetAsync("api/tags", cts.Token);
                if (!res.IsSuccessStatusCode) return null;

                string jsonStr = await res.Content.ReadAsStringAsync();
                var data = JObject.Parse(jsonStr);
                var modelsArr = data["models"] as JArray;
                if (modelsArr == null || !modelsArr.Any()) return null;

                var installedModels = modelsArr
                    .Select(m => m["name"]?.ToString())
                    .Where(n => !string.IsNullOrEmpty(n))
                    .Select(n => n!.ToLower().Trim())
                    .ToList();

                // Lựa chọn theo thứ tự ưu tiên cấu hình
                foreach (var pref in PriorityModels)
                {
                    var found = installedModels.FirstOrDefault(m => m == pref || m.StartsWith(pref + ":") || m.StartsWith(pref));
                    if (found != null)
                    {
                        _cachedModel = found;
                        _lastModelCheck = DateTime.Now;
                        _logger.LogInformation("[OllamaService] Đã chọn mô hình suy luận: {Model}", _cachedModel);
                        return _cachedModel;
                    }
                }

                // Nếu không có model ưu tiên, lấy model đầu tiên có sẵn
                _cachedModel = installedModels.First();
                _lastModelCheck = DateTime.Now;
                return _cachedModel;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[OllamaService] Không thể kết nối lấy danh sách model: {Message}", ex.Message);
                return null;
            }
        }

        public async Task<string> GenerateJsonAsync(string prompt, string? systemInstruction = null, double temperature = 0.15, int timeoutSeconds = 45)
        {
            string? model = await GetActiveModelAsync();
            if (string.IsNullOrEmpty(model))
            {
                throw new InvalidOperationException("Ollama không khả dụng hoặc chưa tải mô hình nào.");
            }

            var requestBody = new
            {
                model = model,
                system = systemInstruction ?? "You are an expert technical interviewer. Output valid JSON only.",
                prompt = prompt,
                format = "json",
                stream = false,
                keep_alive = "30m", // Giữ model trong GPU VRAM 30 phút, chống trễ do nạp lại weights từ đĩa
                options = new
                {
                    temperature = temperature,
                    top_p = 0.9,
                    num_ctx = 4096,
                    num_predict = 1024 // Đảm bảo đủ trọn vẹn 1024 token sinh schema JSON STAR + English Polishing mà không bao giờ bị cắt cụt đuôi
                }
            };

            var sw = Stopwatch.StartNew();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            using var slotLease = await AcquireSlotOrThrowAsync(cts.Token);
            var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            var res = await _httpClient.PostAsync("api/generate", content, cts.Token);
            res.EnsureSuccessStatusCode();

            string raw = await res.Content.ReadAsStringAsync();
            sw.Stop();
            var parsed = JObject.Parse(raw);
            string responseText = parsed["response"]?.ToString() ?? string.Empty;
            int promptTok = parsed["prompt_eval_count"]?.Value<int?>() ?? Math.Max(1, (prompt?.Length ?? 0) / 4);
            int compTok = parsed["eval_count"]?.Value<int?>() ?? Math.Max(0, responseText.Length / 4);
            LlmTelemetryContext.RecordUsage("ollama", model, promptTok, compTok, (int)sw.ElapsedMilliseconds, true);

            return responseText.Trim();
        }

        /// <summary>
        /// Sinh phản hồi JSON theo danh sách mô hình ưu tiên (ví dụ smartcv-ats-3b QLoRA -> fallback qwen2.5:3b)
        /// đồng thời đo chính xác thời gian phản hồi thực tế phục vụ Telemetry minh bạch.
        /// </summary>
        public async Task<OllamaGenerationResult> GenerateJsonWithPreferredModelAsync(
            IEnumerable<string> preferredModels,
            string prompt,
            string? systemInstruction = null,
            double temperature = 0.1,
            int timeoutSeconds = 90)
        {
            var installed = await GetInstalledModelsAsync();
            if (!installed.Any())
            {
                throw new InvalidOperationException("Ollama cục bộ không khả dụng hoặc chưa cài đặt mô hình nào.");
            }

            string? chosenModel = null;
            var installedLower = installed.Select(m => new { Original = m, Lower = m.ToLowerInvariant().Trim() }).ToList();

            foreach (var rawPref in preferredModels ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(rawPref)) continue;
                string pref = rawPref.ToLowerInvariant().Trim();
                var matched = installedLower.FirstOrDefault(m =>
                    m.Lower == pref ||
                    m.Lower.StartsWith(pref + ":") ||
                    m.Lower.StartsWith(pref));
                if (matched != null)
                {
                    chosenModel = matched.Original;
                    break;
                }
            }

            // Fallback sang model mặc định theo PriorityModels nếu không tìm thấy model chỉ định
            chosenModel ??= await GetActiveModelAsync() ?? installed.First();

            // Đồng bộ chuẩn ChatML (/api/chat) khớp 100% định dạng huấn luyện QLoRA của smartcv-ats-3b (evaluate_ats_rq2.py)
            var messages = new List<object>();
            if (!string.IsNullOrWhiteSpace(systemInstruction))
            {
                messages.Add(new { role = "system", content = systemInstruction });
            }
            messages.Add(new { role = "user", content = prompt });

            var payload = new Dictionary<string, object>
            {
                ["model"] = chosenModel,
                ["messages"] = messages,
                ["format"] = "json",
                ["stream"] = false,
                ["keep_alive"] = "30m",
                ["options"] = new
                {
                    temperature = temperature,
                    top_p = 0.9,
                    repeat_penalty = 1.05,
                    num_ctx = 4096,
                    num_predict = 1000
                }
            };

            var sw = Stopwatch.StartNew();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            using var slotLease = await AcquireSlotOrThrowAsync(cts.Token);
            var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
            var res = await _httpClient.PostAsync("api/chat", content, cts.Token);
            res.EnsureSuccessStatusCode();

            string raw = await res.Content.ReadAsStringAsync(cts.Token);
            sw.Stop();

            var parsed = JObject.Parse(raw);
            string responseText = (parsed["message"]?["content"]?.ToString()
                ?? parsed["response"]?.ToString()
                ?? string.Empty).Trim();
            int promptTok = parsed["prompt_eval_count"]?.Value<int?>() ?? Math.Max(1, (prompt?.Length ?? 0) / 4);
            int compTok = parsed["eval_count"]?.Value<int?>() ?? Math.Max(0, responseText.Length / 4);
            LlmTelemetryContext.RecordUsage("ollama", chosenModel, promptTok, compTok, (int)sw.ElapsedMilliseconds, true);

            _logger.LogInformation(
                "[OllamaService] Deep JSON ChatML inference hoàn tất với model {Model} trong {LatencyMs}ms ({PromptTok}/{CompTok} tokens)",
                chosenModel,
                sw.ElapsedMilliseconds,
                promptTok,
                compTok);

            return new OllamaGenerationResult
            {
                RawResponse = responseText,
                ModelUsed = chosenModel,
                LatencyMs = sw.ElapsedMilliseconds,
                PromptTokens = promptTok,
                CompletionTokens = compTok
            };
        }

        public async Task<string> GenerateTextAsync(string prompt, string? systemInstruction = null, double temperature = 0.7, int timeoutSeconds = 45)
        {
            string? model = await GetActiveModelAsync();
            if (string.IsNullOrEmpty(model))
            {
                throw new InvalidOperationException("Ollama không khả dụng hoặc chưa tải mô hình nào.");
            }

            var requestBody = new
            {
                model = model,
                system = systemInstruction ?? "You are a professional hiring manager and interviewer.",
                prompt = prompt,
                stream = false,
                keep_alive = "30m", // Giữ model trong GPU VRAM 30 phút, chống trễ do nạp lại weights từ đĩa
                options = new
                {
                    temperature = temperature,
                    top_p = 0.9,
                    num_ctx = 4096,
                    num_predict = 350 // Giới hạn token đầu ra cho câu hỏi/nhận xét súc tích, giảm độ trễ
                }
            };

            var sw = Stopwatch.StartNew();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            using var slotLease = await AcquireSlotOrThrowAsync(cts.Token);
            var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            var res = await _httpClient.PostAsync("api/generate", content, cts.Token);
            res.EnsureSuccessStatusCode();

            string raw = await res.Content.ReadAsStringAsync();
            sw.Stop();
            var parsed = JObject.Parse(raw);
            string responseText = (parsed["response"]?.ToString() ?? string.Empty).Trim();
            int promptTok = parsed["prompt_eval_count"]?.Value<int?>() ?? Math.Max(1, (prompt?.Length ?? 0) / 4);
            int compTok = parsed["eval_count"]?.Value<int?>() ?? Math.Max(0, responseText.Length / 4);
            LlmTelemetryContext.RecordUsage("ollama", model, promptTok, compTok, (int)sw.ElapsedMilliseconds, true);
            return responseText;
        }

        /// <summary>
        /// Sinh thư xin việc Cover Letter chuẩn mực theo CV, JD và phong cách giọng văn
        /// Áp dụng cơ chế kiểm soát PII và chống ảo giác (Hallucination Guardrail)
        /// </summary>
        public async Task<string> GenerateCoverLetterAsync(
            string resumeContext,
            string jobDescription,
            string tone,
            string? targetJobTitle = null,
            string? companyName = null,
            string? candidateName = null,
            string? recipientName = null)
        {
            string? model = await GetActiveModelAsync();
            if (string.IsNullOrEmpty(model))
            {
                throw new InvalidOperationException("Ollama không khả dụng hoặc chưa nạp mô hình nào.");
            }

            // Chuẩn hóa định hướng phong cách văn phong & giới hạn độ dài nghiêm ngặt
            string toneInstruction = (tone?.ToLower().Trim()) switch
            {
                "concise" => "PHONG CÁCH SIÊU NGẮN GỌN & SÚC TÍCH: Độ dài BẮT BUỘC chỉ từ 120 - 180 từ (khoảng 2 đoạn ngắn). Đi thẳng vào vấn đề, nêu 1-2 năng lực/dự án then chốt giải quyết đúng bài toán trong JD. Cấm viết dông dài, cấm viết kín trang A4.",
                "confident" => "PHONG CÁCH TỰ TIN & QUYẾT ĐOÁN: Độ dài vừa vặn khoảng 220 - 260 từ. Nhấn mạnh thành tựu số liệu thực tế, năng lực giải quyết vấn đề và giá trị bạn sẽ đóng góp cho công ty.",
                "creative" => "PHONG CÁCH NĂNG ĐỘNG & SÁNG TẠO: Độ dài vừa vặn khoảng 220 - 270 từ. Thể hiện nhiệt huyết, góc nhìn đổi mới và sự hào hứng với sản phẩm/văn hóa của doanh nghiệp.",
                _ => "PHONG CÁCH CHUYÊN NGHIỆP & CHUẨN MỰC: Độ dài khoảng 230 - 280 từ (3 đoạn văn cân đối). Chuẩn mực, lịch thiệp, tôn trọng tổ chức, làm nổi bật kinh nghiệm và tinh thần trách nhiệm."
            };

            string candidateHeader = !string.IsNullOrWhiteSpace(candidateName) ? candidateName : "Ứng viên";
            string recipientHeader = !string.IsNullOrWhiteSpace(recipientName) ? recipientName : "Ban Tuyển Dụng / Bộ phận Nhân sự";
            string companyHeader = !string.IsNullOrWhiteSpace(companyName) ? companyName : "Quý Công ty";
            string jobTitleHeader = !string.IsNullOrWhiteSpace(targetJobTitle) ? targetJobTitle : "vị trí đang ứng tuyển";

            string systemInstruction = @"Bạn là chuyên gia tư vấn nghề nghiệp và biên soạn thư ứng tuyển (Cover Letter) hàng đầu.
NHIỆM VỤ: Hãy viết một bức Thư Xin Việc (Cover Letter) hoàn chỉnh bằng TIẾNG VIỆT, chuyên nghiệp, thuyết phục và truyền cảm hứng.

QUY TẮC BẮT BUỘC (CRITICAL RULES):
1. BẮT ĐẦU THẲNG TỪ LỜI CHÀO: Dòng đầu tiên BẮT BUỘC phải là lời chào trực tiếp, ví dụ: 'Kính gửi Ban Tuyển dụng " + companyHeader + @",' hoặc 'Kính gửi Bộ phận Tuyển dụng,'. TUYỆT ĐỐI KHÔNG sinh tiêu đề đầu thư như '**Thư Xin Việc**', 'Cover Letter', '# Thư Xin Việc'.
2. TUYỆT ĐỐI KHÔNG DÙNG KÝ TỰ PHÂN CÁCH HOẶC ĐỊNH DẠNG RÁC: CẤM sinh các ký tự gạch ngang như '---', '***', '___'. CẤM bọc lời chào hoặc các đoạn văn trong cặp dấu '**...**'. Toàn bộ nội dung phải là văn bản sạch chuẩn tài liệu.
3. CHỐNG ẢO GIÁC (NO HALLUCINATIONS): Chỉ sử dụng dữ liệu kinh nghiệm, kỹ năng và dự án CÓ THẬT trong hồ sơ CV được cung cấp. TUYỆT ĐỐI KHÔNG tự bịa số liệu, công ty cũ hay thành tích mà ứng viên không có.
4. TUÂN THỦ NGHIÊM NGẶT GIỚI HẠN ĐỘ DÀI THEO PHONG CÁCH: Đặc biệt với phong cách 'Ngắn gọn', chỉ viết 120 - 180 từ, đi thẳng vào năng lực trọng tâm, tuyệt đối không viết tràn lan thành cả trang A4.
5. ĐỊNH DẠNG: Trả về trực tiếp nội dung bức thư dạng văn bản sạch, không bọc trong khối ```markdown hay giải thích ngoài lề.";

            var promptBuilder = new StringBuilder();
            promptBuilder.AppendLine($"HỌ TÊN ỨNG VIÊN: {candidateHeader}");
            promptBuilder.AppendLine($"NGƯỜI NHẬN: {recipientHeader}");
            promptBuilder.AppendLine($"CÔNG TY ỨNG TUYỂN: {companyHeader}");
            promptBuilder.AppendLine($"VỊ TRÍ ỨNG TUYỂN: {jobTitleHeader}");
            promptBuilder.AppendLine($"PHONG CÁCH YÊU CẦU: {toneInstruction}");
            promptBuilder.AppendLine();
            promptBuilder.AppendLine("=== MÔ TẢ CÔNG VIỆC (JD) ===");
            promptBuilder.AppendLine(!string.IsNullOrWhiteSpace(jobDescription) ? jobDescription.Trim() : "Không có mô tả chi tiết, hãy tập trung vào các điểm mạnh nổi trội trong CV.");
            promptBuilder.AppendLine();
            promptBuilder.AppendLine("=== HỒ SƠ ỨNG VIÊN (CV) ===");
            promptBuilder.AppendLine(!string.IsNullOrWhiteSpace(resumeContext) ? resumeContext.Trim() : "Không có hồ sơ sẵn, hãy viết khung thư xin việc chuẩn.");

            var requestBody = new
            {
                model = model,
                system = systemInstruction,
                prompt = promptBuilder.ToString(),
                stream = false,
                keep_alive = "30m",
                options = new
                {
                    temperature = 0.35,
                    top_p = 0.9,
                    num_ctx = 2048, // Tối ưu kích thước context vừa đủ để tăng tốc độ xử lý Attention
                    num_predict = 550 // Khoảng 300-380 từ tiếng Việt, vừa chuẩn 1 trang giấy A4 và sinh chỉ mất ~25-35 giây
                }
            };

            _logger.LogInformation("[OllamaService] Bắt đầu gửi yêu cầu sinh Cover Letter tới model: {Model}", model);
            var sw = Stopwatch.StartNew();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(120)); // Cho phép tối đa 2 phút, chống ngắt giữa chừng
            using var slotLease = await AcquireSlotOrThrowAsync(cts.Token);
            var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            var res = await _httpClient.PostAsync("api/generate", content, cts.Token);
            res.EnsureSuccessStatusCode();

            string raw = await res.Content.ReadAsStringAsync();
            sw.Stop();
            var parsed = JObject.Parse(raw);
            string responseText = (parsed["response"]?.ToString() ?? string.Empty).Trim();
            int promptTok = parsed["prompt_eval_count"]?.Value<int?>() ?? Math.Max(1, promptBuilder.Length / 4);
            int compTok = parsed["eval_count"]?.Value<int?>() ?? Math.Max(0, responseText.Length / 4);
            LlmTelemetryContext.RecordUsage("ollama", model, promptTok, compTok, (int)sw.ElapsedMilliseconds, true);
            _logger.LogInformation("[OllamaService] Đã sinh xong thư Cover Letter ({Length} ký tự, {PromptTok}/{CompTok} tokens)", responseText.Length, promptTok, compTok);
            return responseText;
        }

        /// <summary>
        /// Nạp trước model vào GPU VRAM ngay khi người dùng bước vào phòng phỏng vấn
        /// Giúp triệt tiêu hoàn toàn thời gian chờ khởi động model khi gửi câu trả lời
        /// </summary>
        public async Task PreloadModelAsync(string keepAlive = "5m", string? preferredModel = null)
        {
            if (!_isEnabled) return;
            try
            {
                // Ưu tiên nạp đúng model Admin cấu hình trên /Admin/GeminiConfig thay vì đoán mặc định
                string? model = !string.IsNullOrWhiteSpace(preferredModel)
                    ? preferredModel.Trim()
                    : await GetActiveModelAsync();
                if (string.IsNullOrEmpty(model)) return;

                var requestBody = new
                {
                    model = model,
                    keep_alive = keepAlive
                };

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");
                var res = await _httpClient.PostAsync("api/generate", content, cts.Token);
                if (res.IsSuccessStatusCode)
                {
                    _logger.LogInformation("[OllamaService] Đã preload trước model {Model} vào GPU VRAM (keep_alive: {KeepAlive})", model, keepAlive);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[OllamaService] Không thể preload model: {Message}", ex.Message);
            }
        }

        /// <summary>
        /// Giải phóng model khỏi GPU VRAM ngay lập tức khi hoàn thành phỏng vấn hoặc rời khỏi phòng
        /// </summary>
        public async Task UnloadModelAsync()
        {
            if (!_isEnabled) return;
            try
            {
                string? model = await GetActiveModelAsync();
                if (string.IsNullOrEmpty(model)) return;

                var requestBody = new
                {
                    model = model,
                    keep_alive = 0
                };

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");
                var res = await _httpClient.PostAsync("api/generate", content, cts.Token);
                if (res.IsSuccessStatusCode)
                {
                    _logger.LogInformation("[OllamaService] Đã unload và giải phóng model {Model} khỏi GPU VRAM", model);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[OllamaService] Không thể unload model: {Message}", ex.Message);
            }
        }
    }
}
