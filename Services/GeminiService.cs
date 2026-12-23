using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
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
        private readonly IOllamaConcurrencyGate? _ollamaConcurrencyGate;

        private string OllamaBaseUrl => AppRuntimeHelper.GetOllamaBaseUrl(_configuration);
        private string GetFastApiBaseUrl() => AppRuntimeHelper.GetPythonAiBaseUrl(_configuration);

        public GeminiService(
            AppDbContext context,
            IHttpClientFactory httpClientFactory,
            IEncryptionService encryptionService,
            IConfiguration? configuration = null,
            IOllamaConcurrencyGate? ollamaConcurrencyGate = null)
        {
            _context = context;
            _httpClient = httpClientFactory.CreateClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(120);
            _encryptionService = encryptionService;
            _configuration = configuration;
            _ollamaConcurrencyGate = ollamaConcurrencyGate;
        }

        /// <summary>
        /// Đọc nhà cung cấp và Model ID hiện hành mà Admin đã chọn trên /Admin/GeminiConfig.
        /// </summary>
        public async Task<AiModelSelection> GetActiveModelSelectionAsync(bool isPro = false)
        {
            var config = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
            return ResolveSelectionFromConfig(config, isPro);
        }

        /// <summary>
        /// Kiểm tra công tắc tổng "Dự phòng Cloud AI (Groq)" từ cấu hình Admin (mặc định true).
        /// </summary>
        public async Task<bool> IsCloudFallbackEnabledAsync()
        {
            var config = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
            return config?.EnableCloudFallback ?? true;
        }

        private AiModelSelection ResolveSelectionFromConfig(GeminiConfig? config, bool isPro)
        {
            string groqFallbackModel = GetGroqFallbackModel(isPro);
            if (config == null)
            {
                return new AiModelSelection(AiProviderCatalog.Groq, groqFallbackModel);
            }

            string rawModelSpec = isPro
                ? (config.ProModelName ?? $"groq::{groqFallbackModel}")
                : (config.ModelName ?? $"groq::{groqFallbackModel}");
            string normalizedSpec = AiProviderCatalog.NormalizeForTier(rawModelSpec, isPro);
            return AiProviderCatalog.ParseModelSpec(normalizedSpec, isPro);
        }

        private string GetGroqFallbackModel(bool isPro) => isPro
            ? (_configuration?["Groq:FallbackProModel"] ?? "openai/gpt-oss-120b")
            : (_configuration?["Groq:FallbackFreeModel"] ?? "openai/gpt-oss-20b");

        public async Task<string> GenerateContent(string prompt, bool isPro = false, string? systemInstruction = null, double? temperature = null, bool responseJson = false)
        {
            var result = await GenerateContentWithMetadataAsync(
                prompt,
                isPro,
                systemInstruction,
                temperature,
                responseJson,
                preferGroqFallback: false,
                allowCloudFallbackOverride: null);
            return result.Content;
        }

        public async Task<AiGenerationMetadataResult> GenerateContentWithMetadataAsync(
            string prompt,
            bool isPro = false,
            string? systemInstruction = null,
            double? temperature = null,
            bool responseJson = false,
            bool preferGroqFallback = false,
            bool? allowCloudFallbackOverride = null)
        {
            if (string.IsNullOrWhiteSpace(prompt))
            {
                return new AiGenerationMetadataResult
                {
                    Content = "Nội dung yêu cầu trống.",
                    IsError = true
                };
            }

            var sw = Stopwatch.StartNew();
            var config = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
            bool ollamaEnabled = _configuration?.GetValue<bool>("Ollama:Enabled", true) ?? true;
            bool effectiveCloudFallback = allowCloudFallbackOverride ?? (config?.EnableCloudFallback ?? true);
            string groqFallbackModel = GetGroqFallbackModel(isPro);

            // Phân tách chính xác Provider và Model ID theo Tier từ cấu hình Admin
            AiModelSelection selection;
            if (config == null)
            {
                string envGroqKey = ResolveDecryptedApiKey(null, AiProviderCatalog.Groq);
                if (string.IsNullOrWhiteSpace(envGroqKey))
                {
                    Console.WriteLine("CRITICAL ERROR: GeminiConfigs record is NULL in Database!");
                    return new AiGenerationMetadataResult
                    {
                        Content = "Lỗi: Hệ thống chưa có cấu hình AI trong cơ sở dữ liệu!",
                        IsError = true
                    };
                }
                selection = new AiModelSelection(AiProviderCatalog.Groq, groqFallbackModel);
            }
            else
            {
                selection = ResolveSelectionFromConfig(config, isPro);
            }

            string groqApiKey = ResolveDecryptedApiKey(config, AiProviderCatalog.Groq);
            double selectedTemp = temperature ?? (config != null ? (isPro ? config.ProTemperature : config.Temperature) : 0.7);
            int selectedMaxTokens = config != null ? (isPro ? config.ProMaxOutputTokens : config.MaxOutputTokens) : (isPro ? 4096 : 2048);
            string finalSystemInstruction = systemInstruction ?? config?.SystemInstruction ?? "Bạn là trợ lý ảo hỗ trợ tạo CV chuyên nghiệp.";

            // Xóa snapshot cũ để đảm bảo mỗi lượt gọi luôn phản ánh đúng telemetry của chính lượt đó
            LlmTelemetryContext.Clear();

            bool isFallbackAttempt = false;
            string? primaryFailureReason = null;
            string attemptedProvidersLog = string.Empty;

            // Xây dựng danh sách ứng viên theo đúng thứ tự kéo-thả Admin cấu hình (Tier FREE luôn khóa trong nhóm miễn phí)
            var fallbackOrder = LlmTelemetryContext.ParseFallbackOrder(config?.FallbackOrderJson, isPro);
            var candidateChain = new List<AiModelSelection>();

            if (preferGroqFallback)
            {
                // Khi caller chủ động gọi dự phòng sau tác vụ Local QLoRA: ưu tiên Groq trước rồi tới các hãng còn lại trong chuỗi
                if (effectiveCloudFallback && !string.IsNullOrWhiteSpace(groqApiKey))
                {
                    candidateChain.Add(new AiModelSelection(AiProviderCatalog.Groq, groqFallbackModel));
                    isFallbackAttempt = true;
                }
                if (effectiveCloudFallback)
                {
                    foreach (var p in fallbackOrder)
                    {
                        if (p == AiProviderCatalog.Groq || p == AiProviderCatalog.Ollama) continue;
                        if (string.IsNullOrWhiteSpace(ResolveDecryptedApiKey(config, p))) continue;
                        candidateChain.Add(new AiModelSelection(p, AiProviderCatalog.GetDefaultTestModel(p)));
                    }
                }
                if (candidateChain.Count == 0)
                {
                    sw.Stop();
                    string errMsg = !effectiveCloudFallback
                        ? "Lỗi: Ollama Local không khả dụng và công tắc Dự phòng Cloud AI đang tắt."
                        : "Lỗi: Không thể dự phòng sang Cloud API vì chưa cấu hình API Key.";
                    LlmTelemetryContext.RecordUsage(AiProviderCatalog.Groq, groqFallbackModel, 0, 0, (int)sw.ElapsedMilliseconds, false, errMsg);
                    return new AiGenerationMetadataResult
                    {
                        Content = errMsg,
                        Provider = !effectiveCloudFallback ? AiProviderCatalog.Ollama : AiProviderCatalog.Groq,
                        ModelId = !effectiveCloudFallback ? selection.ModelId : groqFallbackModel,
                        ProviderLabel = !effectiveCloudFallback
                            ? $"Ollama Local ({selection.ModelId})"
                            : $"Groq ({groqFallbackModel}) [Dự phòng Ollama]",
                        LatencyMs = sw.ElapsedMilliseconds,
                        IsError = true
                    };
                }
            }
            else
            {
                // Luôn thử nhà cung cấp chính Admin đã chọn cho Tier hiện tại trước
                candidateChain.Add(selection);
                if (effectiveCloudFallback)
                {
                    foreach (var p in fallbackOrder)
                    {
                        if (p == selection.Provider) continue;
                        if (p == AiProviderCatalog.Ollama)
                        {
                            if (ollamaEnabled)
                                candidateChain.Add(new AiModelSelection(AiProviderCatalog.Ollama, "qwen2.5:3b"));
                            continue;
                        }
                        if (string.IsNullOrWhiteSpace(ResolveDecryptedApiKey(config, p))) continue;
                        string fbModel = p == AiProviderCatalog.Groq
                            ? groqFallbackModel
                            : AiProviderCatalog.GetDefaultTestModel(p);
                        candidateChain.Add(new AiModelSelection(p, fbModel));
                    }
                }
            }

            string lastError = "Lỗi kết nối hệ thống AI!";
            AiModelSelection lastSelection = candidateChain[0];
            string primaryProviderName = preferGroqFallback
                ? "Ollama"
                : AiProviderCatalog.GetDisplayName(candidateChain[0].Provider).Replace("Local ", "");
            string lastLabel = $"{AiProviderCatalog.GetDisplayName(lastSelection.Provider)} ({lastSelection.ModelId})";

            for (int cIdx = 0; cIdx < candidateChain.Count; cIdx++)
            {
                var current = candidateChain[cIdx];
                bool isCurrentFallback = isFallbackAttempt || cIdx > 0;
                string providerDisplay = AiProviderCatalog.GetDisplayName(current.Provider);
                string fallbackBadge = $"[Dự phòng {primaryProviderName}]";
                string providerLabel = isCurrentFallback
                    ? $"{providerDisplay} ({current.ModelId}) {fallbackBadge}"
                    : $"{providerDisplay} ({current.ModelId})";

                if (cIdx == 0)
                {
                    attemptedProvidersLog = current.Provider;
                }
                else
                {
                    attemptedProvidersLog += $" -> {current.Provider}";
                }

                // Nhánh chạy cục bộ qua Ollama Local
                if (current.Provider == AiProviderCatalog.Ollama)
                {
                    if (!ollamaEnabled)
                    {
                        lastError = "Ollama Local đang tắt (Ollama:Enabled=false).";
                        primaryFailureReason ??= lastError;
                        lastSelection = current;
                        lastLabel = $"Ollama Local ({current.ModelId})";
                        continue;
                    }

                    var localCallSw = Stopwatch.StartNew();
                    var (localSuccess, localReply, localPromptTok, localCompTok) = await CallOllamaLocalAsync(
                        current.ModelId,
                        finalSystemInstruction,
                        prompt,
                        selectedTemp,
                        selectedMaxTokens,
                        responseJson);
                    localCallSw.Stop();

                    if (localSuccess)
                    {
                        sw.Stop();
                        LlmTelemetryContext.RecordUsage(
                            AiProviderCatalog.Ollama,
                            current.ModelId,
                            localPromptTok,
                            localCompTok,
                            (int)sw.ElapsedMilliseconds,
                            isSuccess: true);
                        return new AiGenerationMetadataResult
                        {
                            Content = localReply,
                            Provider = AiProviderCatalog.Ollama,
                            ModelId = current.ModelId,
                            ProviderLabel = isCurrentFallback
                                ? $"Ollama Local ({current.ModelId}) [Dự phòng]"
                                : $"Ollama Local ({current.ModelId})",
                            LatencyMs = sw.ElapsedMilliseconds,
                            PromptTokens = localPromptTok,
                            CompletionTokens = localCompTok,
                            EstimatedCostUsd = 0m,
                            IsError = false
                        };
                    }

                    lastError = localReply;
                    primaryFailureReason ??= lastError;
                    lastSelection = current;
                    lastLabel = $"Ollama Local ({current.ModelId})";
                    continue;
                }

                // PII Privacy Gate: bắt buộc che Email, SĐT, DOB, CCCD, URL MXH trước khi gửi ra Cloud API
                string cloudSafePrompt = PiiRedactionGuard.SanitizeForCloud(prompt);
                string apiKey = ResolveDecryptedApiKey(config, current.Provider);
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    Console.WriteLine($"CRITICAL ERROR: {providerDisplay} API Key is NULL in Database!");
                    lastError = $"Lỗi: Hệ thống chưa cấu hình {providerDisplay} API Key!";
                    primaryFailureReason ??= lastError;
                    lastSelection = current;
                    lastLabel = providerLabel;
                    continue;
                }

                int adjustedMaxTokens = AdjustMaxTokensForProvider(current.Provider, selectedMaxTokens);
                // Khi là chặng đầu tiên giữ retry 3 lần; khi đã fallback sang hãng phụ giảm xuống 2 lần để phản hồi nhanh
                int maxRetries = isCurrentFallback ? 2 : 3;
                int delayMs = 1000;
                string lastCloudError = $"Lỗi kết nối hệ thống AI ({providerDisplay})!";

                for (int i = 0; i < maxRetries; i++)
                {
                    try
                    {
                        using var requestMsg = BuildProviderHttpRequest(
                            current.Provider,
                            current.ModelId,
                            apiKey,
                            finalSystemInstruction,
                            cloudSafePrompt,
                            selectedTemp,
                            adjustedMaxTokens,
                            responseJson);

                        using var response = await _httpClient.SendAsync(requestMsg);
                        string responseString = await response.Content.ReadAsStringAsync();

                        if (response.IsSuccessStatusCode)
                        {
                            sw.Stop();
                            string? extracted = ExtractReplyText(current.Provider, responseString);
                            var (promptTok, compTok) = ExtractTokenUsage(current.Provider, responseString, cloudSafePrompt, extracted ?? string.Empty);
                            decimal estCost = LlmTelemetryContext.EstimateCostUsd(current.Provider, current.ModelId, promptTok, compTok);
                            bool isEmpty = string.IsNullOrWhiteSpace(extracted);
                            LlmTelemetryContext.RecordUsage(
                                current.Provider,
                                current.ModelId,
                                promptTok,
                                compTok,
                                (int)sw.ElapsedMilliseconds,
                                isSuccess: !isEmpty,
                                errorMessage: isEmpty ? "AI trả về phản hồi rỗng." : null);

                            return new AiGenerationMetadataResult
                            {
                                Content = isEmpty
                                    ? "AI không thể tạo nội dung cho yêu cầu này."
                                    : extracted!,
                                Provider = current.Provider,
                                ModelId = current.ModelId,
                                ProviderLabel = isCurrentFallback
                                    ? $"{providerDisplay} ({current.ModelId}) {fallbackBadge}"
                                    : $"{providerDisplay} ({current.ModelId})",
                                LatencyMs = sw.ElapsedMilliseconds,
                                PromptTokens = promptTok,
                                CompletionTokens = compTok,
                                EstimatedCostUsd = estCost,
                                IsError = isEmpty
                            };
                        }

                        // Xử lý Rate Limit (429) hoặc Dịch vụ quá tải (503 / 529 Anthropic Overloaded)
                        if (response.StatusCode == HttpStatusCode.TooManyRequests ||
                            response.StatusCode == HttpStatusCode.ServiceUnavailable ||
                            (int)response.StatusCode == 529)
                        {
                            int exactDelayMs = Math.Clamp(ExtractRetryDelayMs(response, responseString, delayMs), 500, 5000);
                            Console.WriteLine($"[{providerDisplay} Error] {response.StatusCode}. Thử lại {i + 1}/{maxRetries} sau {exactDelayMs}ms...");
                            if (i < maxRetries - 1)
                            {
                                await Task.Delay(exactDelayMs);
                                delayMs = Math.Min(delayMs * 2, 5000);
                                continue;
                            }
                        }

                        Console.WriteLine($"[{providerDisplay} API Error] {response.StatusCode}: {responseString}");
                        lastCloudError = $"Lỗi API ({providerDisplay} - {(int)response.StatusCode}): {ExtractErrorMessage(responseString)}";
                        break;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[{providerDisplay} Exception]: {ex.Message}");
                        lastCloudError = $"Lỗi kết nối hệ thống AI ({providerDisplay}): {ex.Message}";
                        if (i < maxRetries - 1)
                        {
                            await Task.Delay(Math.Min(delayMs, 5000));
                            delayMs = Math.Min(delayMs * 2, 5000);
                            continue;
                        }
                        break;
                    }
                }

                lastError = lastCloudError;
                primaryFailureReason ??= lastCloudError;
                lastSelection = current;
                lastLabel = providerLabel;
            }

            sw.Stop();
            string finalError = candidateChain.Count > 1 && !string.IsNullOrWhiteSpace(primaryFailureReason) && primaryFailureReason != lastError
                ? $"Lỗi chuỗi định tuyến ({attemptedProvidersLog}): {primaryFailureReason} | Cuối cùng: {lastError}"
                : lastError;

            LlmTelemetryContext.RecordUsage(
                lastSelection.Provider,
                lastSelection.ModelId,
                0,
                0,
                (int)sw.ElapsedMilliseconds,
                isSuccess: false,
                errorMessage: finalError);

            return new AiGenerationMetadataResult
            {
                Content = finalError,
                Provider = lastSelection.Provider,
                ModelId = lastSelection.ModelId,
                ProviderLabel = lastLabel,
                LatencyMs = sw.ElapsedMilliseconds,
                IsError = true
            };
        }

        /// <summary>
        /// Chuyển giọng nói thành văn bản trực tiếp qua Groq Whisper API (whisper-large-v3-turbo).
        /// Yêu cầu verbose_json + segment & word timestamps để giữ trọn tính năng đo WPM và phát hiện từ đệm.
        /// </summary>
        public async Task<SpeechTranscriptionResult> TranscribeAudioWithGroqAsync(
            Stream audioStream,
            string fileName,
            string language = "vi",
            string? prompt = null,
            CancellationToken cancellationToken = default)
        {
            var config = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
            string groqApiKey = ResolveDecryptedApiKey(config, AiProviderCatalog.Groq);

            if (string.IsNullOrWhiteSpace(groqApiKey))
            {
                return new SpeechTranscriptionResult
                {
                    Success = false,
                    ErrorMessage = "Chưa cấu hình Groq API Key (trong trang Admin AI hoặc biến môi trường Groq:ApiKey) để chạy nhận dạng giọng nói."
                };
            }

            string endpoint = _configuration?["VoiceStt:ServiceUrl"] ?? string.Empty;
            if (string.IsNullOrWhiteSpace(endpoint) || endpoint.Contains("127.0.0.1:8000", StringComparison.OrdinalIgnoreCase) || endpoint.Contains("localhost:8000", StringComparison.OrdinalIgnoreCase))
            {
                endpoint = "https://api.groq.com/openai/v1/audio/transcriptions";
            }

            string modelName = _configuration?["VoiceStt:Model"]
                ?? _configuration?["Groq:WhisperModel"]
                ?? "whisper-large-v3-turbo";
            int timeoutSeconds = _configuration?.GetValue<int>("VoiceStt:TimeoutSeconds", 25) ?? 25;
            string safeFileName = string.IsNullOrWhiteSpace(fileName) ? "recording.wav" : Path.GetFileName(fileName);
            string mimeType = ResolveAudioMimeType(safeFileName);
            string targetLang = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";

            var sw = Stopwatch.StartNew();
            try
            {
                using var memStream = new MemoryStream();
                await audioStream.CopyToAsync(memStream, cancellationToken);
                if (memStream.Length == 0)
                {
                    return new SpeechTranscriptionResult
                    {
                        Success = false,
                        ModelUsed = modelName,
                        ErrorMessage = "Tệp âm thanh trống."
                    };
                }

                using var formData = new MultipartFormDataContent();
                var fileContent = new ByteArrayContent(memStream.ToArray());
                fileContent.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
                formData.Add(fileContent, "file", safeFileName);
                formData.Add(new StringContent(modelName), "model");
                formData.Add(new StringContent(targetLang), "language");
                formData.Add(new StringContent("verbose_json"), "response_format");
                formData.Add(new StringContent("segment"), "timestamp_granularities[]");
                formData.Add(new StringContent("word"), "timestamp_granularities[]");
                formData.Add(new StringContent("0"), "temperature");

                if (!string.IsNullOrWhiteSpace(prompt))
                {
                    formData.Add(new StringContent(prompt), "prompt");
                }

                using var req = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = formData };
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", groqApiKey);

                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 60)));

                using var res = await _httpClient.SendAsync(req, timeoutCts.Token);
                string resBody = await res.Content.ReadAsStringAsync(timeoutCts.Token);
                sw.Stop();

                if (!res.IsSuccessStatusCode)
                {
                    string detail = ExtractErrorMessage(resBody);
                    string userMsg = res.StatusCode == HttpStatusCode.TooManyRequests
                        ? "Groq Whisper đang chạm giới hạn tần suất (Rate Limit). Vui lòng thử lại sau vài giây hoặc gõ bàn phím."
                        : $"Groq Whisper phản hồi lỗi HTTP {(int)res.StatusCode}: {detail}";

                    return new SpeechTranscriptionResult
                    {
                        Success = false,
                        ModelUsed = modelName,
                        LatencySeconds = Math.Round(sw.Elapsed.TotalSeconds, 2),
                        ErrorMessage = userMsg
                    };
                }

                var root = JObject.Parse(resBody);
                string rawTranscript = (root["text"]?.ToString() ?? string.Empty).Trim();
                double duration = root["duration"]?.Value<double?>() ?? 0.0;

                // Lọc thuần âm học bằng chỉ số xác suất của Whisper (không dùng blacklist chuỗi cứng):
                // loại bỏ segment khoảng lặng hoặc độ tin cậy thấp gây ảo giác outro
                var segments = new List<SpeechTimingSegmentDto>();
                bool hasRawSegments = root["segments"] is JArray segArrCheck && segArrCheck.Count > 0;
                if (root["segments"] is JArray segArr)
                {
                    foreach (var s in segArr)
                    {
                        double start = s["start"]?.Value<double?>() ?? 0.0;
                        double end = s["end"]?.Value<double?>() ?? 0.0;
                        string segText = (s["text"]?.ToString() ?? string.Empty).Trim();
                        double noSpeechProb = s["no_speech_prob"]?.Value<double?>() ?? 0.0;
                        double avgLogProb = s["avg_logprob"]?.Value<double?>() ?? 0.0;
                        double compressionRatio = s["compression_ratio"]?.Value<double?>() ?? 1.0;

                        if (string.IsNullOrWhiteSpace(segText) || end <= start)
                            continue;

                        // Ngưỡng âm học chuẩn chống hallucination của Whisper
                        if (noSpeechProb >= 0.60 || avgLogProb < -1.0 || compressionRatio > 2.4)
                            continue;

                        segments.Add(new SpeechTimingSegmentDto { Start = start, End = end, Text = segText });
                    }
                }

                // Nếu API có trả segments thì dựng transcript từ các segment đạt chuẩn âm học
                string transcript = hasRawSegments
                    ? string.Join(" ", segments.Select(s => s.Text)).Trim()
                    : rawTranscript;

                var words = new List<SpeechWordTimingDto>();
                if (root["words"] is JArray wordArr)
                {
                    foreach (var w in wordArr)
                    {
                        double start = w["start"]?.Value<double?>() ?? 0.0;
                        double end = w["end"]?.Value<double?>() ?? start;
                        string wordText = (w["word"]?.ToString() ?? string.Empty).Trim();
                        if (string.IsNullOrWhiteSpace(wordText) || end < start)
                            continue;

                        // Chỉ giữ các từ nằm trong khoảng thời gian của các segment đạt chuẩn âm học
                        if (hasRawSegments && segments.Count > 0)
                        {
                            double mid = (start + end) * 0.5;
                            bool insideValidSegment = segments.Any(seg => mid >= seg.Start - 0.15 && mid <= seg.End + 0.15);
                            if (!insideValidSegment)
                                continue;
                        }
                        else if (hasRawSegments && segments.Count == 0)
                        {
                            continue;
                        }

                        words.Add(new SpeechWordTimingDto
                        {
                            Start = Math.Max(0.0, start),
                            End = Math.Max(start, end),
                            Word = wordText,
                            Probability = 1.0
                        });
                    }
                }

                if (duration <= 0 && segments.Count > 0)
                {
                    duration = segments[^1].End;
                }

                return new SpeechTranscriptionResult
                {
                    Success = true,
                    Transcript = transcript,
                    DurationSeconds = Math.Round(duration, 2),
                    LatencySeconds = Math.Round(sw.Elapsed.TotalSeconds, 2),
                    Provider = $"Groq Whisper ({modelName})",
                    ModelUsed = modelName,
                    Segments = segments,
                    Words = words
                };
            }
            catch (TaskCanceledException)
            {
                sw.Stop();
                return new SpeechTranscriptionResult
                {
                    Success = false,
                    ModelUsed = modelName,
                    LatencySeconds = Math.Round(sw.Elapsed.TotalSeconds, 2),
                    ErrorMessage = "Quá thời gian chờ Groq Whisper (Timeout). Vui lòng thử lại với đoạn âm thanh ngắn hơn hoặc gõ phím."
                };
            }
            catch (HttpRequestException ex)
            {
                sw.Stop();
                return new SpeechTranscriptionResult
                {
                    Success = false,
                    ModelUsed = modelName,
                    LatencySeconds = Math.Round(sw.Elapsed.TotalSeconds, 2),
                    ErrorMessage = $"Không thể kết nối Groq Whisper API ({ex.Message}). Vui lòng kiểm tra kết nối mạng hoặc gõ bàn phím."
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                return new SpeechTranscriptionResult
                {
                    Success = false,
                    ModelUsed = modelName,
                    LatencySeconds = Math.Round(sw.Elapsed.TotalSeconds, 2),
                    ErrorMessage = $"Lỗi xử lý Groq Whisper: {ex.Message}"
                };
            }
        }

        private static string ResolveAudioMimeType(string fileName)
        {
            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            return ext switch
            {
                ".webm" => "audio/webm",
                ".mp3" => "audio/mpeg",
                ".ogg" => "audio/ogg",
                ".m4a" => "audio/mp4",
                ".flac" => "audio/flac",
                _ => "audio/wav"
            };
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

        private string ResolveDecryptedApiKey(GeminiConfig? config, string provider)
        {
            string? encrypted = config == null ? null : provider switch
            {
                AiProviderCatalog.Gemini => config.ApiKey,
                AiProviderCatalog.Groq => config.GroqApiKey,
                AiProviderCatalog.DeepSeek => config.DeepSeekApiKey,
                AiProviderCatalog.Grok => config.GrokApiKey,
                AiProviderCatalog.Claude => config.ClaudeApiKey,
                _ => null
            };

            if (!string.IsNullOrWhiteSpace(encrypted))
            {
                return _encryptionService.Decrypt(encrypted);
            }

            // Fallback sang cấu hình môi trường / appsettings (hỗ trợ deploy Docker/AWS không cần nhập tay lại)
            return provider switch
            {
                AiProviderCatalog.Groq => (_configuration?["Groq:ApiKey"] ?? string.Empty).Trim(),
                AiProviderCatalog.Gemini => (_configuration?["Gemini:ApiKey"] ?? string.Empty).Trim(),
                _ => string.Empty
            };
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

        private static (int PromptTokens, int CompletionTokens) ExtractTokenUsage(
            string provider,
            string responseString,
            string promptFallback,
            string replyFallback)
        {
            try
            {
                var obj = JObject.Parse(responseString);
                if (AiProviderCatalog.IsOpenAiCompatible(provider))
                {
                    int? p = obj["usage"]?["prompt_tokens"]?.Value<int?>();
                    int? c = obj["usage"]?["completion_tokens"]?.Value<int?>();
                    if (p.HasValue || c.HasValue)
                        return (Math.Max(0, p ?? 0), Math.Max(0, c ?? 0));
                }
                else if (provider == AiProviderCatalog.Claude)
                {
                    int? p = obj["usage"]?["input_tokens"]?.Value<int?>();
                    int? c = obj["usage"]?["output_tokens"]?.Value<int?>();
                    if (p.HasValue || c.HasValue)
                        return (Math.Max(0, p ?? 0), Math.Max(0, c ?? 0));
                }
                else
                {
                    // Google Gemini
                    int? p = obj["usageMetadata"]?["promptTokenCount"]?.Value<int?>();
                    int? c = obj["usageMetadata"]?["candidatesTokenCount"]?.Value<int?>();
                    if (p.HasValue || c.HasValue)
                        return (Math.Max(0, p ?? 0), Math.Max(0, c ?? 0));
                }
            }
            catch
            {
                // Fallback ước lượng khi response không có trường usage
            }

            return (
                Math.Max(1, (promptFallback?.Length ?? 0) / 4),
                Math.Max(0, (replyFallback?.Length ?? 0) / 4));
        }

        private async Task<(bool Success, string Content, int PromptTokens, int CompletionTokens)> CallOllamaLocalAsync(string modelId, string systemInstruction, string prompt, double temperature, int maxTokens, bool responseJson)
        {
            IDisposable? slotLease = null;
            try
            {
                if (_ollamaConcurrencyGate != null)
                {
                    slotLease = await _ollamaConcurrencyGate.TryAcquireAsync();
                    if (slotLease == null)
                    {
                        return (false, $"Ollama Local ({modelId}) đang bận (đạt giới hạn {_ollamaConcurrencyGate.MaxConcurrentRequests} luồng song song).", 0, 0);
                    }
                }

                var payload = new Dictionary<string, object>
                {
                    ["model"] = modelId,
                    ["stream"] = false,
                    ["keep_alive"] = "15m",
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
                    int promptTok = obj["prompt_eval_count"]?.Value<int?>() ?? Math.Max(1, (prompt?.Length ?? 0) / 4);
                    int compTok = obj["eval_count"]?.Value<int?>() ?? Math.Max(0, (reply?.Length ?? 0) / 4);
                    if (string.IsNullOrWhiteSpace(reply))
                    {
                        return (false, $"Ollama Local ({modelId}) trả về phản hồi rỗng.", promptTok, compTok);
                    }
                    return (true, reply, promptTok, compTok);
                }

                Console.WriteLine($"[Ollama Local Error] {response.StatusCode}: {responseString}");
                return (false, $"Ollama Local ({modelId}) lỗi HTTP {(int)response.StatusCode}: {ExtractErrorMessage(responseString)}", 0, 0);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Ollama Local Exception]: {ex.Message}");
                return (false, $"Không kết nối được Ollama Local ({OllamaBaseUrl}): {ex.Message}", 0, 0);
            }
            finally
            {
                slotLease?.Dispose();
            }
        }

        private async Task<float[]> GenerateLocalEmbeddingAsync(string text)
        {
            try
            {
                var fastApiBase = GetFastApiBaseUrl();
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
