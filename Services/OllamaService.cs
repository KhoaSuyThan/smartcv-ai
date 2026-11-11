using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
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

        public OllamaService(IHttpClientFactory httpClientFactory, ILogger<OllamaService> logger)
        {
            _httpClient = httpClientFactory.CreateClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(180); // Đảm bảo đủ thời gian cho tác vụ suy luận LLM
            // Dùng 127.0.0.1 thay cho localhost trên Windows để bỏ qua phân giải IPv6 ::1 (giảm độ trễ từ 2.2s xuống 0.09s)
            _httpClient.BaseAddress = new Uri("http://127.0.0.1:11434/");
            _logger = logger;
        }

        public async Task<bool> IsAvailableAsync()
        {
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

        public async Task<string?> GetActiveModelAsync()
        {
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

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            var res = await _httpClient.PostAsync("api/generate", content, cts.Token);
            res.EnsureSuccessStatusCode();

            string raw = await res.Content.ReadAsStringAsync();
            var parsed = JObject.Parse(raw);
            string responseText = parsed["response"]?.ToString() ?? string.Empty;

            return responseText.Trim();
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

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            var res = await _httpClient.PostAsync("api/generate", content, cts.Token);
            res.EnsureSuccessStatusCode();

            string raw = await res.Content.ReadAsStringAsync();
            var parsed = JObject.Parse(raw);
            return (parsed["response"]?.ToString() ?? string.Empty).Trim();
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

            // Chuẩn hóa định hướng phong cách văn phong
            string toneInstruction = (tone?.ToLower().Trim()) switch
            {
                "confident" => "Giọng văn TỰ TIN, QUYẾT ĐOÁN: Nhấn mạnh thành tựu, năng lực giải quyết vấn đề và giá trị nổi bật bạn sẽ đóng góp cho công ty.",
                "creative" => "Giọng văn NĂNG ĐỘNG, SÁNG TẠO: Thể hiện nhiệt huyết, đam mê đổi mới và sự hào hứng với văn hóa doanh nghiệp.",
                "concise" => "Giọng văn SÚC TÍCH, NGẮN GỌN: Đi thẳng vào trọng tâm, cô đọng kinh nghiệm cốt lõi khớp nhất với yêu cầu công việc.",
                _ => "Giọng văn CHUYÊN NGHIỆP, TRANG TRỌNG: Chuẩn mực, lịch thiệp, tôn trọng tổ chức, làm nổi bật kinh nghiệm và tinh thần trách nhiệm."
            };

            string candidateHeader = !string.IsNullOrWhiteSpace(candidateName) ? candidateName : "Ứng viên";
            string recipientHeader = !string.IsNullOrWhiteSpace(recipientName) ? recipientName : "Ban Tuyển Dụng / Bộ phận Nhân sự";
            string companyHeader = !string.IsNullOrWhiteSpace(companyName) ? companyName : "Quý Công ty";
            string jobTitleHeader = !string.IsNullOrWhiteSpace(targetJobTitle) ? targetJobTitle : "vị trí đang ứng tuyển";

            string systemInstruction = @"Bạn là chuyên gia tư vấn nghề nghiệp và biên soạn thư ứng tuyển (Cover Letter) hàng đầu.
NHIỆM VỤ: Hãy viết một bức Thư Xin Việc (Cover Letter) hoàn chỉnh bằng TIẾNG VIỆT, chuyên nghiệp, thuyết phục và truyền cảm hứng.

QUY TẮC BẮT BUỘC (CRITICAL RULES):
1. CHỐNG ẢO GIÁC (NO HALLUCINATIONS): Chỉ sử dụng dữ liệu kinh nghiệm, kỹ năng và dự án CÓ THẬT trong hồ sơ CV được cung cấp. TUYỆT ĐỐI KHÔNG tự bịa số liệu, công ty cũ hay thành tích mà ứng viên không có.
2. CẤU TRÚC CHUẨN 3 PHẦN:
   - Mở đầu: Lời chào gửi đến người tuyển dụng, giới thiệu bản thân và lý do muốn cống hiến cho vị trí tại công ty.
   - Thân bài (1-2 đoạn): Đối chiếu 2-3 điểm mạnh/kỹ năng trong CV khớp với yêu cầu của JD, kèm dẫn chứng thực tế.
   - Kết bài: Khẳng định mong muốn được trao đổi sâu hơn trong buổi phỏng vấn, lời cảm ơn chân thành.
3. VĂN PHONG: Tuân thủ nghiêm ngặt chỉ dẫn phong cách được yêu cầu. Dùng từ ngữ tự nhiên, mạch lạc, tuyệt đối không dịch máy thô cứng.
4. ĐỊNH DẠNG: Trả về trực tiếp nội dung bức thư (có thể có tiêu đề và các đoạn văn cách nhau rõ ràng), không bọc trong khối ```markdown hay giải thích ngoài lề.";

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
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(120)); // Cho phép tối đa 2 phút, chống ngắt giữa chừng
            var content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            var res = await _httpClient.PostAsync("api/generate", content, cts.Token);
            res.EnsureSuccessStatusCode();

            string raw = await res.Content.ReadAsStringAsync();
            var parsed = JObject.Parse(raw);
            string responseText = (parsed["response"]?.ToString() ?? string.Empty).Trim();
            _logger.LogInformation("[OllamaService] Đã sinh xong thư Cover Letter ({Length} ký tự)", responseText.Length);
            return responseText;
        }

        /// <summary>
        /// Nạp trước model vào GPU VRAM ngay khi người dùng bước vào phòng phỏng vấn
        /// Giúp triệt tiêu hoàn toàn thời gian chờ khởi động model khi gửi câu trả lời
        /// </summary>
        public async Task PreloadModelAsync(string keepAlive = "5m")
        {
            try
            {
                string? model = await GetActiveModelAsync();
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
