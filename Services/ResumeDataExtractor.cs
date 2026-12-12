using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DoAnCS.Models;

namespace DoAnCS.Services
{
    /// <summary>
    /// DTO chứa hồ sơ ứng viên sạch phục vụ so khớp ngữ nghĩa và ATS, đã lược bỏ các mẫu PII phổ biến
    /// </summary>
    public class CandidateMatchProfile
    {
        public int ResumeId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public List<string> Skills { get; set; } = new List<string>();
        public string ExperienceSummary { get; set; } = string.Empty;
        /// <summary>
        /// Chỉ chứa văn bản mô tả hành động, trách nhiệm và kết quả dự án (không chứa tiêu đề, role hay tên công ty)
        /// </summary>
        public string ProjectEvidenceText { get; set; } = string.Empty;
        public string EducationSummary { get; set; } = string.Empty;
        public string CleanTextForEmbedding { get; set; } = string.Empty;
        public bool HasSufficientData { get; set; } = false;
        public string? InsufficientReason { get; set; } // "EMPTY_CV", "PDF_NOT_PARSED", "PDF_PARSE_LOW_QUALITY", null
    }

    public interface IResumeDataExtractor
    {
        CandidateMatchProfile ExtractProfile(Resume resume);
    }

    /// <summary>
    /// Bộ bóc tách dữ liệu CV an toàn, chuẩn hóa dữ liệu đầu vào cho AI Semantic Matching
    /// </summary>
    public class ResumeDataExtractor : IResumeDataExtractor
    {
        private const int MaxEmbeddingTextLength = 3000;

        // Bộ từ khóa kỹ thuật phổ biến để trích xuất nhanh khi cần
        private static readonly string[] TechTerms = new[]
        {
            "C#", ".NET", "ASP.NET", "ASP.NET Core", "Entity Framework", "LINQ",
            "Java", "Spring Boot", "Spring", "Hibernate",
            "Python", "Django", "Flask", "FastAPI", "TensorFlow", "PyTorch",
            "JavaScript", "TypeScript", "React", "Angular", "Vue", "Vue.js", "Node.js", "Express",
            "Next.js", "Nuxt.js", "jQuery", "Bootstrap", "Tailwind",
            "HTML", "CSS", "SASS", "SCSS",
            "PHP", "Laravel", "WordPress",
            "Ruby", "Rails", "Go", "Golang", "Rust", "Kotlin", "Swift",
            "Flutter", "React Native", "Xamarin", "MAUI",
            "SQL", "SQL Server", "MySQL", "PostgreSQL", "MongoDB", "Redis", "Firebase",
            "Oracle", "SQLite", "NoSQL", "Elasticsearch",
            "Docker", "Kubernetes", "K8s", "AWS", "Azure", "GCP", "Google Cloud",
            "CI/CD", "Jenkins", "GitHub Actions", "GitLab CI", "Terraform",
            "Git", "GitHub", "GitLab", "Bitbucket", "SVN",
            "REST", "RESTful", "GraphQL", "gRPC", "WebSocket", "API",
            "Microservices", "Monolith", "MVC", "MVVM", "Clean Architecture",
            "Agile", "Scrum", "Kanban", "Jira", "Trello",
            "Linux", "Ubuntu", "Windows Server", "Nginx", "Apache",
            "AI", "Machine Learning", "Deep Learning", "NLP", "Computer Vision", "ChatGPT", "LLM",
            "Data Science", "Big Data", "Hadoop", "Spark",
            "IoT", "Embedded", "Arduino", "Raspberry Pi",
            "Figma", "Adobe XD", "Sketch", "Photoshop", "Illustrator",
            "UI/UX", "UX", "UI", "Responsive Design",
            "DevOps", "SRE", "Cloud", "Serverless", "Lambda",
            "Cybersecurity", "Penetration Testing", "OWASP",
            "Blockchain", "Web3", "Solidity", "Smart Contract",
            "Power BI", "Tableau", "Excel", "VBA",
            "SAP", "ERP", "CRM", "Salesforce",
            "RabbitMQ", "Kafka", "SignalR", "MQTT",
            "Selenium", "Cypress", "Jest", "xUnit", "NUnit", "JUnit",
            "Postman", "Swagger", "OpenAPI",
            "OOP", "SOLID", "Design Patterns", "TDD", "BDD", "DDD",
            "English", "Communication", "Leadership", "Teamwork", "Problem Solving"
        };

        public CandidateMatchProfile ExtractProfile(Resume resume)
        {
            var profile = new CandidateMatchProfile
            {
                ResumeId = resume?.ResumeID ?? 0,
                Title = resume?.JobTitle?.Trim() ?? resume?.Title?.Trim() ?? string.Empty
            };

            if (resume == null)
            {
                profile.InsufficientReason = "EMPTY_CV";
                return profile;
            }

            var skillsSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var expBuilder = new StringBuilder();
            var projectDescBuilder = new StringBuilder(); // Chỉ lưu mô tả dự án thuần túy
            var eduBuilder = new StringBuilder();

            bool parsedSuccessfully = false;

            if (!string.IsNullOrWhiteSpace(resume.JsonContent))
            {
                try
                {
                    using var doc = JsonDocument.Parse(resume.JsonContent);
                    var root = doc.RootElement;

                    // TRƯỜNG HỢP 1: CV TẢI LÊN BẰNG FILE PDF
                    if (root.TryGetProperty("is_pdf_upload", out var isPdfProp) && isPdfProp.GetBoolean())
                    {
                        string pdfCleanText = string.Empty;
                        if (root.TryGetProperty("clean_text", out var cleanTextProp))
                        {
                            pdfCleanText = SanitizePiiText(cleanTextProp.GetString());
                        }

                        if (string.IsNullOrWhiteSpace(pdfCleanText) || pdfCleanText.Length < 50)
                        {
                            profile.InsufficientReason = "PDF_NOT_PARSED";
                            profile.HasSufficientData = false;
                            return profile;
                        }

                        // Trích xuất từ khóa kỹ thuật từ text PDF đã làm sạch
                        ExtractKeywordsFromText(pdfCleanText, skillsSet);
                        profile.Skills = skillsSet.ToList();
                        profile.CleanTextForEmbedding = pdfCleanText.Length > MaxEmbeddingTextLength 
                            ? pdfCleanText.Substring(0, MaxEmbeddingTextLength) 
                            : pdfCleanText;

                        // Tìm phần kinh nghiệm/dự án dựa trên tiêu đề đề mục trong PDF thay vì lấy bừa 1000 ký tự đầu
                        string extractedProjectText = ExtractProjectSectionFromText(pdfCleanText);
                        profile.ExperienceSummary = extractedProjectText;
                        profile.ProjectEvidenceText = extractedProjectText;

                        // Cho phép CV PDF tải lên đa ngành (kể cả ngoài nhóm TechTerms IT) được so khớp ngữ nghĩa nếu đủ nội dung
                        profile.HasSufficientData = pdfCleanText.Length >= 80;
                        profile.InsufficientReason = profile.HasSufficientData ? null : "PDF_PARSE_LOW_QUALITY";
                        return profile;
                    }

                    // TRƯỜNG HỢP 2: CV TẠO BẰNG VUE BUILDER
                    parsedSuccessfully = true;

                    // 1. General (JobTitle & Summary - Tuyệt đối không lấy FullName, Phone, Email, Address để tránh rò rỉ PII)
                    if (root.TryGetProperty("general", out var general))
                    {
                        if (general.TryGetProperty("jobTitle", out var jtProp))
                        {
                            var jt = StripHtml(jtProp.GetString());
                            if (!string.IsNullOrWhiteSpace(jt))
                            {
                                profile.Title = jt;
                                skillsSet.Add(jt);
                            }
                        }

                        if (general.TryGetProperty("summary", out var sumProp))
                        {
                            var sum = SanitizePiiText(sumProp.GetString());
                            if (!string.IsNullOrWhiteSpace(sum))
                            {
                                profile.Summary = sum;
                                ExtractKeywordsFromText(sum, skillsSet);
                            }
                        }
                    }

                    // 2. Sections (Hỗ trợ cả Object Dictionary Stage 0 và Array Legacy)
                    void ProcessSectionItems(string sId, JsonElement items, bool isVisible)
                    {
                        if (!isVisible) return;

                        sId = sId.ToLowerInvariant();
                        if (sId == "contact" || sId == "hobbies" || sId == "references" || sId == "activities" || sId == "additional")
                        {
                            return;
                        }

                        if (items.ValueKind != JsonValueKind.Array) return;

                        // 2.1 Kỹ năng
                        if (sId == "skills" || sId == "it_skills" || sId == "languages")
                        {
                            foreach (var item in items.EnumerateArray())
                            {
                                if (item.ValueKind == JsonValueKind.String)
                                {
                                    var strSkill = item.GetString()?.Trim();
                                    if (!string.IsNullOrWhiteSpace(strSkill)) skillsSet.Add(strSkill);
                                }
                                else if (item.TryGetProperty("name", out var nameProp))
                                {
                                    var name = StripHtml(nameProp.GetString())?.Trim();
                                    if (!string.IsNullOrWhiteSpace(name)) skillsSet.Add(name);
                                }
                            }
                        }
                        // 2.2 Kinh nghiệm & Dự án
                        else if (sId == "experience" || sId == "work" || sId == "project" || sId.StartsWith("custom_project"))
                        {
                            foreach (var item in items.EnumerateArray())
                            {
                                var itemParts = new List<string>();

                                // Role / Position
                                if (item.TryGetProperty("role", out var roleProp))
                                {
                                    var role = StripHtml(roleProp.GetString())?.Trim();
                                    if (!string.IsNullOrWhiteSpace(role)) itemParts.Add($"Vai trò: {role}");
                                }
                                else if (item.TryGetProperty("position", out var posProp))
                                {
                                    var pos = StripHtml(posProp.GetString())?.Trim();
                                    if (!string.IsNullOrWhiteSpace(pos)) itemParts.Add($"Vị trí: {pos}");
                                }

                                // Company / Project Name
                                if (item.TryGetProperty("company", out var compProp))
                                {
                                    var comp = StripHtml(compProp.GetString())?.Trim();
                                    if (!string.IsNullOrWhiteSpace(comp)) itemParts.Add($"Tại: {comp}");
                                }
                                else if (item.TryGetProperty("name", out var nameProp))
                                {
                                    var name = StripHtml(nameProp.GetString())?.Trim();
                                    if (!string.IsNullOrWhiteSpace(name)) itemParts.Add($"Dự án: {name}");
                                }

                                // Time / Period
                                var timeVal = item.TryGetProperty("time", out var timeProp) ? timeProp.GetString() :
                                             (item.TryGetProperty("period", out var pProp) ? pProp.GetString() : null);
                                if (!string.IsNullOrWhiteSpace(timeVal))
                                {
                                    var time = StripHtml(timeVal)?.Trim();
                                    if (!string.IsNullOrWhiteSpace(time)) itemParts.Add($"({time})");
                                }

                                // Description / Desc
                                var descVal = item.TryGetProperty("description", out var descProp) ? descProp.GetString() :
                                             (item.TryGetProperty("desc", out var dProp) ? dProp.GetString() : null);
                                if (!string.IsNullOrWhiteSpace(descVal))
                                {
                                    var desc = SanitizePiiText(StripHtml(descVal));
                                    if (!string.IsNullOrWhiteSpace(desc))
                                    {
                                        itemParts.Add(desc);
                                        projectDescBuilder.AppendLine(desc);
                                        ExtractKeywordsFromText(desc, skillsSet);
                                    }
                                }

                                if (itemParts.Count > 0)
                                {
                                    expBuilder.AppendLine("- " + string.Join(" | ", itemParts));
                                }
                            }
                        }
                        // 2.3 Học vấn
                        else if (sId == "education")
                        {
                            foreach (var item in items.EnumerateArray())
                            {
                                var eduParts = new List<string>();
                                var schoolVal = item.TryGetProperty("school", out var schoolProp) ? schoolProp.GetString() :
                                               (item.TryGetProperty("university", out var uProp) ? uProp.GetString() :
                                               (item.TryGetProperty("institution", out var instProp) ? instProp.GetString() : null));
                                if (!string.IsNullOrWhiteSpace(schoolVal))
                                {
                                    var school = StripHtml(schoolVal)?.Trim();
                                    if (!string.IsNullOrWhiteSpace(school)) eduParts.Add(school);
                                }

                                var majorVal = item.TryGetProperty("major", out var majorProp) ? majorProp.GetString() :
                                              (item.TryGetProperty("degree", out var degProp) ? degProp.GetString() : null);
                                if (!string.IsNullOrWhiteSpace(majorVal))
                                {
                                    var major = StripHtml(majorVal)?.Trim();
                                    if (!string.IsNullOrWhiteSpace(major)) eduParts.Add(major);
                                }

                                if (eduParts.Count > 0)
                                {
                                    eduBuilder.AppendLine("- " + string.Join(" - ", eduParts));
                                }
                            }
                        }
                    }

                    if (root.TryGetProperty("sections", out var sections))
                    {
                        // TRƯỜNG HỢP A: sections là Object Dictionary (Stage 0 Canonical)
                        if (sections.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var prop in sections.EnumerateObject())
                            {
                                var secObj = prop.Value;
                                bool isVis = !secObj.TryGetProperty("isVisible", out var visProp) || visProp.GetBoolean();
                                string sId = secObj.TryGetProperty("type", out var typeProp) ? (typeProp.GetString() ?? prop.Name) : prop.Name;
                                if (secObj.TryGetProperty("items", out var items))
                                {
                                    ProcessSectionItems(sId, items, isVis);
                                }
                            }
                        }
                        // TRƯỜNG HỢP B: sections là Array Legacy
                        else if (sections.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var section in sections.EnumerateArray())
                            {
                                var sId = section.TryGetProperty("id", out var idProp) ? idProp.GetString()?.ToLower() : string.Empty;
                                var isVisible = !section.TryGetProperty("isVisible", out var visProp) || visProp.GetBoolean();

                                if (!isVisible || string.IsNullOrEmpty(sId)) continue;

                                if (section.TryGetProperty("items", out var items))
                                {
                                    ProcessSectionItems(sId, items, isVisible);
                                }
                            }
                        }
                    }

                    // 3. Trích xuất bổ sung từ projection root.skills (nếu có)
                    if (root.TryGetProperty("skills", out var rootSkills) && rootSkills.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var sk in rootSkills.EnumerateArray())
                        {
                            if (sk.ValueKind == JsonValueKind.String)
                            {
                                var sName = sk.GetString()?.Trim();
                                if (!string.IsNullOrWhiteSpace(sName)) skillsSet.Add(sName);
                            }
                            else if (sk.TryGetProperty("name", out var nProp))
                            {
                                var sName = StripHtml(nProp.GetString())?.Trim();
                                if (!string.IsNullOrWhiteSpace(sName)) skillsSet.Add(sName);
                            }
                        }
                    }
                }
                catch
                {
                    // Lỗi phân tích cú pháp JSON
                    parsedSuccessfully = false;
                }
            }

            // Fallback nếu không có JSON hoặc JSON không đầy đủ
            if (!parsedSuccessfully)
            {
                if (!string.IsNullOrWhiteSpace(resume.JobTitle)) skillsSet.Add(resume.JobTitle.Trim());
                if (!string.IsNullOrWhiteSpace(resume.Title)) skillsSet.Add(resume.Title.Trim());
                if (!string.IsNullOrWhiteSpace(resume.Summary))
                {
                    profile.Summary = SanitizePiiText(resume.Summary);
                    ExtractKeywordsFromText(profile.Summary, skillsSet);
                }
            }

            profile.Skills = skillsSet.Where(s => !string.IsNullOrWhiteSpace(s) && s.Trim().Length >= 2).Distinct().ToList();
            profile.ExperienceSummary = expBuilder.ToString().Trim();
            profile.ProjectEvidenceText = projectDescBuilder.ToString().Trim();
            profile.EducationSummary = eduBuilder.ToString().Trim();

            // Xây dựng đoạn văn bản sạch dành riêng cho Sentence-Transformers biểu diễn vector (Blind Hiring - Không có PII)
            var cleanTextBuilder = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(profile.Title))
            {
                cleanTextBuilder.AppendLine($"Vị trí ứng tuyển: {profile.Title}");
            }
            if (profile.Skills.Count > 0)
            {
                cleanTextBuilder.AppendLine($"Kỹ năng chuyên môn: {string.Join(", ", profile.Skills)}");
            }
            if (!string.IsNullOrWhiteSpace(profile.Summary))
            {
                cleanTextBuilder.AppendLine($"Tóm tắt năng lực: {profile.Summary}");
            }
            if (!string.IsNullOrWhiteSpace(profile.ExperienceSummary))
            {
                cleanTextBuilder.AppendLine("Kinh nghiệm và Dự án thực tế:");
                cleanTextBuilder.AppendLine(profile.ExperienceSummary);
            }
            if (!string.IsNullOrWhiteSpace(profile.EducationSummary))
            {
                cleanTextBuilder.AppendLine("Học vấn:");
                cleanTextBuilder.AppendLine(profile.EducationSummary);
            }

            var cleanText = cleanTextBuilder.ToString().Trim();
            if (cleanText.Length > MaxEmbeddingTextLength)
            {
                cleanText = cleanText.Substring(0, MaxEmbeddingTextLength);
            }

            profile.CleanTextForEmbedding = cleanText;

            // Đánh giá tính đầy đủ của dữ liệu (yêu cầu tối thiểu kỹ năng hoặc văn bản đủ độ dài có ý nghĩa)
            bool hasValidSkills = profile.Skills.Count > 0;
            bool hasValidText = !string.IsNullOrWhiteSpace(cleanText) && cleanText.Length >= 50;

            profile.HasSufficientData = hasValidSkills && hasValidText;
            if (!profile.HasSufficientData)
            {
                profile.InsufficientReason = "EMPTY_CV";
            }

            return profile;
        }

        /// <summary>
        /// Bóc tách phần kinh nghiệm hoặc dự án từ text PDF theo các đề mục phổ biến
        /// </summary>
        private static string ExtractProjectSectionFromText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            var match = Regex.Match(
                text, 
                @"(?i)(?:kinh nghiệm làm việc|kinh nghiệm|dự án thực tế|dự án|work experience|projects?|employment history)\s*[:\n\r]",
                RegexOptions.Compiled
            );

            if (match.Success)
            {
                int startIndex = match.Index + match.Length;
                int remainingLength = text.Length - startIndex;
                int lengthToTake = Math.Min(remainingLength, 1500);
                return text.Substring(startIndex, lengthToTake).Trim();
            }

            // Nếu không tìm thấy header dự án rõ ràng, trả về rỗng để tránh nhận nhầm tiêu đề/kỹ năng ở đầu CV
            return string.Empty;
        }

        private static void ExtractKeywordsFromText(string text, HashSet<string> keywords)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var textLower = text.ToLower();
            foreach (var term in TechTerms)
            {
                var termLower = term.ToLower();
                // Với từ khóa ngắn 1-2 ký tự (C#, UI, UX, AI, Go), yêu cầu boundary để tránh bắt nhầm
                if (term.Length <= 2)
                {
                    if (Regex.IsMatch(text, $@"\b{Regex.Escape(term)}\b", RegexOptions.IgnoreCase))
                    {
                        keywords.Add(term);
                    }
                }
                else if (textLower.Contains(termLower))
                {
                    keywords.Add(term);
                }
            }
        }

        private static readonly Regex EmailRegex = new Regex(@"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", RegexOptions.Compiled);
        private static readonly Regex PhoneRegex = new Regex(@"(?:\+?\d{1,4}[-.\s]?)?(?:\(?\d{2,4}\)?[-.\s]?)?\d{3,4}[-.\s]?\d{3,4}\b", RegexOptions.Compiled);
        private static readonly Regex CitizenIdRegex = new Regex(@"\b(?:\d{9}|\d{12})\b", RegexOptions.Compiled);
        private static readonly Regex AddressRegex = new Regex(@"(?i)(?:địa chỉ|address|đ/c)\s*:\s*[^,\n\r]+(?:,[^,\n\r]+){1,3}", RegexOptions.Compiled);
        private static readonly Regex DobRegex = new Regex(@"(?i)(?:ngày sinh|dob|date of birth)\s*:\s*\d{1,2}[/-]\d{1,2}[/-]\d{4}", RegexOptions.Compiled);
        private static readonly Regex ProfileLinkRegex = new Regex(@"https?://(?:www\.)?(?:linkedin\.com/in|github\.com|facebook\.com)/[a-zA-Z0-9._-]+", RegexOptions.Compiled);

        /// <summary>
        /// Khử các mẫu định danh cá nhân (PII) phổ biến: Email, SĐT, CCCD, địa chỉ có nhãn, ngày sinh và link profile.
        /// Lưu ý kỹ thuật: Đây là giải pháp lọc theo mẫu quy tắc (Pattern-based mitigation) nhằm giảm thiểu rủi ro rò rỉ, 
        /// không cam kết loại bỏ 100% PII tự do không cấu trúc (như tên riêng hoặc địa chỉ không nhãn).
        /// </summary>
        public static string SanitizePiiText(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var text = StripHtml(input);
            text = EmailRegex.Replace(text, "[EMAIL]");
            text = AddressRegex.Replace(text, "[ADDRESS]");
            text = DobRegex.Replace(text, "[DOB]");
            text = ProfileLinkRegex.Replace(text, "[PROFILE_LINK]");
            text = PhoneRegex.Replace(text, "[PHONE]");
            text = CitizenIdRegex.Replace(text, "[ID]");
            return text.Trim();
        }

        private static string StripHtml(string? input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            return Regex.Replace(input, "<[^>]*>", "").Replace("&nbsp;", " ").Trim();
        }
    }
}

