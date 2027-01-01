using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using X.PagedList;
using X.PagedList.Extensions;

namespace DoAnCS.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly JobApiService _jobApiService;
        private readonly IWebHostEnvironment _env;
        private readonly IResumeDataExtractor _resumeDataExtractor;
        private readonly IJobMatchingAiService _jobMatchingAiService;
        private readonly IJobVectorIndexService _jobVectorIndexService;
        private readonly ILogger<HomeController> _logger;

        public HomeController(
            AppDbContext context,
            JobApiService jobApiService,
            IWebHostEnvironment env,
            IResumeDataExtractor resumeDataExtractor,
            IJobMatchingAiService jobMatchingAiService,
            IJobVectorIndexService jobVectorIndexService,
            ILogger<HomeController> logger)
        {
            _context = context;
            _jobApiService = jobApiService;
            _env = env;
            _resumeDataExtractor = resumeDataExtractor;
            _jobMatchingAiService = jobMatchingAiService;
            _jobVectorIndexService = jobVectorIndexService;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            // 1. Lấy 8 Job mới nhất từ Database (lưới 4x2 trên trang chủ)
            var jobsFromDb = await _context.Jobs
                .Include(j => j.Company)
                .Where(j => j.Status == 1)
                .OrderByDescending(j => j.CreatedAt)
                .Take(8)
                .ToListAsync();

            // 2. Mapping sang JobDto
            var mappedJobs = jobsFromDb.Select(j => new JobDto
            {
                job_id = j.JobID.ToString(),
                job_title = j.Title,
                employer_name = j.Company?.Name ?? string.Empty,
                employer_logo = j.Company?.LogoUrl ?? string.Empty,
                job_city = !string.IsNullOrEmpty(j.Location) ? j.Location : (j.Company?.Address ?? "Toàn quốc"),
                job_description = j.Description ?? string.Empty,
                job_apply_link = j.Company?.Website ?? "#"
            }).ToList();

            // 3. Nạp vào đúng thuộc tính LatestJobs & Kho mẫu CV Canvas chính thức
            var canvasTemplates = (await CanvasTemplateService.GetTemplatesAsync(_context)).ToList();
            var viewModel = new HomeViewModel
            {
                LatestJobs = mappedJobs.ToPagedList(1, 8), // Hiển thị 8 việc làm (4x2) trên trang chủ
                PopularTemplates = new List<Template>(),
                CanvasTemplates = canvasTemplates,
                VueTemplates = await _context.VueTemplates
                    .Where(t => t.IsActive == true)
                    .ToListAsync(),
                PartnerCompanies = await _context.Companies
                    .Where(c => !string.IsNullOrEmpty(c.LogoUrl))
                    .OrderByDescending(c => c.CreatedAt)
                    .Take(15)
                    .ToListAsync()
            };

            return View(viewModel);
        }

        // SỬA: Thêm tham số int? page + lọc nhiều Tech phổ biến & Cấp bậc IT
        public async Task<IActionResult> Jobs(int? page, string? searchQuery, List<string>? specialties, List<string>? selectedCompanies, string? selectedProvince, string? selectedDistrict, string? sortBy, int? selectedResumeId, List<string>? selectedTechs = null, List<string>? selectedLevels = null)
        {
            // 1. Khởi tạo Query lấy từ Database
            IQueryable<Job> query = _context.Jobs.Include(j => j.Company)
            .Where(j => j.Status == 1);

            // Làm sạch tham số lọc (tránh ASP.NET Core bind ?specialties= rỗng thành [null] gây lỗi Contains(NULL) ra 0 việc làm)
            searchQuery = searchQuery?.Trim();
            selectedProvince = selectedProvince?.Trim();
            selectedDistrict = selectedDistrict?.Trim();
            specialties = specialties?
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
            selectedCompanies = selectedCompanies?
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
            selectedTechs = selectedTechs?
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
            selectedLevels = selectedLevels?
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => l.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();

            // 2. Bộ lọc tìm kiếm theo từ khóa đa cụm + Tên công ty + Fallback xếp hạng độ khớp từ khóa
            List<List<string>>? pendingPhraseGroups = null;
            List<string> allDistinctSearchWords = new();
            if (!string.IsNullOrEmpty(searchQuery))
            {
                var rawQueryTokens = searchQuery
                    .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if ((rawQueryTokens.Count > 1 && rawQueryTokens.All(IsKnownTechFilterToken))
                    || (rawQueryTokens.Count == 1 && IsKnownTechFilterToken(rawQueryTokens[0])))
                {
                    var expandedQueryTerms = ExpandTechFilterTokens(rawQueryTokens);
                    allDistinctSearchWords = expandedQueryTerms;
                    query = query.Where(BuildJobAnyTermPredicate(expandedQueryTerms));
                }
                else
                {
                    pendingPhraseGroups = ParseJobSearchPhraseGroups(searchQuery);
                    allDistinctSearchWords = pendingPhraseGroups
                        .SelectMany(g => g)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
            }

            // 2.5. Bộ lọc Tech phổ biến chọn nhiều (tương thích ngược URL cũ có selectedTechs)
            if (selectedTechs.Any())
            {
                var distinctTechTerms = ExpandTechFilterTokens(selectedTechs);
                query = query.Where(j => distinctTechTerms.Any(kw =>
                    j.Title.Contains(kw) ||
                    (j.Description != null && j.Description.Contains(kw)) ||
                    (j.Requirements != null && j.Requirements.Contains(kw))));
            }

            // 2.6. Bộ lọc Cấp bậc IT chọn nhiều (Dropdown checkbox)
            if (selectedLevels.Any())
            {
                var expandedLevelTerms = new List<string>();
                foreach (var lv in selectedLevels)
                {
                    switch (lv.ToLowerInvariant())
                    {
                        case "intern":
                            expandedLevelTerms.AddRange(new[] { "intern", "thực tập" });
                            break;
                        case "fresher":
                            expandedLevelTerms.AddRange(new[] { "fresher", "mới ra trường" });
                            break;
                        case "middle":
                            expandedLevelTerms.AddRange(new[] { "middle", "mid-level", "mid " });
                            break;
                        default:
                            expandedLevelTerms.Add(lv);
                            break;
                    }
                }
                var distinctLevelTerms = expandedLevelTerms.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                query = query.Where(j => distinctLevelTerms.Any(kw =>
                    j.Title.Contains(kw) ||
                    (j.Description != null && j.Description.Contains(kw)) ||
                    (j.Requirements != null && j.Requirements.Contains(kw))));
            }

            // 3. Bộ lọc theo Chuyên môn (Checkboxes / Combobox)
            if (specialties.Any())
            {
                // Lọc những Job mà Tiêu đề hoặc Mô tả có chứa các từ khóa chuyên môn hợp lệ
                query = query.Where(j => specialties.Any(s => j.Title.Contains(s) || (j.Description != null && j.Description.Contains(s))));
            }
            // 4. Bộ lọc theo Công ty (Checkboxes)
            if (selectedCompanies.Any())
            {
                query = query.Where(j => selectedCompanies.Contains(j.Company.Name));
            }

            // 4.5. Bộ lọc theo Địa điểm (Tỉnh/Thành phố và Quận/Huyện)
            if (!string.IsNullOrEmpty(selectedProvince))
            {
                if (!string.IsNullOrEmpty(selectedDistrict))
                {
                    query = query.Where(j => 
                        (!string.IsNullOrEmpty(j.Location) && j.Location.Contains(selectedDistrict) && j.Location.Contains(selectedProvince)) ||
                        (string.IsNullOrEmpty(j.Location) && j.Company != null && !string.IsNullOrEmpty(j.Company.Address) && j.Company.Address.Contains(selectedDistrict) && j.Company.Address.Contains(selectedProvince))
                    );
                }
                else
                {
                    query = query.Where(j => 
                        (!string.IsNullOrEmpty(j.Location) && j.Location.Contains(selectedProvince)) ||
                        (string.IsNullOrEmpty(j.Location) && j.Company != null && !string.IsNullOrEmpty(j.Company.Address) && j.Company.Address.Contains(selectedProvince))
                    );
                }
            }

            // 4.6. Áp dụng tìm kiếm đa từ khóa + Tên công ty (ưu tiên khớp AND trong từng cụm; tự động fallback sang OR xếp hạng độ khớp nếu 0 kết quả)
            bool usedKeywordOrFallback = false;
            if (pendingPhraseGroups != null && pendingPhraseGroups.Count > 0)
            {
                var strictPredicate = BuildJobPhraseGroupsPredicate(pendingPhraseGroups);
                var strictQuery = query.Where(strictPredicate);
                if (await strictQuery.AnyAsync())
                {
                    query = strictQuery;
                }
                else if (allDistinctSearchWords.Count >= 2)
                {
                    var fallbackWords = allDistinctSearchWords.Where(w => w.Length >= 2).ToList();
                    if (fallbackWords.Count > 0)
                    {
                        query = query.Where(BuildJobAnyTermPredicate(fallbackWords));
                        usedKeywordOrFallback = true;
                    }
                    else
                    {
                        query = strictQuery;
                    }
                }
                else
                {
                    query = strictQuery;
                }
            }

            // 4. Sắp xếp (nếu không chọn salary thì sắp xếp theo ngày tạo mới nhất + JobID giảm dần để cố định phân trang toàn cục)
            if (sortBy != "salary")
            {
                query = query.OrderByDescending(j => j.CreatedAt).ThenByDescending(j => j.JobID);
            }

            // === MATCHING LOGIC: So khớp kỹ năng CV với yêu cầu công việc ===
            var matchScores = new Dictionary<string, int>(); // job_id (string) -> MatchScore %
            var matchDetails = new Dictionary<string, JobMatchDetail>(); // job_id (string) -> Chi tiết giải thích
            var userIdClaim = User.FindFirst("UserID")?.Value;
            List<Resume>? userResumes = null;
            Resume? selectedResume = null;
            List<string>? userSkills = null;

            if (userIdClaim != null && int.TryParse(userIdClaim, out int userId))
            {
                // Chỉ lấy các CV đã được người dùng đẩy lên /Account/Profile?t=cv (IsPublic == true, tối đa 4 CV,
                // bao gồm cả CV tạo trong hệ thống Vue/Canvas và CV PDF tải lên từ bên ngoài)
                userResumes = await _context.Resumes
                    .Where(r => r.UserID == userId && r.IsPublic)
                    .OrderByDescending(r => r.UpdatedAt)
                    .Take(4)
                    .ToListAsync();

                ViewBag.HasAnyResumeInAccount = userResumes.Any()
                    || await _context.Resumes.AnyAsync(r => r.UserID == userId);

                // Xác định CV được chọn trong tập CV đã đẩy lên Profile (ưu tiên query -> Cookie ghi nhớ theo userId -> CV mới nhất)
                string prefCookieKey = $"SmartCV_PreferredMatchResume_{userId}";
                if (selectedResumeId.HasValue)
                {
                    selectedResume = userResumes.FirstOrDefault(r => r.ResumeID == selectedResumeId.Value);
                    if (selectedResume != null)
                    {
                        Response.Cookies.Append(prefCookieKey, selectedResume.ResumeID.ToString(), new CookieOptions
                        {
                            HttpOnly = true,
                            SameSite = SameSiteMode.Lax,
                            IsEssential = true,
                            Expires = DateTimeOffset.UtcNow.AddDays(30)
                        });
                    }
                }
                else if (Request.Cookies.TryGetValue(prefCookieKey, out string? savedResumeIdStr)
                         && int.TryParse(savedResumeIdStr, out int savedResumeId))
                {
                    selectedResume = userResumes.FirstOrDefault(r => r.ResumeID == savedResumeId);
                }
                selectedResume ??= userResumes.FirstOrDefault();

                if (selectedResume != null)
                {
                    // Trích xuất kỹ năng từ CV
                    userSkills = ExtractSkillsFromResume(selectedResume);
                    ViewBag.SelectedResumeId = selectedResume.ResumeID;
                }

                // Lấy danh sách việc làm yêu thích của người dùng
                var savedJobsList = await _context.SavedJobs
                    .Include(s => s.Job)
                        .ThenInclude(j => j.Company)
                    .Where(s => s.UserId == userId)
                    .OrderByDescending(s => s.SavedAt)
                    .ToListAsync();

                ViewBag.SavedJobIds = savedJobsList.Select(s => s.JobId).ToHashSet();
                ViewBag.SavedJobs = savedJobsList;

                // Danh sách việc đã ứng tuyển (chưa hủy/rút) để khóa nút Ứng tuyển nhanh trùng lặp
                var appliedJobIds = await _context.Applications
                    .AsNoTracking()
                    .Where(a => a.Resume != null && a.Resume.UserID == userId && a.Status != "Withdrawn")
                    .Select(a => a.JobID)
                    .Distinct()
                    .ToListAsync();
                ViewBag.AppliedJobIds = appliedJobIds.ToHashSet();
            }

            if (ViewBag.SavedJobIds == null)
            {
                ViewBag.SavedJobIds = new HashSet<int>();
                ViewBag.SavedJobs = new List<SavedJob>();
            }
            if (ViewBag.AppliedJobIds == null)
            {
                ViewBag.AppliedJobIds = new HashSet<int>();
            }

            // Trích xuất hồ sơ sạch trước bước phân trang để hỗ trợ Global Semantic Ranking toàn bộ kho việc làm
            CandidateMatchProfile? candidateProfile = null;
            bool isCvEmpty = false;
            if (selectedResume != null)
            {
                candidateProfile = _resumeDataExtractor.ExtractProfile(selectedResume);
                isCvEmpty = !candidateProfile.HasSufficientData;
                userSkills = candidateProfile.Skills;
            }

            // Mặc định 'match' (Phù hợp nhất AI) khi user đã có CV trên Profile và chưa chọn kiểu sắp xếp khác
            string effectiveSortBy = !string.IsNullOrWhiteSpace(sortBy)
                ? sortBy.Trim().ToLowerInvariant()
                : (selectedResume != null && !isCvEmpty ? "match" : "latest");
            if (effectiveSortBy == "match" && (selectedResume == null || isCvEmpty))
            {
                effectiveSortBy = "latest";
            }

            // Cấu hình phân trang và sắp xếp dữ liệu
            int pageSize = 10; // Mỗi trang hiện 10 tin
            int pageNumber = page ?? 1;
            int totalItemCount;
            List<Job> jobsRaw;
            bool isGlobalAiRanking = false;
            bool aiGlobalIndexing = false;

            if (effectiveSortBy == "match" && candidateProfile != null && !isCvEmpty)
            {
                // Vòng 1 Toàn cục: lấy danh sách JobID thỏa mãn bộ lọc hiện tại (chỉ select ID, cực nhẹ)
                var filteredIds = await query
                    .OrderByDescending(j => j.CreatedAt)
                    .ThenByDescending(j => j.JobID)
                    .Select(j => j.JobID)
                    .ToListAsync();

                totalItemCount = filteredIds.Count;
                int totalPages = Math.Max(1, (int)Math.Ceiling((double)totalItemCount / pageSize));
                pageNumber = Math.Clamp(pageNumber, 1, totalPages);

                List<int> pageIds;
                var rankRes = totalItemCount > 0
                    ? await _jobVectorIndexService.RankJobIdsAsync(candidateProfile, filteredIds)
                    : null;

                // Dùng kết quả xếp hạng toàn cục nếu chỉ mục đã phủ ít nhất 50% số tin thỏa bộ lọc
                if (rankRes != null && rankRes.Success && rankRes.RankedJobIds.Count > 0
                    && rankRes.IndexedCount > 0 && rankRes.IndexedCount * 2 >= filteredIds.Count)
                {
                    var parsedRankedIds = rankRes.RankedJobIds
                        .Select(s => int.TryParse(s, out int idVal) ? idVal : 0)
                        .Where(idVal => idVal > 0)
                        .ToList();

                    pageIds = parsedRankedIds.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
                    isGlobalAiRanking = true;
                }
                else
                {
                    // Fallback tức thì không bắt chờ nếu BackgroundService đang warm-up trong vài giây đầu
                    pageIds = filteredIds.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
                    aiGlobalIndexing = _jobVectorIndexService.IsWarmingUp;
                }

                var loadedJobs = pageIds.Count > 0
                    ? await _context.Jobs
                        .Include(j => j.Company)
                        .Where(j => pageIds.Contains(j.JobID))
                        .ToListAsync()
                    : new List<Job>();

                // Giữ đúng thứ tự xếp hạng toàn cục theo pageIds
                jobsRaw = pageIds
                    .Select(id => loadedJobs.FirstOrDefault(j => j.JobID == id))
                    .Where(j => j != null)
                    .ToList()!;
            }
            else if (effectiveSortBy == "salary")
            {
                // Lấy toàn bộ danh sách tóm tắt các tin thỏa mãn bộ lọc để sắp xếp theo lương chính xác 100%
                // (Chỉ nạp 3 trường nhẹ JobID, Salary, CreatedAt trên RAM; đảm bảo không sót tin và phân trang toàn vẹn)
                var candidateSummary = await query
                    .Select(j => new { j.JobID, j.Salary, j.CreatedAt })
                    .ToListAsync();

                var sortedIds = candidateSummary
                    .OrderByDescending(j => ParseMaxSalary(j.Salary))
                    .ThenByDescending(j => j.CreatedAt)
                    .ThenByDescending(j => j.JobID)
                    .Select(j => j.JobID)
                    .ToList();

                totalItemCount = sortedIds.Count;
                int totalPages = (int)Math.Ceiling((double)totalItemCount / pageSize);
                if (totalPages < 1) totalPages = 1;
                if (pageNumber < 1) pageNumber = 1;
                else if (pageNumber > totalPages) pageNumber = totalPages;

                var pageIds = sortedIds.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();

                var loadedJobs = await _context.Jobs
                    .Include(j => j.Company)
                    .Where(j => pageIds.Contains(j.JobID))
                    .ToListAsync();

                // Giữ đúng thứ tự sắp xếp lương theo pageIds
                jobsRaw = pageIds
                    .Select(id => loadedJobs.FirstOrDefault(j => j.JobID == id))
                    .Where(j => j != null)
                    .ToList()!;
            }
            else if (!string.IsNullOrWhiteSpace(searchQuery) && allDistinctSearchWords.Count > 0 && (usedKeywordOrFallback || effectiveSortBy == "latest"))
            {
                // Xếp hạng ưu tiên theo độ khớp từ khóa (Tiêu đề & Tên Công ty > Yêu cầu & Địa điểm > Mô tả), sau đó mới tới ngày đăng mới nhất
                var searchCandidates = await query
                    .Select(j => new
                    {
                        j.JobID,
                        j.Title,
                        CompanyName = j.Company != null ? j.Company.Name : string.Empty,
                        j.Location,
                        j.Requirements,
                        j.Description,
                        j.CreatedAt
                    })
                    .ToListAsync();

                var rankedIds = searchCandidates
                    .OrderByDescending(c => ComputeJobKeywordRelevanceScore(
                        c.Title,
                        c.CompanyName,
                        c.Location,
                        c.Requirements,
                        c.Description,
                        searchQuery!,
                        allDistinctSearchWords))
                    .ThenByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.JobID)
                    .Select(c => c.JobID)
                    .ToList();

                totalItemCount = rankedIds.Count;
                int totalPages = Math.Max(1, (int)Math.Ceiling((double)totalItemCount / pageSize));
                pageNumber = Math.Clamp(pageNumber, 1, totalPages);

                var pageIds = rankedIds.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
                var loadedJobs = pageIds.Count > 0
                    ? await _context.Jobs
                        .Include(j => j.Company)
                        .Where(j => pageIds.Contains(j.JobID))
                        .ToListAsync()
                    : new List<Job>();

                jobsRaw = pageIds
                    .Select(id => loadedJobs.FirstOrDefault(j => j.JobID == id))
                    .Where(j => j != null)
                    .ToList()!;
            }
            else
            {
                totalItemCount = await query.CountAsync();
                int totalPages = (int)Math.Ceiling((double)totalItemCount / pageSize);
                if (totalPages < 1) totalPages = 1;
                if (pageNumber < 1) pageNumber = 1;
                else if (pageNumber > totalPages) pageNumber = totalPages;

                jobsRaw = await query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync();
            }

            ViewBag.IsGlobalAiRanking = isGlobalAiRanking;
            ViewBag.AiGlobalIndexing = aiGlobalIndexing;

            if (selectedResume != null && candidateProfile != null)
            {
                // 2. Gọi dịch vụ AI Semantic Matching cho danh sách 10 tin của trang hiện tại (Vòng 2: Evidence & Skills)
                CandidateJobMatchResponseDto? aiMatchResult = null;
                if (!isCvEmpty && jobsRaw.Any())
                {
                    aiMatchResult = await _jobMatchingAiService.MatchJobsAsync(candidateProfile, jobsRaw);
                }

                // Kiểm tra kết quả AI: Phải thành công, có kết quả và ProcessedJobsCount hợp lệ
                bool hasAiResults = aiMatchResult != null
                    && aiMatchResult.Success
                    && aiMatchResult.Results != null
                    && aiMatchResult.Results.Any()
                    && aiMatchResult.ProcessedJobsCount > 0;

                // Tập hợp các JobID hợp lệ trong batch gửi đi của trang hiện tại
                var validBatchJobIds = jobsRaw.Select(j => j.JobID.ToString()).ToHashSet();
                var aiResultMap = new Dictionary<string, JobMatchResultDto>();

                if (hasAiResults && aiMatchResult?.Results != null)
                {
                    foreach (var r in aiMatchResult.Results)
                    {
                        // Kiểm tra tính hợp lệ: JobId không rỗng, thuộc batch gửi đi và không bị lặp khóa
                        if (!string.IsNullOrEmpty(r.JobId) && validBatchJobIds.Contains(r.JobId) && !aiResultMap.ContainsKey(r.JobId))
                        {
                            aiResultMap[r.JobId] = r;
                        }
                    }
                }

                // Tiêu chí toàn vẹn Batch: AI phải xử lý đầy đủ 100% các tin trong batch hiện tại
                bool isBatchComplete = hasAiResults
                    && aiMatchResult!.ProcessedJobsCount == jobsRaw.Count
                    && aiResultMap.Count == jobsRaw.Count;

                if (isBatchComplete)
                {
                    // === ÁP DỤNG KẾT QUẢ TỪ AI SEMANTIC MATCHING (SENTENCE-TRANSFORMERS) ===
                    ViewBag.IsAiMatchingActive = true;
                    ViewBag.AiBatchIncomplete = false;
                    ViewBag.AiMatchAlgorithm = aiMatchResult!.AlgorithmVersion;
                    ViewBag.AiMatchModel = aiMatchResult.ModelName;
                    ViewBag.AiMatchLatency = aiMatchResult.LatencyMs;
                    ViewBag.AiMatchIsTruncated = aiMatchResult.IsTruncated;

                    var validMatchLevels = new HashSet<string> { "Phù hợp cao", "Phù hợp một phần", "Liên quan thấp", "Chưa đủ dữ liệu" };

                    foreach (var job in jobsRaw)
                    {
                        var jId = job.JobID.ToString();
                        var r = aiResultMap[jId];
                        int safeScore = Math.Clamp(r.MatchScore, 0, 100);

                        // Chuẩn hóa nhãn trả về để tránh dữ liệu bất thường từ AI
                        string safeMatchLevel = (!string.IsNullOrEmpty(r.MatchLevel) && validMatchLevels.Contains(r.MatchLevel))
                            ? r.MatchLevel
                            : (isCvEmpty ? "Chưa đủ dữ liệu" : (safeScore >= 68 ? "Phù hợp cao" : (safeScore >= 38 ? "Phù hợp một phần" : "Liên quan thấp")));

                        var detail = new JobMatchDetail
                        {
                            Score = safeScore,
                            MatchLevel = safeMatchLevel,
                            SemanticSimilarity = Math.Clamp(r.SemanticSimilarity, 0.0, 1.0),
                            EvidenceScore = Math.Clamp(r.EvidenceScore, 0.0, 1.0),
                            IsAiEvaluated = true,
                            AlgorithmVersion = aiMatchResult.AlgorithmVersion,
                            MatchedSkills = r.MatchedEvidence ?? new List<string>(),
                            MissingSkills = r.MissingEvidence ?? new List<string>(),
                            ProvenInProjects = r.ProvenInProjects ?? new List<string>(),
                            TotalCvSkills = candidateProfile.Skills.Count,
                            SummaryText = r.Explanation,
                            Status = safeScore > 0 ? JobMatchStatus.Matched : (isCvEmpty ? JobMatchStatus.InsufficientData : JobMatchStatus.NoMatch)
                        };
                        matchScores[jId] = safeScore;
                        matchDetails[jId] = detail;
                    }

                    // Sắp xếp lại danh sách tin trong phạm vi trang hiện tại theo điểm tương thích AI giảm dần (khi đang ở chế độ match)
                    if (effectiveSortBy == "match")
                    {
                        jobsRaw = jobsRaw
                            .OrderByDescending(j => matchScores.ContainsKey(j.JobID.ToString()) ? matchScores[j.JobID.ToString()] : 0)
                            .ThenByDescending(j => j.CreatedAt)
                            .ToList();
                    }
                }
                else
                {
                    // === CƠ CHẾ FALLBACK TOÀN BATCH ĐỒNG NHẤT (GRACEFUL BATCH FALLBACK) ===
                    // Nếu AI offline/timeout hoặc chỉ phản hồi một phần batch, không trộn điểm để tránh làm lệch bảng xếp hạng.
                    ViewBag.IsAiMatchingActive = false;
                    bool isPartialResponse = hasAiResults && (aiResultMap.Count < jobsRaw.Count || aiMatchResult!.ProcessedJobsCount != jobsRaw.Count);
                    ViewBag.AiBatchIncomplete = isPartialResponse;
                    ViewBag.AiBatchPartialCount = aiResultMap.Count;
                    ViewBag.AiBatchExpectedCount = jobsRaw.Count;
                    // Chỉ báo AI ngoại tuyến khi thực sự có việc làm cần chấm điểm và đã gọi AI thất bại
                    ViewBag.AiServiceUnavailable = !isCvEmpty && jobsRaw.Any() && !isPartialResponse;

                    foreach (var job in jobsRaw)
                    {
                        var detail = CalculateMatchDetail(userSkills, job, isCvEmpty);
                        if (isCvEmpty)
                        {
                            detail.MatchLevel = "Chưa đủ dữ liệu";
                            detail.SummaryText = "CV của bạn chưa có đủ thông tin về kỹ năng hoặc mô tả dự án để phân tích đối soát.";
                        }
                        else
                        {
                            detail.MatchLevel = detail.Score >= 70 ? "Phù hợp cao (Từ khóa)" : (detail.Score >= 40 ? "Phù hợp một phần (Từ khóa)" : "Liên quan thấp");
                        }
                        matchScores[job.JobID.ToString()] = detail.Score;
                        matchDetails[job.JobID.ToString()] = detail;
                    }
                }
            }

            ViewBag.MatchScores = matchScores;
            ViewBag.MatchDetails = matchDetails;
            ViewBag.UserResumes = userResumes;
            ViewBag.IsCvEmpty = isCvEmpty;
            // Các tin tuyển dụng có câu hỏi sàng lọc sẽ mở trang chi tiết để trả lời đầy đủ
            ViewBag.JobsWithScreeningIds = jobsRaw
                .Where(j => !string.IsNullOrWhiteSpace(j.ScreeningQuestionsJson) && j.ScreeningQuestionsJson.Trim() != "[]")
                .Select(j => j.JobID)
                .ToHashSet();

            // 6. Mapping sang JobDto (chỉ map tối đa 10 tin hiển thị trên trang hiện tại)
            var jobDtos = jobsRaw.Select(j => new JobDto
            {
                job_id = j.JobID.ToString(),
                job_title = j.Title,
                employer_name = j.Company != null ? j.Company.Name : "N/A",
                employer_logo = j.Company?.LogoUrl ?? string.Empty,
                job_salary = j.Salary ?? string.Empty,
                job_city = !string.IsNullOrEmpty(j.Location) ? j.Location : (j.Company?.Address ?? "Toàn quốc"),
                job_description = j.Description ?? string.Empty,
                job_apply_link = j.Company?.Website ?? "#"
            }).ToList();

            var pagedList = new StaticPagedList<JobDto>(jobDtos, pageNumber, pageSize, totalItemCount);

            // 7. Tạo danh sách chuyên môn (allSpecs) để hiển thị trong bộ lọc
            var allSpecs = new List<string>{".NET Engineer",
                "Accounting Intern",
                "Administrative Intern",
                "Agriculture Technician / Farm Intern",
                "AI Developer",
                "AI Prompt Engineering",
                "AI Team Lead",
                "Android Developer",
                "Backend Developer",
                "BI Database Developer Intern",
                "Bridge System Engineer",
                "Business Analyst",
                "Business Development Specialist",
                "Business Intern",
                "Business Support Intern",
                "Category Manager",
                "Cloud Engineer",
                "Cobol Developer",
                "Communication / Marketing Intern",
                "Cybersecurity Engineer",
                "Data Analyst",
                "Data Engineer",
                "Database Administrator",
                "Deputy Head of Customer Applications",
                "Deputy Head of Internal Applications",
                "Developer Intern",
                "DevOps Engineer",
                "Digital Marketing Specialist",
                "ERP Consultant",
                "Flutter Developer Intern",
                "Fresher Developer",
                "Frontend Developer",
                "Fullstack Developer",
                "Graphic Designer",
                "Head of Application Development",
                "Head of Data & AI",
                "Head of Information Security",
                "Head of Infrastructure & Platform",
                "Head of IT Governance & Compliance / PMO",
                "HR Intern (Recruitment)",
                "HR Specialist / HRBP",
                "Implementation Consultant",
                "Import-Export / Logistics Intern",
                "IoT Engineer",
                "IT & Product Designer",
                "IT Governance Specialist",
                "IT Helpdesk Specialist",
                "IT Operations Specialist",
                "IT Service Quality",
                "Java Developer",
                "JS Engineer",
                "Lead Cybersecurity Engineer",
                "Lead Data Engineer",
                "Mobile Developer",
                "Network Engineer",
                "Operations Executive",
                "Platform Engineer",
                "PMO Specialist",
                "Production / Manufacturing Staff",
                "QA/QC Automation Engineer",
                "QC/Tester",
                "R&D Specialist (Product/Food/Bio)",
                "Senior IT Operations Engineer",
                "Senior IT System Engineer",
                "Senior Platform Engineer",
                "Service Desk Consultant",
                "Social Media",
                "STEM Instructor / Teacher",
                "System Operations Specialist",
                "Technical Architect",
                "UI/UX Designer"};

            var companyNames = await _context.Companies
                .Select(c => c.Name)
                .Distinct()
                .OrderBy(n => n)
                .ToListAsync();

            var viewModel = new HomeViewModel
            {
                RealJobs = pagedList,
                SearchQuery = searchQuery ?? string.Empty,
                SelectedSpecialties = specialties ?? new List<string>(), // Lưu lại các checkbox đã chọn
                SelectedCompanies = selectedCompanies ?? new List<string>(),
                AllSpecialties = allSpecs.OrderBy(s => s).ToList(),
                AllCompanies = await _context.Companies.Select(c => c.Name).Distinct().ToListAsync(),
                AllLocations = new List<string>(),
                SelectedLocations = new List<string>(),
                SelectedProvince = selectedProvince,
                SelectedDistrict = selectedDistrict,
                SortBy = effectiveSortBy,
                SelectedTechs = selectedTechs,
                SelectedLevels = selectedLevels
            };

            Console.WriteLine($"[DEBUG] User: {User.Identity?.Name}, IsAuthenticated: {User.Identity?.IsAuthenticated}, IsInRole('User'): {User.IsInRole("User")}, ResumesCount: {userResumes?.Count ?? 0}");
            return View(viewModel);
        }

        // Đổi tham số từ string sang int vì JobID trong DB của Khoa là kiểu int
        public async Task<IActionResult> Details(int id, int? selectedResumeId = null)
        {
            // 1. Tìm Job trong Database kèm theo thông tin Công ty (Include)
            var jobDb = await _context.Jobs
                .Include(j => j.Company)
                .FirstOrDefaultAsync(m => m.JobID == id);

            // 2. Nếu không tìm thấy trong DB thì báo lỗi
            if (jobDb == null) return NotFound();

            var jobDto = new JobDto
            {
                job_id = jobDb.JobID.ToString(), // Chắc chắn map JobID để gửi đơn ứng tuyển
                job_title = jobDb.Title,
                employer_name = jobDb.Company?.Name ?? string.Empty,
                employer_logo = jobDb.Company?.LogoUrl ?? string.Empty,
                job_city = !string.IsNullOrEmpty(jobDb.Location) ? jobDb.Location : (jobDb.Company?.Address ?? "Toàn quốc"),
                job_description = jobDb.Description ?? string.Empty,
                job_requirements = jobDb.Requirements ?? string.Empty,
                job_salary = jobDb.Salary ?? string.Empty,
                job_deadline = jobDb.Deadline,
                job_created_at = jobDb.CreatedAt,
                job_apply_link = jobDb.Company?.Website ?? "#"
            };

            // Lấy danh sách CV của người dùng (nếu đã đăng nhập) và xử lý Thẻ AI So khớp
            var matchCardVm = new JobMatchCardViewModel();
            ViewBag.IsJobSaved = false;
            ViewBag.HasActiveApplication = false;
            ViewBag.ActiveApplicationStatus = null;
            ViewBag.IsJobClosed = jobDb.Status != 1;
            ViewBag.IsJobExpired = jobDb.Deadline.HasValue && jobDb.Deadline.Value.Date < DateTime.Today;

            if (User.Identity?.IsAuthenticated == true)
            {
                var userIdClaim = User.FindFirst("UserID")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userIdClaim, out int userId))
                {
                    ViewBag.IsJobSaved = await _context.SavedJobs.AnyAsync(s => s.UserId == userId && s.JobId == id);

                    // Kiểm tra đơn ứng tuyển đang hoạt động để khóa nút ứng tuyển trùng trên UI
                    var inactiveAppStatuses = new[] { "Rejected", "Từ chối", "Withdrawn", "DeclinedOffer" };
                    var activeApp = await _context.Applications
                        .AsNoTracking()
                        .Where(a => a.JobID == id && a.Resume.UserID == userId && !inactiveAppStatuses.Contains(a.Status))
                        .OrderByDescending(a => a.AppliedAt)
                        .Select(a => new { a.Status })
                        .FirstOrDefaultAsync();
                    ViewBag.HasActiveApplication = activeApp != null;
                    ViewBag.ActiveApplicationStatus = activeApp?.Status;
                    var userResumes = await _context.Resumes
                        .Where(r => r.UserID == userId)
                        .OrderByDescending(r => r.IsPublic)
                        .ThenByDescending(r => r.UpdatedAt)
                        .ToListAsync();

                    // Chỉ cho phép dùng tối đa 4 CV đã công khai trên /Account/Profile?t=cv cho cả AI So khớp & Ứng tuyển
                    var profilePublicResumes = userResumes
                        .Where(r => r.IsPublic)
                        .Take(4)
                        .ToList();

                    ViewBag.UserResumes = profilePublicResumes;

                    string prefCookieKey = $"SmartCV_PreferredMatchResume_{userId}";
                    Resume? latestResume = null;
                    if (selectedResumeId.HasValue)
                    {
                        latestResume = profilePublicResumes.FirstOrDefault(r => r.ResumeID == selectedResumeId.Value);
                    }
                    else if (Request.Cookies.TryGetValue(prefCookieKey, out string? savedResumeIdStr)
                             && int.TryParse(savedResumeIdStr, out int savedResumeId))
                    {
                        latestResume = profilePublicResumes.FirstOrDefault(r => r.ResumeID == savedResumeId);
                    }
                    latestResume ??= profilePublicResumes.FirstOrDefault();
                    if (latestResume != null)
                    {
                        matchCardVm.ResumeId = latestResume.ResumeID;
                        matchCardVm.ResumeTitle = !string.IsNullOrWhiteSpace(latestResume.Title) ? latestResume.Title : "Hồ sơ của bạn";

                        try
                        {
                            // Trích xuất thông tin profile không chứa thông tin định danh cá nhân (PII)
                            var candidateProfile = _resumeDataExtractor.ExtractProfile(latestResume);
                            
                            // Bộ so khớp AI chấp nhận CV có văn bản đủ dài (dù chưa bóc tách được kỹ năng) hoặc có kỹ năng
                            bool hasSufficientContent = candidateProfile.Skills.Any() 
                                || (!string.IsNullOrWhiteSpace(candidateProfile.CleanTextForEmbedding) && candidateProfile.CleanTextForEmbedding.Length >= 40);

                            if (!hasSufficientContent)
                            {
                                matchCardVm.Status = JobMatchCardStatus.InsufficientData;
                                matchCardVm.MatchScore = 0;
                                matchCardVm.MatchLevel = "Chưa đủ dữ liệu";
                                matchCardVm.Explanation = "Hồ sơ của bạn chưa có đủ thông tin kinh nghiệm hoặc kỹ năng để AI so khớp độ tương thích.";
                            }
                            else
                            {
                                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                                var matchResponse = await _jobMatchingAiService.MatchJobsAsync(
                                    candidateProfile,
                                    new List<Job> { jobDb },
                                    cts.Token);

                                if (matchResponse != null && matchResponse.Success && matchResponse.Results?.Any() == true)
                                {
                                    var result = matchResponse.Results.First();
                                    matchCardVm.Status = JobMatchCardStatus.Ready;
                                    matchCardVm.MatchScore = Math.Clamp(result.MatchScore, 0, 100);
                                    
                                    var validMatchLevels = new HashSet<string> { "Phù hợp cao", "Phù hợp một phần", "Liên quan thấp", "Chưa đủ dữ liệu" };
                                    matchCardVm.MatchLevel = (!string.IsNullOrEmpty(result.MatchLevel) && validMatchLevels.Contains(result.MatchLevel))
                                        ? result.MatchLevel
                                        : (matchCardVm.MatchScore >= 68 ? "Phù hợp cao" : (matchCardVm.MatchScore >= 38 ? "Phù hợp một phần" : "Liên quan thấp"));

                                    matchCardVm.SemanticSimilarity = Math.Clamp(result.SemanticSimilarity, 0.0, 1.0);
                                    matchCardVm.EvidenceCoverage = Math.Clamp(result.EvidenceScore, 0.0, 1.0);
                                    matchCardVm.Explanation = result.Explanation;
                                    matchCardVm.MatchedSkills = result.MatchedEvidence ?? new List<string>();
                                    matchCardVm.MissingSkills = result.MissingEvidence ?? new List<string>();
                                    matchCardVm.ProvenInProjects = result.ProvenInProjects ?? new List<string>();
                                    matchCardVm.AlgorithmVersion = matchResponse.AlgorithmVersion;
                                    matchCardVm.LatencyMs = matchResponse.LatencyMs;
                                }
                                else
                                {
                                    _logger.LogWarning("AI Job Matching phản hồi không thành công hoặc không có dữ liệu cho Job {JobId} và Resume {ResumeId}", id, latestResume.ResumeID);
                                    matchCardVm.Status = JobMatchCardStatus.Unavailable;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Ngoại lệ khi gọi AI Matching trong Details cho Job {JobId} và Resume {ResumeId}", id, latestResume.ResumeID);
                            matchCardVm.Status = JobMatchCardStatus.Unavailable;
                        }
                    }
                    else
                    {
                        matchCardVm.Status = JobMatchCardStatus.NoResume;
                    }
                }
                else
                {
                    matchCardVm.Status = JobMatchCardStatus.NotLoggedIn;
                }
            }
            else
            {
                matchCardVm.Status = JobMatchCardStatus.NotLoggedIn;
            }

            ViewBag.JobMatchCard = matchCardVm;

            // 4. Lưu CompanyID, danh sách câu hỏi sàng lọc & thống kê Review Công ty 5 tiêu chí
            ViewBag.CompanyID = jobDb.CompanyID;
            ViewBag.ScreeningQuestions = DoAnCS.Models.Dtos.ScreeningQuestionHelper.ParseQuestions(jobDb.ScreeningQuestionsJson);

            var companyReviews = await _context.CompanyReviews
                .AsNoTracking()
                .Where(r => r.CompanyID == jobDb.CompanyID)
                .Select(r => new { r.OverallRating, r.RecommendToFriend })
                .ToListAsync();
            ViewBag.CompanyReviewCount = companyReviews.Count;
            ViewBag.CompanyReviewAvg = companyReviews.Count > 0 ? Math.Round(companyReviews.Average(r => r.OverallRating), 1) : 0.0;
            ViewBag.CompanyRecommendPercent = companyReviews.Count > 0
                ? (int)Math.Round(companyReviews.Count(r => r.RecommendToFriend) * 100.0 / companyReviews.Count)
                : 0;

            // 5. Trả về View với Model là đối tượng JobDto
            return View(jobDto);
        }

        // ==========================================
        // LƯU VIỆC LÀM YÊU THÍCH (SAVED JOBS)
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleSaveJob(int jobId)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Json(new { success = false, requireLogin = true, message = "Vui lòng đăng nhập để lưu việc làm yêu thích!" });
            }

            var userIdClaim = User.FindFirst("UserID")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdClaim, out int userId))
            {
                return Json(new { success = false, requireLogin = true, message = "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại!" });
            }

            try
            {
                var existing = await _context.SavedJobs.FirstOrDefaultAsync(s => s.UserId == userId && s.JobId == jobId);
                bool isSaved;
                if (existing != null)
                {
                    _context.SavedJobs.Remove(existing);

                    // Đồng bộ bỏ thẻ Kanban cá nhân nếu vẫn đang ở cột Interested và chưa nộp đơn
                    var tracker = await _context.ApplicationTrackers
                        .FirstOrDefaultAsync(t => t.UserID == userId && t.JobID == jobId && t.ApplicationID == null && t.KanbanStatus == "Interested");
                    if (tracker != null)
                    {
                        _context.ApplicationTrackers.Remove(tracker);
                    }

                    await _context.SaveChangesAsync();
                    isSaved = false;
                }
                else
                {
                    var jobExists = await _context.Jobs.AnyAsync(j => j.JobID == jobId);
                    if (!jobExists)
                    {
                        return Json(new { success = false, message = "Không tìm thấy việc làm!" });
                    }

                    var now = DateTime.Now;
                    var newSave = new SavedJob
                    {
                        UserId = userId,
                        JobId = jobId,
                        SavedAt = now
                    };
                    _context.SavedJobs.Add(newSave);

                    // Đồng bộ tức thì vào cột Đang quan tâm (Interested) trên Bảng Kanban nếu chưa có thẻ
                    bool hasTracker = await _context.ApplicationTrackers.AnyAsync(t => t.UserID == userId && t.JobID == jobId);
                    if (!hasTracker)
                    {
                        var newTracker = new ApplicationTracker
                        {
                            UserID = userId,
                            JobID = jobId,
                            KanbanStatus = "Interested",
                            SortOrder = 0,
                            CreatedAt = now,
                            UpdatedAt = now
                        };
                        newTracker.StatusHistories.Add(new ApplicationStatusHistory
                        {
                            UserID = userId,
                            FromStatus = null,
                            ToStatus = "Interested",
                            ChangeSource = "SystemSync",
                            Note = "Lưu quan tâm từ tin tuyển dụng",
                            ChangedAt = now
                        });
                        _context.ApplicationTrackers.Add(newTracker);
                    }

                    await _context.SaveChangesAsync();
                    isSaved = true;
                }

                var totalSaved = await _context.SavedJobs.CountAsync(s => s.UserId == userId);

                // Nạp thông tin tóm tắt của việc làm để UI cập nhật ngay mà không cần reload
                object? savedJobData = null;
                if (isSaved)
                {
                    savedJobData = await _context.Jobs
                        .Include(j => j.Company)
                        .Where(j => j.JobID == jobId)
                        .Select(j => new
                        {
                            id = j.JobID,
                            title = j.Title,
                            company = j.Company != null ? j.Company.Name : "Doanh nghiệp",
                            salary = !string.IsNullOrEmpty(j.Salary) ? j.Salary : "Thỏa thuận",
                            location = !string.IsNullOrEmpty(j.Location) ? j.Location : (j.Company != null ? j.Company.Address : "Toàn quốc"),
                            logo = j.Company != null ? j.Company.LogoUrl : null
                        })
                        .FirstOrDefaultAsync();
                }

                return Json(new
                {
                    success = true,
                    isSaved,
                    totalSaved,
                    job = savedJobData,
                    message = isSaved ? "Đã lưu việc làm vào danh sách yêu thích!" : "Đã bỏ lưu việc làm!"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ToggleSaveJob] Đã xảy ra lỗi khi lưu/bỏ lưu việc làm (JobId: {JobId}, UserId: {UserId})", jobId, userId);
                return Json(new { success = false, message = "Không thể xử lý yêu cầu lúc này. Vui lòng thử lại sau!" });
            }
        }

        // ==========================================
        // FEEDBACK / RATING
        // ==========================================
        [HttpPost]
        public async Task<IActionResult> SubmitFeedback(double rating, string comment)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Json(new { success = false, message = "Bạn cần đăng nhập để đánh giá." });
            }

            var userIdClaim = User.FindFirst("UserID")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdClaim, out int userId))
            {
                return Json(new { success = false, message = "Lỗi xác thực người dùng." });
            }

            if (rating < 0.5f || rating > 5f)
            {
                return Json(new { success = false, message = "Điểm đánh giá không hợp lệ." });
            }

            try
            {
                var existingFeedback = await _context.SiteFeedbacks.FirstOrDefaultAsync(f => f.UserID == userId);

                if (existingFeedback != null)
                {
                    existingFeedback.Rating = rating;
                    existingFeedback.Comment = comment;
                    existingFeedback.UpdatedAt = DateTime.Now;
                    _context.SiteFeedbacks.Update(existingFeedback);
                }
                else
                {
                    var feedback = new SiteFeedback
                    {
                        UserID = userId,
                        Rating = rating,
                        Comment = comment,
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    };
                    await _context.SiteFeedbacks.AddAsync(feedback);
                }

                await _context.SaveChangesAsync();
                
                // Tính điểm trung bình mới
                var newAverage = await _context.SiteFeedbacks.AverageAsync(f => f.Rating);

                return Json(new { success = true, message = "Cảm ơn bạn đã gửi đánh giá!", newAverage = Math.Round(newAverage, 1) });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = DoAnCS.Services.AppRuntimeHelper.FormatClientError("Đã xảy ra lỗi khi xử lý yêu cầu.", ex, "HomeController") });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetMyFeedback()
        {
            if (User.Identity?.IsAuthenticated != true) return Json(new { success = false });

            var userIdClaim = User.FindFirst("UserID")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdClaim, out int userId)) return Json(new { success = false });

            var feedback = await _context.SiteFeedbacks.FirstOrDefaultAsync(f => f.UserID == userId);
            if (feedback != null)
            {
                return Json(new { success = true, rating = feedback.Rating, comment = feedback.Comment });
            }
            return Json(new { success = false });
        }

        // ==========================================
        // PRIVATE: Logic so khớp kỹ năng CV & Job
        // ==========================================

        /// <summary>
        /// Trích xuất danh sách từ khóa/kỹ năng từ Resume (JsonContent + Title + JobTitle)
        /// </summary>
        private List<string> ExtractSkillsFromResume(Resume resume)
        {
            var skills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Lấy từ JsonContent (nếu có - đây là CV tạo bằng Vue Builder)
            if (!string.IsNullOrEmpty(resume.JsonContent))
            {
                try
                {
                    var json = System.Text.Json.JsonDocument.Parse(resume.JsonContent);
                    var root = json.RootElement;

                    // Lấy JobTitle
                    if (root.TryGetProperty("general", out var general))
                    {
                        if (general.TryGetProperty("jobTitle", out var jt))
                        {
                            var jobTitle = StripHtml(jt.GetString() ?? string.Empty);
                            if (!string.IsNullOrEmpty(jobTitle)) skills.Add(jobTitle.Trim());
                        }
                    }

                    // Lấy kỹ năng từ sections
                    if (root.TryGetProperty("sections", out var sections))
                    {
                        foreach (var section in sections.EnumerateArray())
                        {
                            var id = section.TryGetProperty("id", out var sId) ? sId.GetString() : "";
                            var isVisible = section.TryGetProperty("isVisible", out var vis) && vis.GetBoolean();
                            
                            if (!isVisible) continue;

                            if ((id == "skills" || id == "it_skills" || id == "languages") 
                                && section.TryGetProperty("items", out var items))
                            {
                                foreach (var item in items.EnumerateArray())
                                {
                                    if (item.TryGetProperty("name", out var name))
                                    {
                                        var skillName = StripHtml(name.GetString() ?? string.Empty).Trim();
                                        if (!string.IsNullOrEmpty(skillName)) skills.Add(skillName);
                                    }
                                }
                            }

                            // Trích xuất từ mô tả kinh nghiệm/dự án
                            if ((id == "experience" || id == "project") && section.TryGetProperty("items", out var expItems))
                            {
                                foreach (var item in expItems.EnumerateArray())
                                {
                                    if (item.TryGetProperty("desc", out var desc))
                                    {
                                        var text = StripHtml(desc.GetString() ?? string.Empty);
                                        if (!string.IsNullOrEmpty(text))
                                        {
                                            // Trích xuất các từ khóa kỹ thuật phổ biến
                                            ExtractTechKeywords(text, skills);
                                        }
                                    }
                                    if (item.TryGetProperty("role", out var role))
                                    {
                                        var roleText = StripHtml(role.GetString() ?? string.Empty).Trim();
                                        if (!string.IsNullOrEmpty(roleText)) skills.Add(roleText);
                                    }
                                }
                            }
                        }
                    }
                }
                catch { /* Bỏ qua lỗi parse JSON */ }
            }

            // 2. Fallback: Lấy từ Title và JobTitle của Resume
            if (!string.IsNullOrEmpty(resume.Title)) skills.Add(resume.Title.Trim());
            if (!string.IsNullOrEmpty(resume.JobTitle)) skills.Add(resume.JobTitle.Trim());

            return skills.ToList();
        }

        /// <summary>
        /// Tính chi tiết giải thích điểm match score dựa trên keyword matching
        /// </summary>
        private JobMatchDetail CalculateMatchDetail(List<string>? userSkills, Job job, bool isCvEmpty = false)
        {
            var detail = new JobMatchDetail();
            var jobKeywords = ExtractJobKeywords(job);
            detail.JobKeywords = jobKeywords;

            if (isCvEmpty || userSkills == null || !userSkills.Any())
            {
                detail.Score = 0;
                detail.Status = JobMatchStatus.InsufficientData;
                detail.TotalCvSkills = 0;
                detail.SummaryText = "CV của bạn chưa có đủ thông tin về kỹ năng hoặc mô tả dự án để phân tích đối soát.";
                return detail;
            }

            // Chỉ lấy các kỹ năng có ý nghĩa (độ dài >= 2)
            var validUserSkills = userSkills.Where(s => !string.IsNullOrWhiteSpace(s) && s.Trim().Length >= 2).ToList();
            detail.TotalCvSkills = validUserSkills.Count;

            if (validUserSkills.Count == 0)
            {
                detail.Score = 0;
                detail.Status = JobMatchStatus.InsufficientData;
                detail.SummaryText = "CV của bạn chưa có đủ thông tin về kỹ năng hoặc mô tả dự án để phân tích đối soát.";
                return detail;
            }

            var jobText = $"{job.Title} {job.Description} {job.Requirements}".ToLower();
            var matchedSkillSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            int matched = 0;
            foreach (var skill in validUserSkills)
            {
                var skillLower = skill.ToLower().Trim();
                
                // Tránh lỗi khi người dùng nhập chuỗi vô nghĩa như "aaaaaaaaa"
                if (skillLower.Length > 20 && !skillLower.Contains(" ")) continue; 

                // Chỉ tính là khớp nếu toàn bộ cụm từ xuất hiện trong JD (VD: "vue.js", "frontend")
                if (jobText.Contains(skillLower))
                {
                    matched++;
                    matchedSkillSet.Add(skill.Trim());
                }
            }

            // Tính thêm: Có bao nhiêu keywords trong Job mà CV có
            int jobMatched = 0;
            foreach (var keyword in jobKeywords)
            {
                var keywordLower = keyword.ToLower();
                // Phải khớp toàn bộ từ khóa công nghệ, không chơi chứa một phần (Contains) để tránh "a" khớp với "Java"
                var foundSkill = validUserSkills.FirstOrDefault(s => s.ToLower().Trim() == keywordLower || s.ToLower().Contains(keywordLower));
                if (foundSkill != null)
                {
                    jobMatched++;
                    matchedSkillSet.Add(keyword);
                }
            }

            // Điểm = trung bình giữa (% kỹ năng user khớp) và (% yêu cầu job khớp)
            double userRate = validUserSkills.Count > 0 ? (double)matched / validUserSkills.Count : 0;
            double jobRate = jobKeywords.Count > 0 ? (double)jobMatched / jobKeywords.Count : 0;

            int score = (int)Math.Round((userRate * 40 + jobRate * 60) * 100); 
            score = Math.Min(score, 100);

            detail.Score = score;
            detail.MatchedSkills = matchedSkillSet.ToList();
            detail.MissingSkills = jobKeywords.Where(k => !matchedSkillSet.Contains(k)).ToList();

            if (score > 0 || detail.MatchedSkills.Any())
            {
                detail.Status = JobMatchStatus.Matched;
                detail.SummaryText = $"Tìm thấy {detail.MatchedSkills.Count} kỹ năng nhận diện được trong CV phù hợp với tin tuyển dụng.";
            }
            else
            {
                detail.Status = JobMatchStatus.NoMatch;
                detail.SummaryText = "Hệ thống chưa tìm thấy từ khóa kỹ năng nào trùng khớp giữa CV và tin tuyển dụng. Điều này không khẳng định bạn không phù hợp!";
            }

            return detail;
        }

        /// <summary>
        /// Tính điểm match score (0-100) dựa trên keyword matching
        /// </summary>
        private int CalculateMatchScore(List<string> userSkills, Job job)
        {
            return CalculateMatchDetail(userSkills, job).Score;
        }

        /// <summary>
        /// Trích xuất từ khóa yêu cầu từ Job
        /// </summary>
        private List<string> ExtractJobKeywords(Job job)
        {
            var keywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var text = $"{job.Title} {job.Requirements} {job.Description}";
            ExtractTechKeywords(text, keywords);
            return keywords.ToList();
        }

        /// <summary>
        /// Trích xuất các từ khóa kỹ thuật phổ biến từ text
        /// </summary>
        private void ExtractTechKeywords(string text, HashSet<string> keywords)
        {
            if (string.IsNullOrEmpty(text)) return;

            // Danh sách các từ khóa kỹ thuật phổ biến trong IT
            var techTerms = new[] {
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

            var textLower = text.ToLower();
            foreach (var term in techTerms)
            {
                if (textLower.Contains(term.ToLower()))
                {
                    keywords.Add(term);
                }
            }
        }

        /// <summary>
        /// Xóa thẻ HTML khỏi chuỗi
        /// </summary>
        private string StripHtml(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            return System.Text.RegularExpressions.Regex.Replace(input, "<[^>]*>", "").Replace("&nbsp;", " ").Trim();
        }

        /// <summary>
        /// Tỷ giá USD/VND tham chiếu cố định khi chưa tích hợp Live Exchange API
        /// </summary>
        public const double UsdToVndReferenceRate = 25400.0;

        /// <summary>
        /// Phân tích bóc tách mức lương tối đa (VND quy chuẩn / tháng) để sắp xếp số học chính xác.
        /// Hỗ trợ các định dạng: Triệu (kể cả số thập phân dấu chấm/phẩy), USD/tháng, K/year, Triệu/năm, VNĐ đầy đủ, không ghi đơn vị, và gán -1.0 cho "Thỏa thuận"
        /// </summary>
        public static double ParseMaxSalary(string? salary)
        {
            if (string.IsNullOrWhiteSpace(salary)) return -1.0;

            string s = salary.Trim().ToLowerInvariant();

            // Các từ khóa không xác định mức lương cụ thể -> xếp cuối cùng
            if (s.Contains("thỏa thuận") || s.Contains("thoả thuận") ||
                s.Contains("cạnh tranh") || s.Contains("theo quy định") ||
                s.Contains("theo hợp đồng") || s.Contains("negotiable") ||
                s.Contains("thương lượng"))
            {
                return -1.0;
            }

            try
            {
                // 1. Dạng lương theo năm
                bool isPerYear = s.Contains("/ year") || s.Contains("/year") || s.Contains("per year") ||
                                 s.Contains("/năm") || s.Contains("/nam") || s.Contains("mỗi năm");

                // 1.1. Dạng K / year (USD hàng năm, ví dụ: "145K - 195K / year")
                if (isPerYear && s.Contains("k"))
                {
                    var matchesKYear = System.Text.RegularExpressions.Regex.Matches(s, @"(\d+(?:[.,]\d+)?)\s*k", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (matchesKYear.Count > 0)
                    {
                        double maxVal = -1.0;
                        foreach (System.Text.RegularExpressions.Match m in matchesKYear)
                        {
                            if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
                            {
                                if (val > maxVal) maxVal = val;
                            }
                        }
                        if (maxVal > 0)
                        {
                            // Đổi sang VND hàng tháng: maxVal * 1,000 USD * tỷ giá / 12 tháng
                            return (maxVal * 1000.0 * UsdToVndReferenceRate) / 12.0;
                        }
                    }
                }

                // 1.2. Dạng Triệu / năm (ví dụ: "120 - 240 triệu/năm")
                if (isPerYear && (s.Contains("triệu") || s.Contains("trieu") || System.Text.RegularExpressions.Regex.IsMatch(s, @"\btr\b")))
                {
                    var matchesYearTrieu = System.Text.RegularExpressions.Regex.Matches(s, @"(\d+(?:[.,]\d+)?)");
                    if (matchesYearTrieu.Count > 0)
                    {
                        double maxVal = -1.0;
                        foreach (System.Text.RegularExpressions.Match m in matchesYearTrieu)
                        {
                            if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
                            {
                                if (val > maxVal) maxVal = val;
                            }
                        }
                        if (maxVal > 0)
                        {
                            return (maxVal * 1_000_000.0) / 12.0;
                        }
                    }
                }

                // 2. Dạng số đầy đủ có phân tách hàng nghìn (ví dụ: "15.000.000 - 25.000.000 VNĐ" hoặc "15000000")
                var matchesFull = System.Text.RegularExpressions.Regex.Matches(s, @"\b(\d{1,3}(?:[.,]\d{3}){2,})\b");
                if (matchesFull.Count > 0)
                {
                    double maxVal = -1.0;
                    foreach (System.Text.RegularExpressions.Match m in matchesFull)
                    {
                        string cleaned = m.Groups[1].Value.Replace(".", "").Replace(",", "");
                        if (double.TryParse(cleaned, out double val))
                        {
                            if (val > maxVal) maxVal = val;
                        }
                    }
                    if (maxVal > 0)
                    {
                        return isPerYear ? (maxVal / 12.0) : maxVal;
                    }
                }

                // 3. Dạng "triệu" hoặc "tr" (hỗ trợ cả số thập phân dấu chấm/phẩy, ví dụ: "1.5 - 2.5 triệu", "8,5 - 15 triệu")
                if (s.Contains("triệu") || s.Contains("trieu") || System.Text.RegularExpressions.Regex.IsMatch(s, @"\btr\b"))
                {
                    var matchesTrieu = System.Text.RegularExpressions.Regex.Matches(s, @"(\d+(?:[.,]\d+)?)");
                    if (matchesTrieu.Count > 0)
                    {
                        double maxVal = -1.0;
                        foreach (System.Text.RegularExpressions.Match m in matchesTrieu)
                        {
                            if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
                            {
                                if (val > maxVal) maxVal = val;
                            }
                        }
                        if (maxVal > 0)
                        {
                            return maxVal * 1_000_000.0;
                        }
                    }
                }

                // 4. Dạng USD / $ (hỗ trợ cả hậu tố 'k' như $2k - $3k, 2.5K USD và số đầy đủ như $1000 - $2500)
                if (s.Contains("usd") || s.Contains("$"))
                {
                    // 4.1. Kiểm tra nếu có hậu tố 'k' (ví dụ: "$2k - $3k", "2.5K USD/tháng", "$1.5k - $2k")
                    var matchesUsdK = System.Text.RegularExpressions.Regex.Matches(s, @"(\d+(?:[.,]\d+)?)\s*k", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (matchesUsdK.Count > 0)
                    {
                        double maxValK = -1.0;
                        foreach (System.Text.RegularExpressions.Match m in matchesUsdK)
                        {
                            if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
                            {
                                if (val > maxValK) maxValK = val;
                            }
                        }
                        if (maxValK > 0)
                        {
                            double monthlyVnd = maxValK * 1000.0 * UsdToVndReferenceRate;
                            return isPerYear ? (monthlyVnd / 12.0) : monthlyVnd;
                        }
                    }

                    // 4.2. Dạng USD thông thường không có 'k' (ví dụ: "$1000 - $2500" hoặc "1500 USD")
                    var matchesUsd = System.Text.RegularExpressions.Regex.Matches(s, @"(\d[\d,.]*)");
                    if (matchesUsd.Count > 0)
                    {
                        double maxVal = -1.0;
                        foreach (System.Text.RegularExpressions.Match m in matchesUsd)
                        {
                            string cleaned = m.Groups[1].Value.Replace(",", "").Replace(".", "");
                            if (double.TryParse(cleaned, out double val))
                            {
                                if (val > maxVal) maxVal = val;
                            }
                        }
                        if (maxVal > 0)
                        {
                            return isPerYear ? ((maxVal * UsdToVndReferenceRate) / 12.0) : (maxVal * UsdToVndReferenceRate);
                        }
                    }
                }

                // 5. Chuỗi số không ghi rõ đơn vị (ví dụ: "15 - 20" hoặc "35")
                var generalNumbers = System.Text.RegularExpressions.Regex.Matches(s, @"(\d+(?:[.,]\d+)?)");
                if (generalNumbers.Count > 0)
                {
                    double maxVal = -1.0;
                    foreach (System.Text.RegularExpressions.Match m in generalNumbers)
                    {
                        if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
                        {
                            if (val > maxVal) maxVal = val;
                        }
                    }
                    if (maxVal > 0)
                    {
                        // Nếu số nhỏ (<= 150): Mặc định là triệu đồng theo thông lệ thị trường tuyển dụng CNTT
                        if (maxVal <= 150) return maxVal * 1_000_000.0;
                        // Nếu số từ 151 đến 10,000: Có khả năng là USD
                        if (maxVal <= 10000) return maxVal * UsdToVndReferenceRate;
                        // Nếu số lớn (>= 100,000): Là số tiền VND
                        return maxVal;
                    }
                }
            }
            catch
            {
                // Fallback an toàn nếu có ngoại lệ bất thường
            }

            return -1.0;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Privacy()
        {
            ViewBag.CurrentConsent = CvViewAnalyticsService.GetConsentLevel(HttpContext);
            ViewBag.HasBrowserOptOut = string.Equals(Request.Headers["DNT"].ToString().Trim(), "1", StringComparison.Ordinal)
                || string.Equals(Request.Headers["Sec-GPC"].ToString().Trim(), "1", StringComparison.Ordinal);
            return View();
        }

        [HttpPost("/Privacy/Consent")]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult SetPrivacyConsent([FromBody] SetPrivacyConsentRequest? request)
        {
            string raw = (request?.ConsentLevel ?? string.Empty).Trim().ToLowerInvariant();
            string normalized = raw switch
            {
                CvViewAnalyticsService.ConsentAnalyticsRegion => CvViewAnalyticsService.ConsentAnalyticsRegion,
                CvViewAnalyticsService.ConsentOptOut => CvViewAnalyticsService.ConsentOptOut,
                _ => CvViewAnalyticsService.ConsentEssential
            };

            Response.Cookies.Append(CvViewAnalyticsService.ConsentCookieName, normalized, new CookieOptions
            {
                HttpOnly = false,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                Secure = Request.IsHttps,
                Path = "/",
                MaxAge = TimeSpan.FromDays(180)
            });

            return Json(new
            {
                success = true,
                consentLevel = normalized,
                message = normalized switch
                {
                    CvViewAnalyticsService.ConsentAnalyticsRegion => "Đã lưu lựa chọn: Cho phép thống kê vùng tổng hợp.",
                    CvViewAnalyticsService.ConsentOptOut => "Đã lưu lựa chọn: Từ chối ghi nhận thống kê lượt xem.",
                    _ => "Đã lưu lựa chọn: Chỉ dùng cookie thiết yếu (không thống kê vùng)."
                }
            });
        }

        private static bool IsKnownTechFilterToken(string? token)
        {
            if (string.IsNullOrWhiteSpace(token)) return false;
            return token.Trim().ToLowerInvariant() is ".net / c#" or "react / vue" or "python / ai" or "mobile" or "sql / data" or "devops";
        }

        private static List<string> ExpandTechFilterTokens(IEnumerable<string> tokens)
        {
            var expanded = new List<string>();
            foreach (var raw in tokens)
            {
                var t = raw?.Trim();
                if (string.IsNullOrWhiteSpace(t)) continue;
                switch (t.ToLowerInvariant())
                {
                    case ".net / c#":
                    case ".net":
                        expanded.AddRange(new[] { ".net", "c#", "asp.net" });
                        break;
                    case "react / vue":
                        expanded.AddRange(new[] { "react", "vue", "angular", "frontend", "front-end", "javascript", "typescript" });
                        break;
                    case "python / ai":
                        expanded.AddRange(new[] { "python", "ai", "machine learning", "deep learning", "nlp", "llm" });
                        break;
                    case "mobile":
                        expanded.AddRange(new[] { "mobile", "flutter", "android", "ios", "swift", "kotlin", "react native" });
                        break;
                    case "sql / data":
                        expanded.AddRange(new[] { "sql", "data", "power bi", "postgresql", "mysql", "database" });
                        break;
                    case "devops":
                        expanded.AddRange(new[] { "devops", "docker", "kubernetes", "aws", "azure", "cloud", "ci/cd" });
                        break;
                    default:
                        expanded.Add(t);
                        break;
                }
            }
            return expanded.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// Tách chuỗi tìm kiếm việc làm thành danh sách các cụm từ khóa (phân cách bằng dấu ',' hoặc ';').
        /// Mỗi cụm lại được tách thành danh sách từ thành phần (AND bên trong cụm, OR giữa các cụm).
        /// </summary>
        public static List<List<string>> ParseJobSearchPhraseGroups(string? rawSearch)
        {
            var groups = new List<List<string>>();
            if (string.IsNullOrWhiteSpace(rawSearch)) return groups;

            var rawPhrases = rawSearch
                .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var phrase in rawPhrases)
            {
                var words = phrase
                    .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Select(w => w.Trim())
                    .Where(w => w.Length >= 2 || string.Equals(w, "c", StringComparison.OrdinalIgnoreCase) || string.Equals(w, "r", StringComparison.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (words.Count == 0 && phrase.Length > 0)
                    words.Add(phrase);

                if (words.Count > 0)
                    groups.Add(words);
            }

            return groups;
        }

        /// <summary>
        /// Tính điểm độ khớp từ khóa của tin tuyển dụng (ưu tiên khớp nguyên cụm, khớp Tiêu đề &amp; Tên công ty).
        /// </summary>
        public static int ComputeJobKeywordRelevanceScore(
            string? title,
            string? companyName,
            string? location,
            string? requirements,
            string? description,
            string rawQuery,
            IReadOnlyList<string> distinctWords)
        {
            string t = title ?? string.Empty;
            string c = companyName ?? string.Empty;
            string loc = location ?? string.Empty;
            string req = requirements ?? string.Empty;
            string desc = description ?? string.Empty;
            string fullPhrase = (rawQuery ?? string.Empty).Trim();

            int score = 0;
            if (fullPhrase.Length >= 2 && !fullPhrase.Contains(',') && !fullPhrase.Contains(';'))
            {
                if (t.Contains(fullPhrase, StringComparison.OrdinalIgnoreCase)) score += 35;
                if (c.Contains(fullPhrase, StringComparison.OrdinalIgnoreCase)) score += 32;
                if (req.Contains(fullPhrase, StringComparison.OrdinalIgnoreCase)) score += 10;
            }

            int matchedWordCount = 0;
            foreach (var w in distinctWords)
            {
                if (string.IsNullOrWhiteSpace(w)) continue;
                bool matchedAny = false;
                if (t.Contains(w, StringComparison.OrdinalIgnoreCase)) { score += 14; matchedAny = true; }
                if (c.Contains(w, StringComparison.OrdinalIgnoreCase)) { score += 12; matchedAny = true; }
                if (loc.Contains(w, StringComparison.OrdinalIgnoreCase)) { score += 5; matchedAny = true; }
                if (req.Contains(w, StringComparison.OrdinalIgnoreCase)) { score += 4; matchedAny = true; }
                if (desc.Contains(w, StringComparison.OrdinalIgnoreCase)) { score += 2; matchedAny = true; }
                if (matchedAny) matchedWordCount++;
            }

            // Thưởng đậm theo tổng số từ khóa khác nhau cùng xuất hiện trong tin tuyển dụng
            score += matchedWordCount * 15;
            return score;
        }

        private static System.Linq.Expressions.Expression<Func<Job, bool>> BuildJobAnyTermPredicate(IReadOnlyList<string> terms)
        {
            var param = System.Linq.Expressions.Expression.Parameter(typeof(Job), "j");
            System.Linq.Expressions.Expression? body = null;
            foreach (var term in terms)
            {
                if (string.IsNullOrWhiteSpace(term)) continue;
                var termExpr = BuildSingleWordJobMatchExpression(param, term);
                body = body == null ? termExpr : System.Linq.Expressions.Expression.OrElse(body, termExpr);
            }
            return System.Linq.Expressions.Expression.Lambda<Func<Job, bool>>(
                body ?? System.Linq.Expressions.Expression.Constant(true),
                param);
        }

        private static System.Linq.Expressions.Expression<Func<Job, bool>> BuildJobPhraseGroupsPredicate(IReadOnlyList<List<string>> phraseGroups)
        {
            var param = System.Linq.Expressions.Expression.Parameter(typeof(Job), "j");
            System.Linq.Expressions.Expression? orBody = null;

            foreach (var group in phraseGroups)
            {
                System.Linq.Expressions.Expression? andBody = null;
                foreach (var word in group)
                {
                    if (string.IsNullOrWhiteSpace(word)) continue;
                    var wordExpr = BuildSingleWordJobMatchExpression(param, word);
                    andBody = andBody == null ? wordExpr : System.Linq.Expressions.Expression.AndAlso(andBody, wordExpr);
                }
                if (andBody != null)
                {
                    orBody = orBody == null ? andBody : System.Linq.Expressions.Expression.OrElse(orBody, andBody);
                }
            }

            return System.Linq.Expressions.Expression.Lambda<Func<Job, bool>>(
                orBody ?? System.Linq.Expressions.Expression.Constant(true),
                param);
        }

        private static System.Linq.Expressions.Expression BuildSingleWordJobMatchExpression(
            System.Linq.Expressions.ParameterExpression jobParam,
            string keyword)
        {
            string kw = keyword;
            System.Linq.Expressions.Expression<Func<Job, bool>> template = j =>
                j.Title.Contains(kw)
                || (j.Company != null && j.Company.Name.Contains(kw))
                || (j.Location != null && j.Location.Contains(kw))
                || (j.Description != null && j.Description.Contains(kw))
                || (j.Requirements != null && j.Requirements.Contains(kw));

            return new ParameterReplacerVisitor(template.Parameters[0], jobParam).Visit(template.Body);
        }

        private sealed class ParameterReplacerVisitor : System.Linq.Expressions.ExpressionVisitor
        {
            private readonly System.Linq.Expressions.ParameterExpression _from;
            private readonly System.Linq.Expressions.ParameterExpression _to;

            public ParameterReplacerVisitor(
                System.Linq.Expressions.ParameterExpression from,
                System.Linq.Expressions.ParameterExpression to)
            {
                _from = from;
                _to = to;
            }

            protected override System.Linq.Expressions.Expression VisitParameter(System.Linq.Expressions.ParameterExpression node) =>
                node == _from ? _to : base.VisitParameter(node);
        }
    }
}