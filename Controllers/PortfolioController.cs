using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.ViewModels;
using DoAnCS.Services;

namespace DoAnCS.Controllers
{
    [AllowAnonymous]
    public class PortfolioController : BaseController
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly IPublicShareAccessService _shareAccess;

        public PortfolioController(
            AppDbContext context,
            IMemoryCache cache,
            IPublicShareAccessService shareAccess)
        {
            _context = context;
            _cache = cache;
            _shareAccess = shareAccess;
        }

        /// <summary>
        /// Đường dẫn công khai bảo mật qua Slug CV: /p/{slug}
        /// Ví dụ: /p/nguyen-van-a-a3e090
        /// </summary>
        [HttpGet("/p/{slug}")]
        public async Task<IActionResult> SlugView(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
            {
                return RedirectToAction("Index", "Home");
            }

            // Chặn dò quét ID số qua /p/{id}: Slug chia sẻ hợp lệ không bao giờ toàn số
            if (Regex.IsMatch(slug.Trim(), @"^\d+$"))
            {
                return RenderNotFoundWithHeaders();
            }

            string normalizedSlug = _shareAccess.NormalizeSlug(slug);
            if (string.IsNullOrWhiteSpace(normalizedSlug))
            {
                return RenderNotFoundWithHeaders();
            }

            // 1. Tìm CV theo slug và kiểm tra phân quyền tập trung (Authorization + Passcode)
            var resume = await _context.Resumes
                .Include(r => r.User)
                .Include(r => r.ResumeSections)
                .FirstOrDefaultAsync(r => r.Slug == normalizedSlug);

            var access = await _shareAccess.EvaluateAccessAsync(HttpContext, resume);
            if (access.DeniedNotFound || resume == null)
            {
                return RenderNotFoundWithHeaders();
            }

            if (access.RequiresPasscode)
            {
                string gateRobots = _shareAccess.GetRobotsDirective(resume, isGateOrError: true);
                ViewData["RobotsMeta"] = gateRobots;
                _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, gateRobots, noStore: true);

                return View("PasscodeGate", new SharePasscodeGateViewModel
                {
                    Slug = resume.Slug ?? normalizedSlug,
                    TargetType = "portfolio",
                    ReturnUrl = $"/p/{resume.Slug ?? normalizedSlug}"
                });
            }

            var user = resume.User;
            if (user == null)
            {
                return RenderNotFoundWithHeaders();
            }

            // 2. Chống DoS & Thổi phồng lượt xem: Debounce ViewCount qua MemoryCache
            TryIncrementViewCount(resume);

            // 3. Lấy danh sách các CV công khai khác của ứng viên (không lộ các CV đang khóa bằng passcode khác trừ khi đã mở khóa / là owner)
            var candidatePublicResumes = await _context.Resumes
                .Where(r => r.UserID == user.UserID && r.IsPublic && !string.IsNullOrEmpty(r.Slug))
                .OrderByDescending(r => r.UpdatedAt)
                .ToListAsync();

            var visiblePublicResumes = candidatePublicResumes
                .Where(r => r.ResumeID == resume.ResumeID
                            || access.IsOwnerOrAdmin
                            || string.IsNullOrWhiteSpace(r.SharePasscodeHash)
                            || _shareAccess.HasValidPasscodeGrant(HttpContext, r))
                .ToList();

            // 4. Kiểm tra quyền xem thông tin liên hệ nhạy cảm (PII: Email, SĐT)
            bool isAuthorized = CheckViewerAuthorization(user.UserID);

            string robotsDirective = _shareAccess.GetRobotsDirective(resume);
            ViewData["RobotsMeta"] = robotsDirective;
            bool hasPasscode = !string.IsNullOrWhiteSpace(resume.SharePasscodeHash);
            _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, robotsDirective, noStore: hasPasscode || !resume.IsPublic);

            var model = BuildPortfolioViewModel(user, visiblePublicResumes, resume, isAuthorized);
            return View("Index", model);
        }

        /// <summary>
        /// Xác thực Passcode chia sẻ cho cả Portfolio (/p/{slug}) và CV (/cv/p/{slug}).
        /// Cấp Signed HttpOnly Cookie gắn với ShareTokenVersion khi thành công.
        /// </summary>
        [HttpPost("/p/{slug}/unlock")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnlockPasscode(string slug, [FromForm] string? passcode, [FromForm] string? targetType)
        {
            string normalizedSlug = _shareAccess.NormalizeSlug(slug);
            string normalizedTarget = string.Equals(targetType, "cv", StringComparison.OrdinalIgnoreCase) ? "cv" : "portfolio";

            if (string.IsNullOrWhiteSpace(normalizedSlug) || Regex.IsMatch(normalizedSlug, @"^\d+$"))
            {
                return RenderNotFoundWithHeaders();
            }

            var resume = await _context.Resumes
                .FirstOrDefaultAsync(r => r.Slug == normalizedSlug && r.IsPublic);

            if (resume == null || string.IsNullOrWhiteSpace(resume.SharePasscodeHash))
            {
                return RenderNotFoundWithHeaders();
            }

            var verify = _shareAccess.VerifyPasscodeWithRateLimit(HttpContext, resume, passcode);
            if (!verify.Success)
            {
                string gateRobots = _shareAccess.GetRobotsDirective(resume, isGateOrError: true);
                ViewData["RobotsMeta"] = gateRobots;
                _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, gateRobots, noStore: true);

                return View("PasscodeGate", new SharePasscodeGateViewModel
                {
                    Slug = resume.Slug ?? normalizedSlug,
                    TargetType = normalizedTarget,
                    ReturnUrl = normalizedTarget == "cv" ? $"/cv/p/{resume.Slug}" : $"/p/{resume.Slug}",
                    ErrorMessage = verify.ErrorMessage,
                    IsRateLimited = verify.IsRateLimited
                });
            }

            _shareAccess.IssuePasscodeGrantCookie(HttpContext, resume);
            string redirectUrl = normalizedTarget == "cv" ? $"/cv/p/{resume.Slug}" : $"/p/{resume.Slug}";
            return Redirect(redirectUrl);
        }

        /// <summary>
        /// Đường dẫn quản trị/xem trước nội bộ theo UserID: /portfolio/{id}
        /// Chặn hoàn toàn khách vãng lai dò quét ID tuần tự (chỉ Owner hoặc Admin mới được phép).
        /// </summary>
        [HttpGet("/portfolio/{id:int}")]
        public async Task<IActionResult> UserView(int id)
        {
            if (id <= 0) return RenderNotFoundWithHeaders();

            bool isOwnerOrAdmin = (CurrentUserId > 0 && CurrentUserId == id) || User.IsInRole("Admin");
            if (!isOwnerOrAdmin)
            {
                return RenderNotFoundWithHeaders();
            }

            var user = await _context.Users
                .Include(u => u.Resumes)
                .ThenInclude(r => r.ResumeSections)
                .FirstOrDefaultAsync(u => u.UserID == id);

            if (user == null)
            {
                return RenderNotFoundWithHeaders();
            }

            // Lọc danh sách CV công khai thực tế
            var publicResumes = user.Resumes
                .Where(r => r.IsPublic)
                .OrderByDescending(r => r.UpdatedAt)
                .ToList();

            // Chuẩn hóa URL bảo mật: Chuyển hướng sang /p/{slug} để không làm lộ UserID tuần tự trên thanh địa chỉ
            var featuredResume = publicResumes.FirstOrDefault();
            if (featuredResume != null && !string.IsNullOrEmpty(featuredResume.Slug))
            {
                return RedirectToAction(nameof(SlugView), new { slug = featuredResume.Slug });
            }

            string robotsDirective = _shareAccess.GetRobotsDirective(featuredResume, isGateOrError: true);
            ViewData["RobotsMeta"] = robotsDirective;
            _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, robotsDirective, noStore: true);

            bool isAuthorized = CheckViewerAuthorization(user.UserID);
            var model = BuildPortfolioViewModel(user, publicResumes, featuredResume, isAuthorized);
            return View("Index", model);
        }

        private IActionResult RenderNotFoundWithHeaders()
        {
            Response.StatusCode = 404;
            string robotsDirective = _shareAccess.GetRobotsDirective(null, isGateOrError: true);
            ViewData["RobotsMeta"] = robotsDirective;
            _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, robotsDirective, noStore: true);
            ViewBag.ErrorMessage = "Hồ sơ hoặc trang Portfolio này không tồn tại, hoặc chủ sở hữu đã tắt chế độ chia sẻ công khai.";
            return View("NotFound");
        }

        // ================= PRIVATE SECURITY & HELPER METHODS =================

        /// <summary>
        /// Kiểm tra quyền xem đầy đủ thông tin liên hệ nhạy cảm (PII):
        /// Chỉ cho phép: Chủ sở hữu hồ sơ, Nhà tuyển dụng đã xác thực, Quản trị viên.
        /// </summary>
        private bool CheckViewerAuthorization(int targetUserId)
        {
            if (User.Identity?.IsAuthenticated != true) return false;
            if (CurrentUserId > 0 && CurrentUserId == targetUserId) return true;
            if (User.IsInRole("Recruiter") || User.IsInRole("Admin")) return true;
            return false;
        }

        /// <summary>
        /// Cơ chế phòng chống DoS và gian lận lượt xem:
        /// Giới hạn mỗi IP chỉ được tăng tối đa 1 lượt xem cho 1 CV trong 30 phút.
        /// Bỏ qua các bot crawler tự động.
        /// </summary>
        private void TryIncrementViewCount(Resume resume)
        {
            try
            {
                if (CurrentUserId > 0 && CurrentUserId == resume.UserID) return;

                // Lọc bỏ bot/crawler phổ biến
                string userAgent = Request.Headers["User-Agent"].ToString().ToLowerInvariant();
                if (userAgent.Contains("bot") || userAgent.Contains("crawler") || userAgent.Contains("spider") || 
                    userAgent.Contains("curl") || userAgent.Contains("python-requests") || userAgent.Contains("postman"))
                {
                    return;
                }

                string clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                string cacheKey = $"portfolio_view_{resume.ResumeID}_{clientIp}";

                if (!_cache.TryGetValue(cacheKey, out _))
                {
                    resume.ViewCount += 1;
                    _context.SaveChanges();
                    _cache.Set(cacheKey, true, TimeSpan.FromMinutes(30));
                }
            }
            catch (Exception)
            {
                // Không để lỗi tăng view làm gián đoạn việc tải trang
            }
        }

        private PortfolioViewModel BuildPortfolioViewModel(User user, List<Resume> publicResumes, Resume? featuredResume, bool isAuthorized)
        {
            string hostUrl = $"{Request.Scheme}://{Request.Host}";
            string shareUrl = featuredResume != null && !string.IsNullOrEmpty(featuredResume.Slug)
                ? $"{hostUrl}/p/{featuredResume.Slug}"
                : $"{hostUrl}/portfolio/{user.UserID}";

            string? rawEmail = user.Email ?? featuredResume?.Email;
            string? rawPhone = user.Phone ?? featuredResume?.Phone;

            // BẢO MẬT PII: Tuyệt đối không phơi bày địa chỉ nhà riêng cụ thể (Address) ra trang công khai
            // Chỉ sử dụng Tỉnh/Thành phố hoặc Khu vực kỳ vọng (ExpectedLocation)
            string? safeLocation = !string.IsNullOrWhiteSpace(user.ExpectedLocation) 
                ? user.ExpectedLocation 
                : ExtractCityFromAddress(user.Address ?? featuredResume?.Address);

            var model = new PortfolioViewModel
            {
                UserID = user.UserID,
                FullName = !string.IsNullOrWhiteSpace(user.FullName) 
                    ? user.FullName 
                    : (featuredResume?.FullName ?? "Ứng viên chuyên nghiệp"),
                Email = rawEmail,
                Phone = rawPhone,
                MaskedEmail = MaskEmail(rawEmail),
                MaskedPhone = MaskPhone(rawPhone),
                ExpectedLocation = safeLocation,
                ExpectedSalary = user.ExpectedSalary,
                YearsOfExperience = user.YearsOfExperience,
                AvatarUrl = !string.IsNullOrWhiteSpace(user.AvatarUrl) 
                    ? user.AvatarUrl 
                    : featuredResume?.AvatarUrl,
                ProfessionalTitle = !string.IsNullOrWhiteSpace(user.ProfessionalTitle) 
                    ? user.ProfessionalTitle 
                    : (featuredResume?.JobTitle ?? "Chuyên viên phát triển"),
                Summary = !string.IsNullOrWhiteSpace(user.Summary) 
                    ? user.Summary 
                    : featuredResume?.Summary,
                IsOpenToWork = user.IsOpenToWork,
                IsPro = user.IsPro,
                IsViewerAuthorized = isAuthorized,
                IsOwner = CurrentUserId > 0 && CurrentUserId == user.UserID,
                TotalViews = publicResumes.Sum(r => r.ViewCount),
                PortfolioUrl = shareUrl,
                ActiveSlug = featuredResume?.Slug,
                HasPasscode = featuredResume != null && !string.IsNullOrWhiteSpace(featuredResume.SharePasscodeHash),
                AllowSearchIndexing = featuredResume != null && featuredResume.AllowSearchIndexing && string.IsNullOrWhiteSpace(featuredResume.SharePasscodeHash),
                SocialLinks = ParseSocialLinks(user.PortfolioLinks),
                Skills = ParseSkills(user.Skills),
                PublicResumes = publicResumes.Select(r => new PortfolioResumeItem
                {
                    ResumeID = r.ResumeID,
                    Title = string.IsNullOrWhiteSpace(r.Title) ? "Hồ sơ CV" : r.Title,
                    JobTitle = r.JobTitle,
                    Slug = r.Slug,
                    UpdatedAt = r.UpdatedAt,
                    ViewCount = r.ViewCount,
                    FileUploadUrl = r.FileUploadUrl,
                    HasPasscode = !string.IsNullOrWhiteSpace(r.SharePasscodeHash),
                    IsVueCV = (r.Title != null && r.Title.StartsWith("CV Vue:")) || !string.IsNullOrEmpty(r.JsonContent)
                }).ToList()
            };

            if (featuredResume != null)
            {
                model.FeaturedResume = model.PublicResumes.FirstOrDefault(r => r.ResumeID == featuredResume.ResumeID);
                model.TimelineItems = ExtractTimelineItems(featuredResume);
            }

            return model;
        }

        /// <summary>
        /// BẢO MẬT XSS: Kiểm tra và chuẩn hóa các liên kết mạng xã hội / portfolio
        /// Nghiêm cấm hoàn toàn các pseudo-protocol nguy hiểm như javascript:, data:, vbscript:
        /// </summary>
        private List<PortfolioSocialLink> ParseSocialLinks(string? rawLinks)
        {
            var result = new List<PortfolioSocialLink>();
            if (string.IsNullOrWhiteSpace(rawLinks)) return result;

            var lines = rawLinks.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                // 1. Kiểm tra URL tuyệt đối hợp lệ và chỉ cho phép http / https
                if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
                {
                    // Thử tự động thêm https:// nếu người dùng chỉ gõ domain
                    if (Uri.TryCreate("https://" + trimmed, UriKind.Absolute, out var httpsUri) &&
                        (httpsUri.Scheme == Uri.UriSchemeHttp || httpsUri.Scheme == Uri.UriSchemeHttps))
                    {
                        uri = httpsUri;
                        trimmed = httpsUri.ToString();
                    }
                    else
                    {
                        continue;
                    }
                }

                if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                {
                    // Chặn đứng hoàn toàn tấn công XSS qua link javascript: hoặc data:
                    continue;
                }

                var lower = uri.Host.ToLowerInvariant();
                var item = new PortfolioSocialLink { Url = trimmed };

                if (lower.Contains("github.com"))
                {
                    item.Title = "GitHub";
                    item.IconClass = "bi-github";
                    item.BadgeClass = "bg-dark";
                }
                else if (lower.Contains("linkedin.com"))
                {
                    item.Title = "LinkedIn";
                    item.IconClass = "bi-linkedin";
                    item.BadgeClass = "bg-primary";
                }
                else if (lower.Contains("facebook.com") || lower.Contains("fb.com"))
                {
                    item.Title = "Facebook";
                    item.IconClass = "bi-facebook";
                    item.BadgeClass = "bg-primary";
                }
                else if (lower.Contains("youtube.com") || lower.Contains("youtu.be"))
                {
                    item.Title = "YouTube";
                    item.IconClass = "bi-youtube";
                    item.BadgeClass = "bg-danger";
                }
                else if (lower.Contains("twitter.com") || lower.Contains("x.com"))
                {
                    item.Title = "X / Twitter";
                    item.IconClass = "bi-twitter-x";
                    item.BadgeClass = "bg-dark";
                }
                else if (lower.Contains("gitlab.com"))
                {
                    item.Title = "GitLab";
                    item.IconClass = "bi-git";
                    item.BadgeClass = "bg-warning text-dark";
                }
                else
                {
                    item.Title = "Website / Portfolio";
                    item.IconClass = "bi-globe";
                    item.BadgeClass = "bg-secondary";
                }

                result.Add(item);
            }

            return result;
        }

        private List<string> ParseSkills(string? rawSkills)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(rawSkills)) return result;

            var tokens = rawSkills.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var token in tokens)
            {
                var s = token.Trim();
                if (!string.IsNullOrEmpty(s) && !result.Contains(s, StringComparer.OrdinalIgnoreCase))
                {
                    result.Add(s);
                }
            }

            return result;
        }

        private List<PortfolioTimelineItem> ExtractTimelineItems(Resume resume)
        {
            var timeline = new List<PortfolioTimelineItem>();
            if (resume == null) return timeline;

            // 1. Ưu tiên trích xuất từ JsonContent (Đặc biệt dành cho CV Canvas Beta và Vue Builder chuẩn Stage 0)
            if (!string.IsNullOrWhiteSpace(resume.JsonContent))
            {
                try
                {
                    using var doc = JsonDocument.Parse(resume.JsonContent);
                    var root = doc.RootElement;

                    if (root.TryGetProperty("sections", out JsonElement sectionsJson))
                    {
                        // TRƯỜNG HỢP A: sections là Dictionary/Object chuẩn Stage 0 (Canvas Beta: sections.experience, sections.education, ...)
                        if (sectionsJson.ValueKind == JsonValueKind.Object)
                        {
                            foreach (JsonProperty prop in sectionsJson.EnumerateObject())
                            {
                                string secKey = prop.Name.ToLowerInvariant();
                                var secObj = prop.Value;

                                // BẢO MẬT QUYỀN RIÊNG TƯ: Tuyệt đối bỏ qua các section bị ẩn (isVisible == false)
                                if (secObj.TryGetProperty("isVisible", out var isVisProp) && isVisProp.ValueKind == JsonValueKind.False)
                                {
                                    continue;
                                }

                                string category = "";
                                if (secKey.Contains("experience") || secKey.Contains("work")) category = "Experience";
                                else if (secKey.Contains("education")) category = "Education";
                                else if (secKey.Contains("project")) category = "Project";

                                if (string.IsNullOrEmpty(category)) continue;

                                if (secObj.TryGetProperty("items", out JsonElement itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (JsonElement it in itemsEl.EnumerateArray())
                                    {
                                        var item = MapJsonElementToTimeline(it, category);
                                        if (item != null) timeline.Add(item);
                                    }
                                }
                            }
                        }
                        // TRƯỜNG HỢP B: sections là Array (mảng phần tử legacy của Vue)
                        else if (sectionsJson.ValueKind == JsonValueKind.Array)
                        {
                            foreach (JsonElement section in sectionsJson.EnumerateArray())
                            {
                                // BẢO MẬT QUYỀN RIÊNG TƯ: Bỏ qua section bị ẩn
                                if (section.TryGetProperty("isVisible", out var isVisProp) && isVisProp.ValueKind == JsonValueKind.False)
                                {
                                    continue;
                                }

                                string secId = "";
                                if (section.TryGetProperty("id", out JsonElement idEl))
                                    secId = idEl.GetString()?.ToLowerInvariant() ?? "";
                                else if (section.TryGetProperty("type", out JsonElement typeEl))
                                    secId = typeEl.GetString()?.ToLowerInvariant() ?? "";

                                string category = "";
                                if (secId.Contains("experience") || secId.Contains("work")) category = "Experience";
                                else if (secId.Contains("education")) category = "Education";
                                else if (secId.Contains("project")) category = "Project";

                                if (string.IsNullOrEmpty(category)) continue;

                                if (section.TryGetProperty("items", out JsonElement itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (JsonElement it in itemsEl.EnumerateArray())
                                    {
                                        var item = MapJsonElementToTimeline(it, category);
                                        if (item != null) timeline.Add(item);
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception)
                {
                    // Fallback sang các nguồn phụ bên dưới nếu JsonContent bị lỗi
                }
            }

            // 2. Fallback sang ResumeSections nếu JsonContent chưa có timeline
            if (!timeline.Any() && resume.ResumeSections != null && resume.ResumeSections.Any())
            {
                var expSection = resume.ResumeSections.FirstOrDefault(s => s.SectionType.Equals("Experience", StringComparison.OrdinalIgnoreCase));
                if (expSection != null && !string.IsNullOrWhiteSpace(expSection.ContentJSON))
                {
                    ParseSectionItems(expSection.ContentJSON, "Experience", timeline);
                }

                var eduSection = resume.ResumeSections.FirstOrDefault(s => s.SectionType.Equals("Education", StringComparison.OrdinalIgnoreCase));
                if (eduSection != null && !string.IsNullOrWhiteSpace(eduSection.ContentJSON))
                {
                    ParseSectionItems(eduSection.ContentJSON, "Education", timeline);
                }

                var prjSection = resume.ResumeSections.FirstOrDefault(s => s.SectionType.Equals("Projects", StringComparison.OrdinalIgnoreCase) || s.SectionType.Equals("Project", StringComparison.OrdinalIgnoreCase));
                if (prjSection != null && !string.IsNullOrWhiteSpace(prjSection.ContentJSON))
                {
                    ParseSectionItems(prjSection.ContentJSON, "Project", timeline);
                }
            }

            return timeline;
        }

        private void ParseSectionItems(string json, string category, List<PortfolioTimelineItem> targetList)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement el in doc.RootElement.EnumerateArray())
                    {
                        var item = MapJsonElementToTimeline(el, category);
                        if (item != null) targetList.Add(item);
                    }
                }
            }
            catch (Exception)
            {
                // Bỏ qua nếu json không hợp lệ
            }
        }

        private PortfolioTimelineItem? MapJsonElementToTimeline(JsonElement el, string category)
        {
            string title = "";
            string subtitle = "";
            string time = "";
            string desc = "";

            if (category == "Experience")
            {
                title = GetJsonString(el, "role", "position", "title");
                subtitle = GetJsonString(el, "company", "organization", "name");
                time = GetJsonString(el, "period", "time", "duration", "year", "date");
                desc = GetJsonString(el, "desc", "description");

                if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(subtitle)) return null;

                return new PortfolioTimelineItem
                {
                    Category = "Experience",
                    Title = !string.IsNullOrWhiteSpace(title) ? title : "Kinh nghiệm làm việc",
                    Subtitle = subtitle,
                    Time = time,
                    Description = CleanHtml(desc),
                    IconClass = "bi-briefcase-fill",
                    BadgeClass = "bg-primary"
                };
            }
            else if (category == "Education")
            {
                title = GetJsonString(el, "major", "degree", "title", "role");
                subtitle = GetJsonString(el, "school", "university", "institution", "company");
                time = GetJsonString(el, "year", "period", "time", "date");
                string gradType = GetJsonString(el, "gradType", "gpa", "grade");
                desc = GetJsonString(el, "desc", "description");

                if (!string.IsNullOrWhiteSpace(gradType))
                {
                    desc = string.IsNullOrWhiteSpace(desc) ? $"Xếp loại: {gradType}" : $"Xếp loại: {gradType}\n{desc}";
                }

                if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(subtitle)) return null;

                return new PortfolioTimelineItem
                {
                    Category = "Education",
                    Title = !string.IsNullOrWhiteSpace(title) ? title : "Quá trình học vấn",
                    Subtitle = subtitle,
                    Time = time,
                    Description = CleanHtml(desc),
                    IconClass = "bi-mortarboard-fill",
                    BadgeClass = "bg-success"
                };
            }
            else if (category == "Project")
            {
                title = GetJsonString(el, "name", "title");
                subtitle = GetJsonString(el, "role", "position");
                time = GetJsonString(el, "time", "duration", "year");
                desc = GetJsonString(el, "desc", "description");

                if (string.IsNullOrWhiteSpace(title)) return null;

                return new PortfolioTimelineItem
                {
                    Category = "Project",
                    Title = title,
                    Subtitle = !string.IsNullOrWhiteSpace(subtitle) ? $"Vai trò: {subtitle}" : null,
                    Time = time,
                    Description = CleanHtml(desc),
                    IconClass = "bi-kanban-fill",
                    BadgeClass = "bg-info text-dark"
                };
            }

            return null;
        }

        private static string GetJsonString(JsonElement el, params string[] propertyNames)
        {
            foreach (var prop in propertyNames)
            {
                if (el.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.String)
                {
                    var str = val.GetString();
                    if (!string.IsNullOrWhiteSpace(str)) return str.Trim();
                }
            }
            return string.Empty;
        }

        private static string CleanHtml(string? html)
        {
            if (string.IsNullOrWhiteSpace(html)) return string.Empty;
            var decoded = System.Net.WebUtility.HtmlDecode(html);
            var withBreaks = Regex.Replace(decoded, @"<br\s*/?>|</p>|</li>", "\n", RegexOptions.IgnoreCase);
            var clean = Regex.Replace(withBreaks, @"<[^>]+>", "");
            return clean.Trim();
        }

        /// <summary>
        /// BẢO MẬT PII: Che email nhạy cảm dạng n***2@gmail.com
        /// </summary>
        public static string MaskEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return string.Empty;
            var parts = email.Split('@');
            if (parts.Length != 2) return "***@***";
            var name = parts[0];
            var domain = parts[1];
            if (name.Length <= 2)
            {
                return $"{name[0]}***@{domain}";
            }
            return $"{name[0]}***{name[^1]}@{domain}";
        }

        /// <summary>
        /// BẢO MẬT PII: Che số điện thoại nhạy cảm dạng 098 ••• ••34
        /// </summary>
        public static string MaskPhone(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return string.Empty;
            var clean = Regex.Replace(phone, @"[^\d+]", "");
            if (clean.Length <= 4) return "****";
            if (clean.Length <= 7) return $"{clean[..2]}***{clean[^2..]}";
            return $"{clean[..3]} ••• ••{clean[^2..]}";
        }

        /// <summary>
        /// BẢO MẬT PII: Chỉ trích xuất Tỉnh/Thành phố từ địa chỉ cụ thể, không để lộ số nhà/ngõ hẻm
        /// </summary>
        private static string? ExtractCityFromAddress(string? fullAddress)
        {
            if (string.IsNullOrWhiteSpace(fullAddress)) return null;
            var parts = fullAddress.Split(new[] { ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0)
            {
                return parts[^1].Trim(); // Lấy phần tử cuối cùng (thường là Tỉnh/Thành phố)
            }
            return "Việt Nam";
        }
    }
}
