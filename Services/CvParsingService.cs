using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using DoAnCS.Models.Dtos;

namespace DoAnCS.Services
{
    public class CvParsingService : ICvParsingService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;
        private readonly IOllamaService _ollamaService;
        private readonly IAIService _aiService;
        private readonly ILogger<CvParsingService> _logger;

        public CvParsingService(
            IHttpClientFactory httpClientFactory,
            IConfiguration config,
            IOllamaService ollamaService,
            IAIService aiService,
            ILogger<CvParsingService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _config = config;
            _ollamaService = ollamaService;
            _aiService = aiService;
            _logger = logger;
        }

        // 1. Trích xuất text nguyên bản (giữ nguyên email, phone) qua Python AI FastAPI (cổng 8000)
        public async Task<(bool Success, string RawText, int WordCount, bool IsScannedOrEmpty, string? ErrorMessage)> ExtractRawTextFromPdfAsync(Stream pdfStream, string fileName)
        {
            var res = await ExtractRawTextWithIntegrityFromPdfAsync(pdfStream, fileName);
            return (res.Success, res.RawText, res.WordCount, res.IsScannedOrEmpty, res.ErrorMessage);
        }

        // 1b. Trích xuất text PDF kèm báo cáo Lá chắn CV (chữ ẩn, font siêu nhỏ, ngoài trang & Prompt Injection)
        public async Task<(bool Success, string RawText, int WordCount, bool IsScannedOrEmpty, CvIntegrityAuditDto Integrity, string? ErrorMessage)> ExtractRawTextWithIntegrityFromPdfAsync(Stream pdfStream, string fileName)
        {
            var pythonBaseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
            var emptyIntegrity = new CvIntegrityAuditDto();
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(30);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);

                using var formData = new MultipartFormDataContent();
                using var streamContent = new StreamContent(pdfStream);
                streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                formData.Add(streamContent, "file", fileName);

                var response = await client.PostAsync($"{pythonBaseUrl}/api/cv/extract-raw-text", formData);
                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<PyRawExtractResponse>();
                    if (result != null && result.success)
                    {
                        var (sanitizedText, localAudit) = CvIntegrityAndCascadeHelper.AuditAndSanitizePlainCvText(result.raw_text ?? "");
                        var mergedAudit = CvIntegrityAndCascadeHelper.MergeAudits(result.cv_integrity?.ToAuditDto(), localAudit);
                        return (true, sanitizedText, result.word_count, result.is_scanned_or_empty, mergedAudit, result.message);
                    }
                    return (false, "", 0, true, emptyIntegrity, result?.error ?? "Lỗi xử lý file PDF từ dịch vụ AI.");
                }

                // Fallback: Nếu server AI chưa restart và endpoint mới bị 404, dùng endpoint /api/pii/extract-and-anonymize-pdf sẵn có
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    _logger.LogInformation("[CvParsingService] Endpoint extract-raw-text chưa sẵn sàng (404), gọi fallback /api/pii/extract-and-anonymize-pdf...");
                    if (pdfStream.CanSeek) pdfStream.Position = 0;
                    using var fbFormData = new MultipartFormDataContent();
                    using var fbStreamContent = new StreamContent(pdfStream);
                    fbStreamContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                    fbFormData.Add(fbStreamContent, "file", fileName);

                    var fbResponse = await client.PostAsync($"{pythonBaseUrl}/api/pii/extract-and-anonymize-pdf?include_vector=false", fbFormData);
                    if (fbResponse.IsSuccessStatusCode)
                    {
                        var fbResult = await fbResponse.Content.ReadFromJsonAsync<PyPiiExtractResponse>();
                        if (fbResult != null && fbResult.success)
                        {
                            bool isScan = fbResult.word_count < 20;
                            var (sanitizedText, localAudit) = CvIntegrityAndCascadeHelper.AuditAndSanitizePlainCvText(fbResult.clean_text ?? "");
                            var mergedAudit = CvIntegrityAndCascadeHelper.MergeAudits(fbResult.cv_integrity?.ToAuditDto(), localAudit);
                            return (true, sanitizedText, fbResult.word_count, isScan, mergedAudit, isScan ? "File PDF có thể là ảnh scan." : null);
                        }
                    }
                }

                _logger.LogWarning("[CvParsingService] Endpoint extract-raw-text trả mã lỗi: {StatusCode}", response.StatusCode);
                return (false, "", 0, true, emptyIntegrity, $"Dịch vụ Python trả mã lỗi HTTP {(int)response.StatusCode}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[CvParsingService] Không thể kết nối dịch vụ trích xuất text Python");
                return (false, "", 0, true, emptyIntegrity, "Không thể kết nối dịch vụ trích xuất PDF (Python AI service tại cổng 8000).");
            }
        }

        // 2. Sử dụng AI (Ollama Local / Fallback Gemini) bóc tách JSON có cấu trúc
        public async Task<ParsedCvDto> ParseRawTextToStructuredCvAsync(string rawText)
        {
            var dto = new ParsedCvDto
            {
                RawTextWordCount = rawText.Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length
            };

            if (string.IsNullOrWhiteSpace(rawText) || dto.RawTextWordCount < 15)
            {
                dto.IsScannedOrEmpty = true;
                dto.WarningMessage = "Nội dung CV quá ngắn hoặc là file scan không có chữ số. Vui lòng kiểm tra lại.";
                return dto;
            }

            var systemInstruction = @"Bạn là chuyên gia phân tích CV và ATS Resume Parser hàng đầu. 
Nhiệm vụ: Trích xuất toàn bộ dữ liệu từ văn bản CV thô thành duy nhất 1 JSON object hợp lệ 100%, không chèn thêm bất kỳ văn bản markdown, giải thích hay code block nào ngoài JSON.
Quy tắc:
1. Trường nào không có trong văn bản thì để chuỗi rỗng '' hoặc mảng rỗng []. Tuyệt đối KHÔNG tự bịa ra thông tin.
2. Giữ nguyên thông tin cá nhân thật (họ tên, email, số điện thoại, địa chỉ, vị trí).
3. Định dạng JSON bắt buộc theo cấu trúc:
{
  ""general"": {
    ""fullName"": ""Họ và tên"",
    ""jobTitle"": ""Vị trí ứng tuyển / Chức danh hiện tại"",
    ""email"": ""Email liên hệ"",
    ""phone"": ""Số điện thoại"",
    ""address"": ""Địa chỉ / Nơi ở"",
    ""birthDate"": ""Ngày sinh (nếu có)"",
    ""summary"": ""Tóm tắt bản thân hoặc mục tiêu nghề nghiệp""
  },
  ""educations"": [
    { ""school"": ""Tên trường"", ""major"": ""Chuyên ngành"", ""year"": ""Năm / Thời gian học"", ""gradType"": ""Xếp loại tốt nghiệp (nếu có)"" }
  ],
  ""experiences"": [
    { ""company"": ""Tên công ty/Tổ chức"", ""role"": ""Vị trí/Chức vụ"", ""time"": ""Thời gian làm việc"", ""desc"": ""Mô tả trách nhiệm, công việc và kết quả"" }
  ],
  ""skills"": [
    { ""name"": ""Tên kỹ năng"", ""level"": ""Thành thạo / Khá / Cơ bản"" }
  ],
  ""projects"": [
    { ""name"": ""Tên dự án"", ""role"": ""Vai trò"", ""time"": ""Thời gian"", ""desc"": ""Mô tả dự án, công nghệ sử dụng và kết quả"" }
  ],
  ""certifications"": [
    { ""name"": ""Tên chứng chỉ / Bằng cấp"", ""year"": ""Năm đạt được"" }
  ]
}";

            var userPrompt = $"Dưới đây là toàn bộ nội dung văn bản CV cần trích xuất:\n\n---\n{rawText}\n---\n\nHãy trả về kết quả JSON hợp lệ:";

            string jsonResponse = string.Empty;
            string providerUsed = "AI Gateway";
            bool parsedOk = false;

            // Tách sẵn thông tin liên hệ (Email, SĐT, Ngày sinh) cục bộ để luôn khôi phục đầy đủ nếu đi qua Cloud PII Gate
            var localContacts = ExtractLocalContactFields(rawText);
            var activeSel = await _aiService.GetActiveModelSelectionAsync(isPro: true);
            bool cloudFallbackEnabled = await _aiService.IsCloudFallbackEnabledAsync();

            try
            {
                // Nếu Admin đang chọn Cloud API thì che PII trước khi gửi; nếu chọn Ollama thì gửi bản gốc (nếu fallback Groq, GeminiService tự che PII)
                string promptToSend = activeSel.Provider == AiProviderCatalog.Ollama
                    ? userPrompt
                    : PiiRedactionGuard.SanitizeForCloud(userPrompt);

                _logger.LogInformation("[CvParsingService] Đang phân tích CV qua cấu hình Admin: {Provider} ({Model})...", activeSel.Provider, activeSel.ModelId);
                var primaryRes = await _aiService.GenerateContentWithMetadataAsync(
                    prompt: promptToSend,
                    isPro: true,
                    systemInstruction: systemInstruction,
                    temperature: 0.1,
                    responseJson: true);

                providerUsed = string.IsNullOrWhiteSpace(primaryRes.ProviderLabel)
                    ? $"{AiProviderCatalog.GetDisplayName(activeSel.Provider)} ({activeSel.ModelId})"
                    : primaryRes.ProviderLabel;

                if (!primaryRes.IsError && !string.IsNullOrWhiteSpace(primaryRes.Content))
                {
                    jsonResponse = primaryRes.Content;
                    parsedOk = TryPopulateDtoFromJson(jsonResponse, dto);
                    if (parsedOk && primaryRes.Provider != AiProviderCatalog.Ollama)
                    {
                        MergeLocalContactsIntoDto(dto, localContacts);
                    }
                    else if (!parsedOk)
                    {
                        _logger.LogWarning("[CvParsingService] Phản hồi từ {Provider} không parse được JSON hợp lệ.", providerUsed);
                    }
                }
                else if (primaryRes.IsError && !string.IsNullOrWhiteSpace(primaryRes.Content))
                {
                    dto.WarningMessage = primaryRes.Content;
                }

                // Nếu Ollama Local chạy thành công nhưng sinh JSON hỏng và công tắc Dự phòng Cloud AI đang bật → thử cứu hộ 1 lần qua Groq API
                if (!parsedOk &&
                    activeSel.Provider == AiProviderCatalog.Ollama &&
                    primaryRes.Provider == AiProviderCatalog.Ollama &&
                    !primaryRes.IsError &&
                    cloudFallbackEnabled)
                {
                    _logger.LogInformation("[CvParsingService] Ollama trả JSON không hợp lệ → kích hoạt dự phòng Groq API (đã che PII)...");
                    var groqRes = await _aiService.GenerateContentWithMetadataAsync(
                        prompt: PiiRedactionGuard.SanitizeForCloud(userPrompt),
                        isPro: true,
                        systemInstruction: systemInstruction,
                        temperature: 0.1,
                        responseJson: true,
                        preferGroqFallback: true,
                        allowCloudFallbackOverride: true);

                    if (!groqRes.IsError && !string.IsNullOrWhiteSpace(groqRes.Content))
                    {
                        jsonResponse = groqRes.Content;
                        parsedOk = TryPopulateDtoFromJson(jsonResponse, dto);
                        if (parsedOk)
                        {
                            MergeLocalContactsIntoDto(dto, localContacts);
                            providerUsed = groqRes.ProviderLabel;
                            dto.WarningMessage = string.Empty;
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(groqRes.Content))
                    {
                        dto.WarningMessage = groqRes.Content;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[CvParsingService] Lỗi khi phân tích CV qua AI Gateway.");
                dto.WarningMessage = $"Không thể kết nối dịch vụ AI để phân tích CV: {ex.Message}";
            }

            if (!parsedOk && string.IsNullOrEmpty(dto.WarningMessage))
            {
                dto.WarningMessage = "AI đã phân tích nhưng không nhận diện được cấu trúc thông tin từ CV này.";
            }

            dto.AiProvider = providerUsed;
            return dto;
        }

        /// <summary>
        /// Hàm hỗ trợ parse chuỗi JSON từ AI nạp vào DTO, trả về true nếu thành công và có ít nhất 1 trường dữ liệu
        /// </summary>
        private bool TryPopulateDtoFromJson(string jsonResponse, ParsedCvDto dto)
        {
            try
            {
                var cleanedJson = CleanJsonString(jsonResponse);
                using var doc = JsonDocument.Parse(cleanedJson);
                var root = doc.RootElement;

                // Parse General
                if (root.TryGetProperty("general", out var genElem))
                {
                    dto.General.FullName = genElem.TryGetProperty("fullName", out var fn) ? fn.GetString() ?? "" : "";
                    dto.General.JobTitle = genElem.TryGetProperty("jobTitle", out var jt) ? jt.GetString() ?? "" : "";
                    dto.General.Email = genElem.TryGetProperty("email", out var em) ? em.GetString() ?? "" : "";
                    dto.General.Phone = genElem.TryGetProperty("phone", out var ph) ? ph.GetString() ?? "" : "";
                    dto.General.Address = genElem.TryGetProperty("address", out var ad) ? ad.GetString() ?? "" : "";
                    dto.General.BirthDate = genElem.TryGetProperty("birthDate", out var bd) ? bd.GetString() ?? "" : "";
                    dto.General.Summary = genElem.TryGetProperty("summary", out var sm) ? sm.GetString() ?? "" : "";
                }

                // Parse Educations
                if (root.TryGetProperty("educations", out var eduArr) && eduArr.ValueKind == JsonValueKind.Array)
                {
                    dto.Educations.Clear();
                    foreach (var e in eduArr.EnumerateArray())
                    {
                        dto.Educations.Add(new ParsedCvEducationDto
                        {
                            School = e.TryGetProperty("school", out var sc) ? sc.GetString() ?? "" : "",
                            Major = e.TryGetProperty("major", out var mj) ? mj.GetString() ?? "" : "",
                            Year = e.TryGetProperty("year", out var yr) ? yr.GetString() ?? "" : "",
                            GradType = e.TryGetProperty("gradType", out var gt) ? gt.GetString() ?? "" : ""
                        });
                    }
                }

                // Parse Experiences
                if (root.TryGetProperty("experiences", out var expArr) && expArr.ValueKind == JsonValueKind.Array)
                {
                    dto.Experiences.Clear();
                    foreach (var e in expArr.EnumerateArray())
                    {
                        dto.Experiences.Add(new ParsedCvExperienceDto
                        {
                            Company = e.TryGetProperty("company", out var cp) ? cp.GetString() ?? "" : "",
                            Role = e.TryGetProperty("role", out var rl) ? rl.GetString() ?? "" : "",
                            Time = e.TryGetProperty("time", out var tm) ? tm.GetString() ?? "" : "",
                            Desc = e.TryGetProperty("desc", out var ds) ? ds.GetString() ?? "" : ""
                        });
                    }
                }

                // Parse Skills
                if (root.TryGetProperty("skills", out var skArr) && skArr.ValueKind == JsonValueKind.Array)
                {
                    dto.Skills.Clear();
                    foreach (var s in skArr.EnumerateArray())
                    {
                        if (s.ValueKind == JsonValueKind.String)
                        {
                            dto.Skills.Add(new ParsedCvSkillDto { Name = s.GetString() ?? "", Level = "Thành thạo" });
                        }
                        else if (s.ValueKind == JsonValueKind.Object)
                        {
                            dto.Skills.Add(new ParsedCvSkillDto
                            {
                                Name = s.TryGetProperty("name", out var nm) ? nm.GetString() ?? "" : "",
                                Level = s.TryGetProperty("level", out var lv) ? lv.GetString() ?? "Thành thạo" : "Thành thạo"
                            });
                        }
                    }
                }

                // Parse Projects
                if (root.TryGetProperty("projects", out var prArr) && prArr.ValueKind == JsonValueKind.Array)
                {
                    dto.Projects.Clear();
                    foreach (var p in prArr.EnumerateArray())
                    {
                        dto.Projects.Add(new ParsedCvProjectDto
                        {
                            Name = p.TryGetProperty("name", out var pn) ? pn.GetString() ?? "" : "",
                            Role = p.TryGetProperty("role", out var pr) ? pr.GetString() ?? "" : "",
                            Time = p.TryGetProperty("time", out var pt) ? pt.GetString() ?? "" : "",
                            Desc = p.TryGetProperty("desc", out var pd) ? pd.GetString() ?? "" : ""
                        });
                    }
                }

                // Parse Certifications
                if (root.TryGetProperty("certifications", out var certArr) && certArr.ValueKind == JsonValueKind.Array)
                {
                    dto.Certifications.Clear();
                    foreach (var c in certArr.EnumerateArray())
                    {
                        if (c.ValueKind == JsonValueKind.String)
                        {
                            dto.Certifications.Add(new ParsedCvCertificationDto { Name = c.GetString() ?? "", Year = "" });
                        }
                        else if (c.ValueKind == JsonValueKind.Object)
                        {
                            dto.Certifications.Add(new ParsedCvCertificationDto
                            {
                                Name = c.TryGetProperty("name", out var cn) ? cn.GetString() ?? "" : "",
                                Year = c.TryGetProperty("year", out var cy) ? cy.GetString() ?? "" : ""
                            });
                        }
                    }
                }

                // Kiểm tra xem DTO có ít nhất một thông tin có nghĩa hay không
                bool hasData = !string.IsNullOrWhiteSpace(dto.General.FullName)
                    || dto.Skills.Count > 0
                    || dto.Experiences.Count > 0
                    || dto.Educations.Count > 0;

                return hasData;
            }
            catch (Exception parseEx)
            {
                _logger.LogWarning(parseEx, "[CvParsingService] Không thể phân tích cú pháp JSON từ phản hồi AI.");
                return false;
            }
        }

        // 3. Ánh xạ DTO sang đúng 100% cấu trúc JsonContent của Vue CV Builder (App.vue)
        public string MapToVueBuilderJson(ParsedCvDto dto, string targetTemplate = "NguyenYenNhi")
        {
            var gen = dto.General;

            // Xây dựng danh sách sections theo chuẩn 13 sections của App.vue
            var sections = new List<object>
            {
                new
                {
                    id = "summary",
                    title = "Mục tiêu Nghề nghiệp",
                    isVisible = !string.IsNullOrWhiteSpace(gen.Summary),
                    column = "right",
                    items = new List<object>()
                },
                new
                {
                    id = "experience",
                    title = "Kinh nghiệm Làm việc",
                    isVisible = dto.Experiences.Any(),
                    column = "right",
                    items = dto.Experiences.Select(e => new
                    {
                        _refId = Guid.NewGuid().ToString("N").Substring(0, 9),
                        company = e.Company,
                        role = e.Role,
                        time = e.Time,
                        desc = e.Desc
                    }).ToList()
                },
                new
                {
                    id = "education",
                    title = "Quá trình Học vấn",
                    isVisible = dto.Educations.Any(),
                    column = "right",
                    items = dto.Educations.Select(e => new
                    {
                        _refId = Guid.NewGuid().ToString("N").Substring(0, 9),
                        school = e.School,
                        major = e.Major,
                        year = e.Year,
                        gradType = e.GradType
                    }).ToList()
                },
                new
                {
                    id = "skills",
                    title = "Kỹ năng Chuyên môn",
                    isVisible = dto.Skills.Any(),
                    column = "left",
                    items = dto.Skills.Select(s => new
                    {
                        _refId = Guid.NewGuid().ToString("N").Substring(0, 9),
                        name = s.Name,
                        level = s.Level
                    }).ToList()
                },
                new
                {
                    id = "it_skills",
                    title = "Tin học",
                    isVisible = false,
                    column = "left",
                    items = new List<object>()
                },
                new
                {
                    id = "languages",
                    title = "Ngoại ngữ",
                    isVisible = false,
                    column = "left",
                    items = new List<object>()
                },
                new
                {
                    id = "activities",
                    title = "Hoạt động",
                    isVisible = false,
                    column = "right",
                    items = new List<object>()
                },
                new
                {
                    id = "project",
                    title = "Dự án Trọng điểm",
                    isVisible = dto.Projects.Any(),
                    column = "right",
                    items = dto.Projects.Select(p => new
                    {
                        _refId = Guid.NewGuid().ToString("N").Substring(0, 9),
                        name = p.Name,
                        role = p.Role,
                        time = p.Time,
                        desc = p.Desc
                    }).ToList()
                },
                new
                {
                    id = "certifications",
                    title = "Chứng chỉ / Bằng cấp",
                    isVisible = dto.Certifications.Any(),
                    column = "left",
                    items = dto.Certifications.Select(c => new
                    {
                        _refId = Guid.NewGuid().ToString("N").Substring(0, 9),
                        name = c.Name,
                        year = c.Year
                    }).ToList()
                },
                new
                {
                    id = "awards",
                    title = "Giải thưởng",
                    isVisible = false,
                    column = "left",
                    items = new List<object>()
                },
                new
                {
                    id = "hobbies",
                    title = "Sở thích",
                    isVisible = false,
                    column = "left",
                    items = new List<object>()
                },
                new
                {
                    id = "additional",
                    title = "Thông tin thêm",
                    isVisible = false,
                    column = "left",
                    items = new List<object>()
                },
                new
                {
                    id = "references",
                    title = "Người tham chiếu",
                    isVisible = false,
                    column = "left",
                    items = new List<object>()
                }
            };

            var vueCvPayload = new
            {
                overrideTemplate = string.IsNullOrWhiteSpace(targetTemplate) ? "NguyenYenNhi" : targetTemplate,
                theme = new { primaryColor = "#2b5c8f" },
                general = new
                {
                    fullName = gen.FullName,
                    jobTitle = gen.JobTitle,
                    email = gen.Email,
                    phone = gen.Phone,
                    address = gen.Address,
                    birthDate = gen.BirthDate,
                    summary = gen.Summary,
                    website = gen.Website,
                    avatarUrl = ""
                },
                sections = sections
            };

            return JsonSerializer.Serialize(vueCvPayload, new JsonSerializerOptions
            {
                WriteIndented = false
            });
        }

        private static string CleanJsonString(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "{}";
            var trimmed = input.Trim();
            // Lược bỏ code fences markdown ```json ... ``` nếu LLM lỡ sinh ra
            if (trimmed.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(7);
            }
            else if (trimmed.StartsWith("```"))
            {
                trimmed = trimmed.Substring(3);
            }
            if (trimmed.EndsWith("```"))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 3);
            }
            return trimmed.Trim();
        }

        /// <summary>
        /// Tách cục bộ Email, SĐT, Ngày sinh từ văn bản CV gốc trước khi che PII gửi sang Cloud AI.
        /// </summary>
        public static (string Email, string Phone, string BirthDate) ExtractLocalContactFields(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText)) return (string.Empty, string.Empty, string.Empty);

            var emailMatch = System.Text.RegularExpressions.Regex.Match(
                rawText,
                @"\b[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            string email = emailMatch.Success ? emailMatch.Value.Trim() : string.Empty;

            var phoneMatch = System.Text.RegularExpressions.Regex.Match(
                rawText,
                @"(?<!\d)(?:\(\+?84\)|\+84|0)(?:[\s.\-()]?\d){8,10}(?!\d)");
            string phone = string.Empty;
            if (phoneMatch.Success)
            {
                string digits = System.Text.RegularExpressions.Regex.Replace(phoneMatch.Value, @"\D", "");
                if (digits.Length >= 9 && digits.Length <= 11)
                {
                    phone = phoneMatch.Value.Trim();
                }
            }

            var dobMatch = System.Text.RegularExpressions.Regex.Match(
                rawText,
                @"\b(?:0?[1-9]|[12]\d|3[01])[\/\-\.](?:0?[1-9]|1[0-2])[\/\-\.](?:19[6-9]\d|200[0-9])\b");
            string dob = dobMatch.Success ? dobMatch.Value.Trim() : string.Empty;

            return (email, phone, dob);
        }

        /// <summary>
        /// Ghép lại Email, SĐT, Ngày sinh đã tách cục bộ nếu DTO sau khi parse Cloud bị rỗng hoặc chứa placeholder ẩn danh.
        /// </summary>
        public static void MergeLocalContactsIntoDto(ParsedCvDto dto, (string Email, string Phone, string BirthDate) localContacts)
        {
            static bool IsMissingOrMasked(string? val) =>
                string.IsNullOrWhiteSpace(val) ||
                val.Contains("[ANONYMIZED", StringComparison.OrdinalIgnoreCase) ||
                val.Contains("[EMAIL", StringComparison.OrdinalIgnoreCase) ||
                val.Contains("[PHONE", StringComparison.OrdinalIgnoreCase);

            if (IsMissingOrMasked(dto.General.Email) && !string.IsNullOrEmpty(localContacts.Email))
                dto.General.Email = localContacts.Email;

            if (IsMissingOrMasked(dto.General.Phone) && !string.IsNullOrEmpty(localContacts.Phone))
                dto.General.Phone = localContacts.Phone;

            if (IsMissingOrMasked(dto.General.BirthDate) && !string.IsNullOrEmpty(localContacts.BirthDate))
                dto.General.BirthDate = localContacts.BirthDate;
        }

        private class PyRawExtractResponse
        {
            public bool success { get; set; }
            public string? filename { get; set; }
            public string? raw_text { get; set; }
            public int word_count { get; set; }
            public bool is_scanned_or_empty { get; set; }
            public PythonCvIntegrityDto? cv_integrity { get; set; }
            public string? message { get; set; }
            public string? error { get; set; }
        }

        private class PyPiiExtractResponse
        {
            public bool success { get; set; }
            public string? filename { get; set; }
            public string? clean_text { get; set; }
            public int word_count { get; set; }
            public string? language { get; set; }
            public PythonCvIntegrityDto? cv_integrity { get; set; }
            public string? error { get; set; }
        }
    }
}
