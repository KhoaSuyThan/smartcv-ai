using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Dịch vụ điều phối AI Đa nhà cung cấp (Multi-Provider AI Gateway):
    /// Hỗ trợ chạy song song giữa Local Ollama và 5 Cloud API (Google Gemini Free, Groq Free, DeepSeek, xAI Grok, Anthropic Claude).
    /// Giữ tên lớp GeminiService để tương thích 100% với DI container và toàn bộ Controller hiện hữu.
    /// </summary>
    public class GeminiService : IAIService
    {
        private readonly AppDbContext _context;
        private readonly HttpClient _httpClient;
        private readonly IEncryptionService _encryptionService;
        private readonly IConfiguration? _configuration;

        private const string OllamaBaseUrl = "http://127.0.0.1:11434";
        private const string FastApiBaseUrl = "http://127.0.0.1:8000";

        public GeminiService(AppDbContext context, IHttpClientFactory httpClientFactory, IEncryptionService encryptionService, IConfiguration? configuration = null)
        {
            _context = context;
            _httpClient = httpClientFactory.CreateClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(120);
            _encryptionService = encryptionService;
            _configuration = configuration;
        }

        public async Task<string> GenerateContent(string prompt, bool isPro = false, string? systemInstruction = null, double? temperature = null, bool responseJson = false)
        {
            if (string.IsNullOrWhiteSpace(prompt)) return "Nội dung yêu cầu trống.";

            var config = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
            if (config == null)
            {
                Console.WriteLine("CRITICAL ERROR: GeminiConfigs record is NULL in Database!");
                return "Lỗi: Hệ thống chưa có cấu hình AI trong cơ sở dữ liệu!";
            }

            // Phân tách chính xác Provider và Model ID (tự động nâng cấp nếu DB cũ vẫn lưu model đã tắt)
            string rawModelSpec = isPro ? (config.ProModelName ?? "gemini::gemini-3.8-flash") : (config.ModelName ?? "gemini::gemini-3.5-flash-lite");
            string normalizedSpec = AiProviderCatalog.NormalizeRetiredModel(rawModelSpec, isPro);
            var selection = AiProviderCatalog.ParseModelSpec(normalizedSpec, isPro);

            double selectedTemp = temperature ?? (isPro ? config.ProTemperature : config.Temperature);
            int selectedMaxTokens = isPro ? config.ProMaxOutputTokens : config.MaxOutputTokens;
            string finalSystemInstruction = systemInstruction ?? config.SystemInstruction ?? "Bạn là trợ lý ảo hỗ trợ tạo CV chuyên nghiệp.";

            // Nhánh chạy cục bộ 100% qua Ollama Local (không cần API key ngoài, 0 dữ liệu rời máy)
            if (selection.Provider == AiProviderCatalog.Ollama)
            {
                return await CallOllamaLocalAsync(selection.ModelId, finalSystemInstruction, prompt, selectedTemp, selectedMaxTokens, responseJson);
            }

            // PII Privacy Gate: bắt buộc che Email, SĐT, DOB, CCCD, URL MXH trước khi gửi ra Cloud API
            string cloudSafePrompt = PiiRedactionGuard.SanitizeForCloud(prompt);

            string apiKey = ResolveDecryptedApiKey(config, selection.Provider);
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                string providerDisplay = AiProviderCatalog.GetDisplayName(selection.Provider);
                Console.WriteLine($"CRITICAL ERROR: {providerDisplay} API Key is NULL in Database!");
                return $"Lỗi: Hệ thống chưa cấu hình {providerDisplay} API Key!";
            }

            // Chuẩn hóa giới hạn maxTokens an toàn theo từng hãng
            selectedMaxTokens = AdjustMaxTokensForProvider(selection.Provider, selectedMaxTokens);

            // PERF-04: Giảm số lần retry & backoff ngắn (1s -> 2s, trần Retry-After <= 5s) tránh treo HTTP request 75-120s
            int maxRetries = 3;
            int delayMs = 1000;

            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    using var requestMsg = BuildProviderHttpRequest(
                        selection.Provider,
                        selection.ModelId,
                        apiKey,
                        finalSystemInstruction,
                        cloudSafePrompt,
                        selectedTemp,
                        selectedMaxTokens,
                        responseJson);

                    using var response = await _httpClient.SendAsync(requestMsg);
                    string responseString = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                    {
                        string? extracted = ExtractReplyText(selection.Provider, responseString);
                        return string.IsNullOrWhiteSpace(extracted)
                            ? "AI không thể tạo nội dung cho yêu cầu này."
                            : extracted;
                    }

                    // Xử lý Rate Limit (429) hoặc Dịch vụ quá tải (503 / 529 Anthropic Overloaded)
                    if (response.StatusCode == HttpStatusCode.TooManyRequests ||
                        response.StatusCode == HttpStatusCode.ServiceUnavailable ||
                        (int)response.StatusCode == 529)
                    {
                        int exactDelayMs = Math.Clamp(ExtractRetryDelayMs(response, responseString, delayMs), 500, 5000);
                        Console.WriteLine($"[{AiProviderCatalog.GetDisplayName(selection.Provider)} Error] {response.StatusCode}. Thử lại {i + 1}/{maxRetries} sau {exactDelayMs}ms...");
                        if (i < maxRetries - 1)
                        {
                            await Task.Delay(exactDelayMs);
                            delayMs = Math.Min(delayMs * 2, 5000);
                            continue;
                        }
                    }

                    Console.WriteLine($"[{AiProviderCatalog.GetDisplayName(selection.Provider)} API Error] {response.StatusCode}: {responseString}");
                    return $"Lỗi API ({AiProviderCatalog.GetDisplayName(selection.Provider)}): {response.StatusCode}";
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[{AiProviderCatalog.GetDisplayName(selection.Provider)} Exception]: {ex.Message}");
                    if (i < maxRetries - 1)
                    {
                        await Task.Delay(Math.Min(delayMs, 5000));
                        delayMs = Math.Min(delayMs * 2, 5000);
                        continue;
                    }
                    return $"Lỗi kết nối hệ thống AI ({AiProviderCatalog.GetDisplayName(selection.Provider)})!";
                }
            }

            return "Lỗi kết nối hệ thống AI sau nhiều lần thử!";
        }

        /// <summary>
        /// Kiểm tra trực tiếp API Key & kết nối của một nhà cung cấp (dùng cho nút Test Key trên trang Admin).
        /// </summary>
        public async Task<AiConnectionTestResult> TestProviderConnectionAsync(string provider, string? rawApiKey = null, string? modelId = null)
        {
            var sw = Stopwatch.StartNew();
            string normalizedProvider = (provider ?? string.Empty).Trim().ToLowerInvariant();
            if (!AiProviderCatalog.IsValidProvider(normalizedProvider))
            {
                return new AiConnectionTestResult
                {
                    Success = false,
                    Provider = normalizedProvider,
                    Message = $"Nhà cung cấp '{provider}' không hợp lệ."
                };
            }

            string targetModel = string.IsNullOrWhiteSpace(modelId)
                ? AiProviderCatalog.GetDefaultTestModel(normalizedProvider)
                : AiProviderCatalog.ParseModelSpec(modelId, false).ModelId;

            // Trường hợp Local Ollama: ping /api/tags kiểm tra trạng thái service và danh sách model đã cài
            if (normalizedProvider == AiProviderCatalog.Ollama)
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    using var res = await _httpClient.GetAsync($"{OllamaBaseUrl}/api/tags", cts.Token);
                    sw.Stop();
                    if (!res.IsSuccessStatusCode)
                    {
                        return new AiConnectionTestResult
                        {
                            Success = false,
                            Provider = normalizedProvider,
                            ModelId = targetModel,
                            LatencyMs = sw.ElapsedMilliseconds,
                            Message = $"Ollama Local phản hồi lỗi HTTP {(int)res.StatusCode}."
                        };
                    }

                    string body = await res.Content.ReadAsStringAsync();
                    var json = JObject.Parse(body);
                    var models = (json["models"] as JArray)?
                        .Select(m => m["name"]?.ToString())
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                        .ToList() ?? new List<string?>();

                    bool hasTarget = models.Any(m => string.Equals(m, targetModel, StringComparison.OrdinalIgnoreCase) ||
                                                     (m != null && m.StartsWith(targetModel + ":", StringComparison.OrdinalIgnoreCase)));

                    string modelListText = models.Count > 0 ? string.Join(", ", models.Take(5)) : "chưa có model nào";
                    return new AiConnectionTestResult
                    {
                        Success = models.Count > 0,
                        Provider = normalizedProvider,
                        ModelId = targetModel,
                        LatencyMs = sw.ElapsedMilliseconds,
                        Message = hasTarget
                            ? $"Ollama Local đang chạy ổn định và đã sẵn sàng model '{targetModel}'."
                            : $"Ollama Local đang chạy ({modelListText}), nhưng chưa thấy model '{targetModel}'.",
                        ReplyPreview = modelListText
                    };
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    return new AiConnectionTestResult
                    {
                        Success = false,
                        Provider = normalizedProvider,
                        ModelId = targetModel,
                        LatencyMs = sw.ElapsedMilliseconds,
                        Message = $"Không kết nối được Ollama Local tại {OllamaBaseUrl} ({ex.Message})."
                    };
                }
            }

            // Các hãng Cloud: ưu tiên key người dùng đang gõ trên form; nếu trống thì lấy key đã lưu trong DB
            string effectiveKey = (rawApiKey ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(effectiveKey))
            {
                var config = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
                if (config != null)
                {
                    effectiveKey = ResolveDecryptedApiKey(config, normalizedProvider);
                }
            }

            if (string.IsNullOrWhiteSpace(effectiveKey))
            {
                return new AiConnectionTestResult
                {
                    Success = false,
                    Provider = normalizedProvider,
                    ModelId = targetModel,
                    Message = $"Vui lòng nhập {AiProviderCatalog.GetDisplayName(normalizedProvider)} API Key trước khi kiểm tra."
                };
            }

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                using var req = BuildProviderHttpRequest(
                    normalizedProvider,
                    targetModel,
                    effectiveKey,
                    "Bạn là công cụ kiểm tra kết nối API.",
                    "Trả lời ngắn gọn đúng 2 từ: Ket noi OK",
                    temperature: 0.0,
                    maxTokens: 24,
                    responseJson: false);

                using var res = await _httpClient.SendAsync(req, cts.Token);
                string body = await res.Content.ReadAsStringAsync();
                sw.Stop();

                if (res.IsSuccessStatusCode)
                {
                    string? reply = ExtractReplyText(normalizedProvider, body);
                    return new AiConnectionTestResult
                    {
                        Success = true,
                        Provider = normalizedProvider,
                        ModelId = targetModel,
                        LatencyMs = sw.ElapsedMilliseconds,
                        Message = $"Kết nối {AiProviderCatalog.GetDisplayName(normalizedProvider)} thành công ({sw.ElapsedMilliseconds} ms).",
                        ReplyPreview = string.IsNullOrWhiteSpace(reply) ? "OK" : reply.Trim()
                    };
                }

                string detail = ExtractErrorMessage(body);
                return new AiConnectionTestResult
                {
                    Success = false,
                    Provider = normalizedProvider,
                    ModelId = targetModel,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = $"HTTP {(int)res.StatusCode} ({res.StatusCode}): {detail}"
                };
            }
            catch (TaskCanceledException)
            {
                sw.Stop();
                return new AiConnectionTestResult
                {
                    Success = false,
                    Provider = normalizedProvider,
                    ModelId = targetModel,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = $"Hết thời gian chờ phản hồi từ {AiProviderCatalog.GetDisplayName(normalizedProvider)} (> 20 giây)."
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                return new AiConnectionTestResult
                {
                    Success = false,
                    Provider = normalizedProvider,
                    ModelId = targetModel,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = $"Lỗi kết nối: {ex.Message}"
                };
            }
        }

        public async Task<float[]> GenerateEmbeddingAsync(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Array.Empty<float>();

            try
            {
                var config = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
                string decryptedApiKey = config != null && !string.IsNullOrEmpty(config.ApiKey)
                    ? _encryptionService.Decrypt(config.ApiKey)
                    : string.Empty;

                // Nếu chưa cấu hình Gemini API Key, tự động fallback sang FastAPI Local Embedding (MiniLM-L12-v2 384-dim)
                if (string.IsNullOrWhiteSpace(decryptedApiKey))
                {
                    return await GenerateLocalEmbeddingAsync(text);
                }

                string url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-001:embedContent?key={decryptedApiKey}";
                var requestBody = new
                {
                    content = new
                    {
                        parts = new[] { new { text = text } }
                    }
                };

                var json = JsonConvert.SerializeObject(requestBody);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var response = await _httpClient.PostAsync(url, content);
                var responseString = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    dynamic? result = JsonConvert.DeserializeObject(responseString);
                    if (result?.embedding?.values != null)
                    {
                        var values = new List<float>();
                        foreach (var val in result.embedding.values)
                        {
                            values.Add((float)val);
                        }
                        return values.ToArray();
                    }
                }

                Console.WriteLine($"Embedding API Error: {responseString}");
                return await GenerateLocalEmbeddingAsync(text);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Embedding Exception: {ex.Message}");
                return Array.Empty<float>();
            }
        }

        public async Task<List<float[]>> GenerateEmbeddingsAsync(List<string> texts)
        {
            if (texts == null || texts.Count == 0) return new List<float[]>();

            try
            {
                var config = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
                string decryptedApiKey = config != null && !string.IsNullOrEmpty(config.ApiKey)
                    ? _encryptionService.Decrypt(config.ApiKey)
                    : string.Empty;

                if (string.IsNullOrWhiteSpace(decryptedApiKey))
                {
                    var localList = new List<float[]>();
                    foreach (var t in texts)
                    {
                        localList.Add(await GenerateLocalEmbeddingAsync(t));
                    }
                    return localList;
                }

                string url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-001:batchEmbedContents?key={decryptedApiKey}";
                var requestBody = new
                {
                    requests = texts.Select(t => new
                    {
                        model = "models/gemini-embedding-001",
                        content = new { parts = new[] { new { text = t } } }
                    }).ToArray()
                };

                var json = JsonConvert.SerializeObject(requestBody);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var response = await _httpClient.PostAsync(url, content);
                var responseString = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    dynamic? result = JsonConvert.DeserializeObject(responseString);
                    if (result?.embeddings != null)
                    {
                        var allEmbeddings = new List<float[]>();
                        foreach (var emb in result.embeddings)
                        {
                            var values = new List<float>();
                            foreach (var val in emb.values)
                            {
                                values.Add((float)val);
                            }
                            allEmbeddings.Add(values.ToArray());
                        }
                        return allEmbeddings;
                    }
                }

                Console.WriteLine($"Batch Embedding API Error: {responseString}");
                return new List<float[]>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Batch Embedding Exception: {ex.Message}");
                return new List<float[]>();
            }
        }

        // =========================================================================
        // CÁC HÀM NỘI BỘ XÂY DỰNG REQUEST & PHÂN TÍCH PHẢN HỒI ĐA NHÀ CUNG CẤP
        // =========================================================================

        private string ResolveDecryptedApiKey(GeminiConfig config, string provider)
        {
            string? encrypted = provider switch
            {
                AiProviderCatalog.Gemini => config.ApiKey,
                AiProviderCatalog.Groq => config.GroqApiKey,
                AiProviderCatalog.DeepSeek => config.DeepSeekApiKey,
                AiProviderCatalog.Grok => config.GrokApiKey,
                AiProviderCatalog.Claude => config.ClaudeApiKey,
                _ => null
            };

            return string.IsNullOrWhiteSpace(encrypted) ? string.Empty : _encryptionService.Decrypt(encrypted);
        }

        private static int AdjustMaxTokensForProvider(string provider, int configuredTokens)
        {
            if (provider == AiProviderCatalog.Gemini && configuredTokens < 8192)
            {
                return 8192; // Tiếng Việt dùng nhiều token, tăng ngưỡng an toàn cho Gemini
            }
            if (provider == AiProviderCatalog.Groq && configuredTokens > 4000)
            {
                return 4000; // Giới hạn an toàn để không chạm trần TPM Free Tier của Groq
            }
            if (configuredTokens < 128)
            {
                return 1024;
            }
            return configuredTokens;
        }

        private static HttpRequestMessage BuildProviderHttpRequest(
            string provider,
            string modelId,
            string apiKey,
            string systemInstruction,
            string prompt,
            double temperature,
            int maxTokens,
            bool responseJson)
        {
            if (AiProviderCatalog.IsOpenAiCompatible(provider))
            {
                string url = AiProviderCatalog.GetOpenAiCompatibleEndpoint(provider);
                double clampedTemp = Math.Clamp(temperature, 0.0, 2.0);

                // DeepSeek/Groq/Grok chuẩn hóa chung định dạng OpenAI /v1/chat/completions
                object body = responseJson
                    ? new
                    {
                        model = modelId,
                        messages = new[]
                        {
                            new { role = "system", content = systemInstruction },
                            new { role = "user", content = prompt }
                        },
                        temperature = clampedTemp,
                        max_tokens = maxTokens,
                        response_format = new { type = "json_object" }
                    }
                    : new
                    {
                        model = modelId,
                        messages = new[]
                        {
                            new { role = "system", content = systemInstruction },
                            new { role = "user", content = prompt }
                        },
                        temperature = clampedTemp,
                        max_tokens = maxTokens
                    };

                var req = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json")
                };
                req.Headers.Add("Authorization", $"Bearer {apiKey}");
                return req;
            }

            if (provider == AiProviderCatalog.Claude)
            {
                // Anthropic Claude sử dụng Messages API riêng (temperature giới hạn 0.0 - 1.0)
                double claudeTemp = Math.Clamp(temperature, 0.0, 1.0);
                string claudeSystem = responseJson
                    ? $"{systemInstruction}\nBắt buộc chỉ trả về JSON hợp lệ duy nhất, không kèm markdown hay giải thích ngoài JSON."
                    : systemInstruction;

                var body = new
                {
                    model = modelId,
                    max_tokens = maxTokens,
                    temperature = claudeTemp,
                    system = claudeSystem,
                    messages = new[]
                    {
                        new { role = "user", content = prompt }
                    }
                };

                var req = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
                {
                    Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json")
                };
                req.Headers.Add("x-api-key", apiKey);
                req.Headers.Add("anthropic-version", "2023-06-01");
                return req;
            }

            // Mặc định: Google Gemini Developer API
            string geminiUrl = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(modelId)}:generateContent?key={Uri.EscapeDataString(apiKey)}";
            object geminiBody = new
            {
                system_instruction = new
                {
                    parts = new { text = systemInstruction }
                },
                contents = new[]
                {
                    new { parts = new[] { new { text = prompt } } }
                },
                generationConfig = responseJson
                    ? (object)new
                    {
                        temperature = temperature,
                        maxOutputTokens = maxTokens,
                        topP = 0.95,
                        topK = 64,
                        responseMimeType = "application/json"
                    }
                    : new
                    {
                        temperature = temperature,
                        maxOutputTokens = maxTokens,
                        topP = 0.95,
                        topK = 64
                    }
            };

            return new HttpRequestMessage(HttpMethod.Post, geminiUrl)
            {
                Content = new StringContent(JsonConvert.SerializeObject(geminiBody), Encoding.UTF8, "application/json")
            };
        }

        private static string? ExtractReplyText(string provider, string responseString)
        {
            var obj = JObject.Parse(responseString);

            if (AiProviderCatalog.IsOpenAiCompatible(provider))
            {
                return obj["choices"]?[0]?["message"]?["content"]?.ToString();
            }

            if (provider == AiProviderCatalog.Claude)
            {
                var blocks = obj["content"] as JArray;
                if (blocks != null)
                {
                    var texts = blocks
                        .Where(b => b["type"]?.ToString() == "text")
                        .Select(b => b["text"]?.ToString())
                        .Where(t => !string.IsNullOrEmpty(t));
                    return string.Join("\n", texts);
                }
                return null;
            }

            // Google Gemini
            return obj["candidates"]?[0]?["content"]?["parts"]?[0]?["text"]?.ToString();
        }

        private async Task<string> CallOllamaLocalAsync(string modelId, string systemInstruction, string prompt, double temperature, int maxTokens, bool responseJson)
        {
            try
            {
                var payload = new Dictionary<string, object>
                {
                    ["model"] = modelId,
                    ["stream"] = false,
                    ["messages"] = new[]
                    {
                        new { role = "system", content = systemInstruction },
                        new { role = "user", content = prompt }
                    },
                    ["options"] = new
                    {
                        temperature = Math.Clamp(temperature, 0.0, 1.5),
                        num_predict = Math.Clamp(maxTokens, 128, 4096)
                    }
                };

                if (responseJson)
                {
                    payload["format"] = "json";
                }

                using var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
                using var response = await _httpClient.PostAsync($"{OllamaBaseUrl}/api/chat", content);
                string responseString = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    var obj = JObject.Parse(responseString);
                    string? reply = obj["message"]?["content"]?.ToString();
                    return string.IsNullOrWhiteSpace(reply) ? "Ollama Local không sinh được phản hồi." : reply;
                }

                Console.WriteLine($"[Ollama Local Error] {response.StatusCode}: {responseString}");
                return $"Lỗi Ollama Local ({modelId}): {ExtractErrorMessage(responseString)}";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Ollama Local Exception]: {ex.Message}");
                return $"Lỗi kết nối Ollama Local ({OllamaBaseUrl}): Hãy kiểm tra tiến trình Ollama đang chạy.";
            }
        }

        private async Task<float[]> GenerateLocalEmbeddingAsync(string text)
        {
            try
            {
                var fastApiBase = (_configuration?["PythonAI:BaseUrl"] ?? FastApiBaseUrl).TrimEnd('/');
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var payload = JsonConvert.SerializeObject(new { text });
                using var reqMsg = new HttpRequestMessage(HttpMethod.Post, $"{fastApiBase}/api/embed-cv")
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
                PythonAiAuthHelper.ApplyInternalApiKey(reqMsg, _configuration);
                using var response = await _httpClient.SendAsync(reqMsg, cts.Token);
                if (!response.IsSuccessStatusCode) return Array.Empty<float>();

                var obj = JObject.Parse(await response.Content.ReadAsStringAsync());
                var arr = obj["vector"] as JArray;
                return arr?.Select(v => (float)v).ToArray() ?? Array.Empty<float>();
            }
            catch
            {
                return Array.Empty<float>();
            }
        }

        private static int ExtractRetryDelayMs(HttpResponseMessage response, string responseString, int fallbackMs)
        {
            try
            {
                if (response.Headers.TryGetValues("Retry-After", out var values) &&
                    int.TryParse(values.FirstOrDefault(), out int retryAfterSecs))
                {
                    return Math.Clamp(retryAfterSecs * 1000, 500, 5000);
                }

                var errorJson = JObject.Parse(responseString);
                var details = errorJson["error"]?["details"] as JArray;
                if (details != null)
                {
                    foreach (var detail in details)
                    {
                        if (detail["@type"]?.ToString() == "type.googleapis.com/google.rpc.RetryInfo" && detail["retryDelay"] != null)
                        {
                            string delayStr = detail["retryDelay"]!.ToString().Replace("s", "");
                            if (double.TryParse(delayStr, CultureInfo.InvariantCulture, out double secs))
                            {
                                return Math.Clamp((int)(secs * 1000), 500, 5000);
                            }
                        }
                    }
                }
            }
            catch
            {
                // Bỏ qua lỗi parse chi tiết delay, dùng fallback mặc định
            }
            return fallbackMs;
        }

        private static string ExtractErrorMessage(string rawBody)
        {
            if (string.IsNullOrWhiteSpace(rawBody)) return "Không có nội dung lỗi chi tiết.";
            try
            {
                var obj = JObject.Parse(rawBody);
                string? msg = obj["error"]?["message"]?.ToString()
                              ?? obj["error"]?.ToString()
                              ?? obj["message"]?.ToString();
                if (!string.IsNullOrWhiteSpace(msg))
                {
                    return msg.Length > 220 ? msg[..220] + "..." : msg;
                }
            }
            catch
            {
                // Trả chuỗi ngắn nếu không phải JSON
            }
            return rawBody.Length > 220 ? rawBody[..220] + "..." : rawBody;
        }
    }
}
