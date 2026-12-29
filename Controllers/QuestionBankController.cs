using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.ViewModels;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// Cổng quản lý &amp; kiểm duyệt 2 bước Ngân hàng Đề IT (/QuestionBank) dành cho Admin (SMARTCV-82):
    /// - Mọi câu hỏi đều phải có nguồn tham khảo chính thống (SourceName, SourceUrl) và mức Bloom.
    /// - Biến thể AI sinh ra luôn ở trạng thái Draft (chờ duyệt) gắn ParentSeedId, đối chiếu 2 cột trước khi duyệt mở thi.
    /// - Mọi thay đổi đều đồng bộ tức thì vào cache RAM của IInterviewQuestionBankService (chỉ nạp Status == "approved").
    /// </summary>
    [Authorize(Roles = "Admin")]
    [Route("QuestionBank/[action]/{id?}")]
    public sealed class QuestionBankController : BaseController
    {
        private static readonly JsonSerializerOptions JsonReadOpts = new() { PropertyNameCaseInsensitive = true };
        private static readonly JsonSerializerOptions JsonWriteOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        private readonly AppDbContext _db;
        private readonly IInterviewQuestionBankService _bank;
        private readonly IAIService _aiService;
        private readonly ILogger<QuestionBankController> _logger;

        public QuestionBankController(
            AppDbContext db,
            IInterviewQuestionBankService bank,
            IAIService aiService,
            ILogger<QuestionBankController> logger)
        {
            _db = db;
            _bank = bank;
            _aiService = aiService;
            _logger = logger;
        }

        [HttpGet("/QuestionBank")]
        [HttpGet("/QuestionBank/Index")]
        public async Task<IActionResult> Index(
            [FromQuery] string? tab = "approved",
            [FromQuery] string? bankType = null,
            [FromQuery] string? trackKey = null,
            [FromQuery] byte? difficulty = null,
            [FromQuery] string? origin = null,
            [FromQuery] string? q = null,
            [FromQuery] int page = 1,
            CancellationToken ct = default)
        {
            string activeTab = (tab ?? "approved").Trim().ToLowerInvariant();
            if (activeTab is not ("approved" or "pending" or "reports")) activeTab = "approved";

            var statusCounts = await _db.QuestionBankItems.AsNoTracking()
                .GroupBy(x => x.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            var approvedDiffCounts = await _db.QuestionBankItems.AsNoTracking()
                .Where(x => x.Status == QuestionBankItem.StatusApproved)
                .GroupBy(x => x.Difficulty)
                .Select(g => new { Diff = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            int openReportsCount = await _db.QuestionReports.AsNoTracking()
                .CountAsync(r => r.Status == QuestionReport.StatusOpen, ct);

            // Chỉ truy vấn dữ liệu của ĐÚNG tab đang mở và ĐÚNG trang hiện tại (lazy load theo trang)
            int pageSize = activeTab == "pending" ? 10 : 15;
            int filteredCount = 0;
            int totalPages = 1;
            int safePage = 1;

            var approvedItems = new List<QuestionBankItem>();
            var pendingItems = new List<QuestionBankItem>();
            var parentSeedMap = new Dictionary<long, QuestionBankItem>();
            var reports = new List<QuestionReportRowDto>();

            if (activeTab == "approved")
            {
                var approvedQuery = BuildApprovedFilterQuery(bankType, trackKey, difficulty, origin, q);
                filteredCount = await approvedQuery.CountAsync(ct);
                totalPages = Math.Max(1, (int)Math.Ceiling((double)filteredCount / pageSize));
                safePage = Math.Clamp(page, 1, totalPages);

                approvedItems = await approvedQuery
                    .OrderByDescending(x => x.OriginType != QuestionBankItem.OriginSeed)
                    .ThenByDescending(x => x.Id)
                    .Skip((safePage - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync(ct);
            }
            else if (activeTab == "pending")
            {
                var pendingQuery = _db.QuestionBankItems.AsNoTracking()
                    .Where(x => x.Status == QuestionBankItem.StatusDraft || x.Status == QuestionBankItem.StatusNeedsReview);

                filteredCount = await pendingQuery.CountAsync(ct);
                totalPages = Math.Max(1, (int)Math.Ceiling((double)filteredCount / pageSize));
                safePage = Math.Clamp(page, 1, totalPages);

                pendingItems = await pendingQuery
                    .OrderByDescending(x => x.Status == QuestionBankItem.StatusNeedsReview)
                    .ThenByDescending(x => x.UpdatedAt)
                    .Skip((safePage - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync(ct);

                var parentIds = pendingItems
                    .Where(x => x.ParentSeedId.HasValue)
                    .Select(x => x.ParentSeedId!.Value)
                    .Distinct()
                    .ToList();

                if (parentIds.Count > 0)
                {
                    parentSeedMap = await _db.QuestionBankItems.AsNoTracking()
                        .Where(x => parentIds.Contains(x.Id))
                        .ToDictionaryAsync(x => x.Id, ct);
                }
            }
            else
            {
                var reportsQuery =
                    from r in _db.QuestionReports.AsNoTracking()
                    join qi in _db.QuestionBankItems.AsNoTracking() on r.QuestionItemId equals qi.Id
                    join u in _db.Users.AsNoTracking() on r.UserID equals u.UserID into ug
                    from u in ug.DefaultIfEmpty()
                    orderby r.Status == QuestionReport.StatusOpen descending, r.CreatedAt descending
                    select new QuestionReportRowDto
                    {
                        ReportId = r.Id,
                        QuestionItemId = qi.Id,
                        ExternalKey = qi.ExternalKey,
                        BankType = qi.BankType,
                        TrackKey = qi.TrackKey,
                        Topic = qi.Topic,
                        ItemStatus = qi.Status,
                        ItemReportCount = qi.ReportCount,
                        ReporterName = u != null ? (!string.IsNullOrWhiteSpace(u.FullName) ? u.FullName : u.Email) : $"User #{r.UserID}",
                        Reason = r.Reason,
                        Detail = r.Detail,
                        Status = r.Status,
                        CreatedAt = r.CreatedAt
                    };

                filteredCount = await reportsQuery.CountAsync(ct);
                totalPages = Math.Max(1, (int)Math.Ceiling((double)filteredCount / pageSize));
                safePage = Math.Clamp(page, 1, totalPages);

                reports = await reportsQuery
                    .Skip((safePage - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync(ct);
            }

            var reviewerIds = approvedItems.Concat(pendingItems)
                .SelectMany(x => new[] { x.ReviewedBy, x.CreatedBy })
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            var reviewerNames = reviewerIds.Count > 0
                ? await _db.Users.AsNoTracking()
                    .Where(u => reviewerIds.Contains(u.UserID))
                    .ToDictionaryAsync(u => u.UserID, u => !string.IsNullOrWhiteSpace(u.FullName) ? u.FullName : u.Email, ct)
                : new Dictionary<int, string>();

            var vm = new QuestionBankIndexViewModel
            {
                ActiveTab = activeTab,
                FilterBankType = bankType,
                FilterTrackKey = trackKey,
                FilterDifficulty = difficulty,
                FilterOrigin = origin,
                SearchQuery = q,
                Page = safePage,
                TotalPages = totalPages,
                FilteredCount = filteredCount,
                TotalApproved = statusCounts.FirstOrDefault(x => x.Status == QuestionBankItem.StatusApproved)?.Count ?? 0,
                TotalDraft = statusCounts.FirstOrDefault(x => x.Status == QuestionBankItem.StatusDraft)?.Count ?? 0,
                TotalNeedsReview = statusCounts.FirstOrDefault(x => x.Status == QuestionBankItem.StatusNeedsReview)?.Count ?? 0,
                TotalRejected = statusCounts.FirstOrDefault(x => x.Status == QuestionBankItem.StatusRejected)?.Count ?? 0,
                OpenReportsCount = openReportsCount,
                EasyApprovedCount = approvedDiffCounts.FirstOrDefault(x => x.Diff == 1)?.Count ?? 0,
                MediumApprovedCount = approvedDiffCounts.FirstOrDefault(x => x.Diff == 2)?.Count ?? 0,
                HardApprovedCount = approvedDiffCounts.FirstOrDefault(x => x.Diff == 3)?.Count ?? 0,
                Tracks = _bank.GetTrackOptions().ToList(),
                ApprovedItems = approvedItems,
                PendingItems = pendingItems,
                ParentSeedMap = parentSeedMap,
                Reports = reports,
                ReviewerNames = reviewerNames
            };

            ViewData["Title"] = "Quản lý Ngân hàng Đề Phỏng vấn IT";
            return View(vm);
        }

        /// <summary>
        /// API nạp riêng đúng 1 trang dữ liệu của Tab Kho đề đang dùng (đổi trang nào mới query trang đó, không reload toàn trang).
        /// </summary>
        [HttpGet("/QuestionBank/ApprovedPage")]
        public async Task<IActionResult> ApprovedPage(
            [FromQuery] string? bankType = null,
            [FromQuery] string? trackKey = null,
            [FromQuery] byte? difficulty = null,
            [FromQuery] string? origin = null,
            [FromQuery] string? q = null,
            [FromQuery] int page = 1,
            CancellationToken ct = default)
        {
            const int pageSize = 15;
            var query = BuildApprovedFilterQuery(bankType, trackKey, difficulty, origin, q);
            int filteredCount = await query.CountAsync(ct);
            int totalPages = Math.Max(1, (int)Math.Ceiling((double)filteredCount / pageSize));
            int safePage = Math.Clamp(page, 1, totalPages);

            var items = await query
                .OrderByDescending(x => x.OriginType != QuestionBankItem.OriginSeed)
                .ThenByDescending(x => x.Id)
                .Skip((safePage - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            var trackMap = _bank.GetTrackOptions().ToDictionary(t => t.Key, t => t.Label, StringComparer.OrdinalIgnoreCase);

            var rows = items.Select(item =>
            {
                string preview = item.Topic;
                try
                {
                    using var doc = JsonDocument.Parse(item.PayloadJson);
                    var jo = doc.RootElement;
                    string raw = (jo.TryGetProperty("question", out var qp) ? qp.GetString() : null)
                        ?? (jo.TryGetProperty("title", out var tp) ? tp.GetString() : null)
                        ?? (jo.TryGetProperty("prompt", out var pp) ? pp.GetString() : null)
                        ?? (jo.TryGetProperty("context", out var cp) ? cp.GetString() : null)
                        ?? item.Topic;
                    raw = raw.Trim();
                    preview = raw.Length > 220 ? raw[..220] + "…" : raw;
                }
                catch { }

                return new
                {
                    id = item.Id,
                    externalKey = item.ExternalKey,
                    bankType = item.BankType,
                    trackKey = item.TrackKey,
                    trackLabel = trackMap.TryGetValue(item.TrackKey, out var tl) ? tl : item.TrackKey,
                    topic = item.Topic,
                    preview,
                    difficulty = item.Difficulty,
                    difficultyLabel = AdaptiveLevelService.GetDifficultyBadgeLabel(item.Difficulty),
                    bloomLevel = item.BloomLevel,
                    sourceName = item.SourceName,
                    sourceUrl = item.SourceUrl,
                    originType = item.OriginType,
                    reportCount = item.ReportCount,
                    status = item.Status,
                    canGenVariant = item.BankType is "mcq" or "bughunt",
                    payloadJson = item.PayloadJson
                };
            }).ToList();

            return Ok(new
            {
                success = true,
                page = safePage,
                totalPages,
                filteredCount,
                pageSize,
                items = rows
            });
        }

        private IQueryable<QuestionBankItem> BuildApprovedFilterQuery(
            string? bankType,
            string? trackKey,
            byte? difficulty,
            string? origin,
            string? q)
        {
            var query = _db.QuestionBankItems.AsNoTracking()
                .Where(x => x.Status == QuestionBankItem.StatusApproved);

            if (!string.IsNullOrWhiteSpace(bankType))
                query = query.Where(x => x.BankType == bankType.Trim());
            if (!string.IsNullOrWhiteSpace(trackKey))
                query = query.Where(x => x.TrackKey == trackKey.Trim());
            if (difficulty.HasValue && difficulty.Value is >= 1 and <= 3)
                query = query.Where(x => x.Difficulty == difficulty.Value);
            if (!string.IsNullOrWhiteSpace(origin))
                query = query.Where(x => x.OriginType == origin.Trim());
            if (!string.IsNullOrWhiteSpace(q))
            {
                string kw = q.Trim();
                query = query.Where(x =>
                    x.Topic.Contains(kw) || x.ExternalKey.Contains(kw) || x.PayloadJson.Contains(kw) || x.SourceName.Contains(kw));
            }
            return query;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateManual([FromBody] CreateManualQuestionRequest req, CancellationToken ct)
        {
            int userId = CurrentUserId;
            string bankType = (req.BankType ?? "mcq").Trim().ToLowerInvariant();
            if (bankType is not ("mcq" or "code_js" or "code_python" or "code_sql" or "bughunt" or "casestudy"))
                return BadRequest(new { success = false, message = "Loại câu hỏi không hợp lệ." });

            string topic = (req.Topic ?? string.Empty).Trim();
            string sourceName = (req.SourceName ?? string.Empty).Trim();
            string sourceUrl = (req.SourceUrl ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(topic))
                return BadRequest(new { success = false, message = "Vui lòng nhập chủ đề kiến thức." });
            if (string.IsNullOrWhiteSpace(sourceName) || !IsValidHttpUrl(sourceUrl))
                return BadRequest(new { success = false, message = "Bắt buộc nhập Tên nguồn tham khảo và đường link hợp lệ (https://...)." });

            byte diff = Math.Clamp(req.Difficulty, (byte)1, (byte)3);
            string trackKey = AdaptiveLevelService.ResolveTrackKey(req.TrackKey, null, topic);
            string bloom = NormalizeBloom(req.BloomLevel, AdaptiveLevelService.DefaultBloomForDifficulty(diff));
            var tags = (req.TagsCsv ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(10)
                .ToList();

            string extKey = $"human-{bankType}-{Guid.NewGuid():N}"[..32];
            string payloadJson;

            if (bankType == "mcq" && string.IsNullOrWhiteSpace(req.RawPayloadJson))
            {
                string qText = (req.Question ?? string.Empty).Trim();
                var opts = new[] { req.OptionA, req.OptionB, req.OptionC, req.OptionD }
                    .Select(x => (x ?? string.Empty).Trim())
                    .ToList();
                if (string.IsNullOrWhiteSpace(qText) || opts.Any(string.IsNullOrWhiteSpace))
                    return BadRequest(new { success = false, message = "Trắc nghiệm cần đầy đủ nội dung câu hỏi và cả 4 phương án A, B, C, D." });

                var mcq = new McqBankItem
                {
                    Id = extKey,
                    Track = trackKey,
                    Topic = topic,
                    Difficulty = AdaptiveLevelService.DifficultyToBankCode(diff),
                    Tags = tags,
                    Question = qText,
                    CodeSnippet = string.IsNullOrWhiteSpace(req.CodeSnippet) ? null : req.CodeSnippet.Trim(),
                    Options = opts,
                    CorrectIndex = Math.Clamp(req.CorrectIndex, 0, 3),
                    Explanation = string.IsNullOrWhiteSpace(req.Explanation) ? "Đáp án đúng theo tài liệu tham khảo." : req.Explanation.Trim()
                };
                payloadJson = JsonSerializer.Serialize(mcq, JsonWriteOpts);
            }
            else
            {
                string? pErr = null;
                if (string.IsNullOrWhiteSpace(req.RawPayloadJson) || !ValidatePayloadJson(bankType, req.RawPayloadJson, out pErr))
                    return BadRequest(new { success = false, message = pErr ?? "Nội dung Payload JSON không hợp lệ." });
                payloadJson = req.RawPayloadJson.Trim();
            }

            DateTime now = DateTime.UtcNow;
            var item = new QuestionBankItem
            {
                ExternalKey = extKey,
                BankType = bankType,
                TrackKey = trackKey,
                Topic = topic.Length > 120 ? topic[..120] : topic,
                Difficulty = diff,
                BloomLevel = bloom,
                TagsJson = JsonSerializer.Serialize(tags),
                PayloadJson = payloadJson,
                SourceName = sourceName.Length > 160 ? sourceName[..160] : sourceName,
                SourceUrl = sourceUrl.Length > 500 ? sourceUrl[..500] : sourceUrl,
                OriginType = QuestionBankItem.OriginHuman,
                Status = QuestionBankItem.StatusApproved,
                CreatedBy = userId,
                ReviewedBy = userId,
                ReviewedAt = now,
                ReviewNote = "Soạn thảo trực tiếp bởi Quản trị viên.",
                CreatedAt = now,
                UpdatedAt = now
            };

            _db.QuestionBankItems.Add(item);
            await _db.SaveChangesAsync(ct);
            await _bank.ReloadFromDatabaseAsync(_db, ct);

            return Ok(new { success = true, id = item.Id, message = "Đã thêm câu hỏi mới và cập nhật ngay vào kho thi." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportJson([FromBody] ImportQuestionJsonRequest req, CancellationToken ct)
        {
            int userId = CurrentUserId;
            string raw = (req.JsonText ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(raw))
                return BadRequest(new { success = false, message = "Vui lòng dán nội dung JSON mảng câu hỏi." });

            JsonDocument doc;
            JsonElement arrEl;
            try
            {
                doc = JsonDocument.Parse(raw);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    arrEl = doc.RootElement;
                else if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("questions", out var qArr) && qArr.ValueKind == JsonValueKind.Array)
                    arrEl = qArr;
                else
                {
                    doc.Dispose();
                    return BadRequest(new { success = false, message = "JSON phải là mảng `[ ... ]` hoặc đối tượng chứa khóa `questions`." });
                }
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = $"JSON sai cú pháp: {ex.Message}" });
            }

            using (doc)
            {
                var existingKeys = new HashSet<string>(
                    await _db.QuestionBankItems.AsNoTracking().Select(x => x.ExternalKey).ToListAsync(ct),
                    StringComparer.OrdinalIgnoreCase);

                int imported = 0, skipped = 0, idx = 0;
                var errors = new List<string>();
                DateTime now = DateTime.UtcNow;
                var batch = new List<QuestionBankItem>();

                foreach (var el in arrEl.EnumerateArray())
                {
                    idx++;
                    if (idx > 200) break;
                    if (el.ValueKind != JsonValueKind.Object) { skipped++; continue; }

                    string bankType = ReadString(el, "bankType", "mcq").ToLowerInvariant();
                    if (bankType is not ("mcq" or "code_js" or "code_python" or "code_sql" or "bughunt" or "casestudy"))
                    {
                        errors.Add($"Mục #{idx}: bankType `{bankType}` không hợp lệ.");
                        continue;
                    }

                    string topicRaw = ReadString(el, "topic", "");
                    string trackKey = AdaptiveLevelService.ResolveTrackKey(ReadString(el, "trackKey", ReadString(el, "track", "")), null, topicRaw);
                    byte diff = el.TryGetProperty("difficulty", out var dp)
                        ? (dp.ValueKind == JsonValueKind.Number ? (byte)Math.Clamp(dp.GetInt32(), 1, 3) : AdaptiveLevelService.NormalizeDifficulty(dp.GetString(), 2))
                        : (byte)2;
                    string bloom = NormalizeBloom(ReadString(el, "bloomLevel", ""), AdaptiveLevelService.DefaultBloomForDifficulty(diff));
                    string sourceName = ReadString(el, "sourceName", "");
                    string sourceUrl = ReadString(el, "sourceUrl", "");

                    if (string.IsNullOrWhiteSpace(sourceName) || !IsValidHttpUrl(sourceUrl))
                    {
                        errors.Add($"Mục #{idx}: Thiếu sourceName hoặc sourceUrl (bắt buộc https://...).");
                        continue;
                    }

                    string extKey = ReadString(el, "externalKey", ReadString(el, "id", $"imp-{bankType}-{Guid.NewGuid():N}"[..24]));
                    if (extKey.Length > 80) extKey = extKey[..80];
                    if (existingKeys.Contains(extKey)) { skipped++; continue; }

                    var tags = new List<string>();
                    if (el.TryGetProperty("tags", out var tArr) && tArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var t in tArr.EnumerateArray())
                        {
                            string? ts = t.GetString();
                            if (!string.IsNullOrWhiteSpace(ts)) tags.Add(ts.Trim());
                        }
                    }

                    string payloadJson;
                    string topic = topicRaw;

                    if (el.TryGetProperty("payload", out var pObj) && pObj.ValueKind == JsonValueKind.Object)
                    {
                        payloadJson = bankType == "casestudy"
                            ? QuestionBankDatabaseInitializer.NormalizeCaseStudyPayloadJson(pObj, extKey, topic, diff, tags)
                            : pObj.GetRawText();
                        if (string.IsNullOrWhiteSpace(topic))
                            topic = ReadString(pObj, "topic", ReadString(pObj, "title", "Kiến thức CNTT"));
                    }
                    else if (bankType == "mcq")
                    {
                        var mcq = JsonSerializer.Deserialize<McqBankItem>(el.GetRawText(), JsonReadOpts);
                        if (mcq == null || string.IsNullOrWhiteSpace(mcq.Question) || mcq.Options.Count != 4)
                        {
                            errors.Add($"Mục #{idx}: Câu MCQ cần đủ question và 4 options.");
                            continue;
                        }
                        mcq.Id = extKey;
                        mcq.Track = trackKey;
                        mcq.Difficulty = AdaptiveLevelService.DifficultyToBankCode(diff);
                        topic = string.IsNullOrWhiteSpace(mcq.Topic) ? "Trắc nghiệm IT" : mcq.Topic.Trim();
                        payloadJson = JsonSerializer.Serialize(mcq, JsonWriteOpts);
                    }
                    else
                    {
                        errors.Add($"Mục #{idx}: Loại `{bankType}` cần bọc dữ liệu trong khóa `payload`.");
                        continue;
                    }

                    if (!ValidatePayloadJson(bankType, payloadJson, out string? vErr))
                    {
                        errors.Add($"Mục #{idx}: {vErr}");
                        continue;
                    }

                    existingKeys.Add(extKey);
                    batch.Add(new QuestionBankItem
                    {
                        ExternalKey = extKey,
                        BankType = bankType,
                        TrackKey = trackKey,
                        Topic = topic.Length > 120 ? topic[..120] : topic,
                        Difficulty = diff,
                        BloomLevel = bloom,
                        TagsJson = JsonSerializer.Serialize(tags),
                        PayloadJson = payloadJson,
                        SourceName = sourceName.Length > 160 ? sourceName[..160] : sourceName,
                        SourceUrl = sourceUrl.Length > 500 ? sourceUrl[..500] : sourceUrl,
                        OriginType = QuestionBankItem.OriginHuman,
                        Status = req.ImportAsDraft ? QuestionBankItem.StatusDraft : QuestionBankItem.StatusApproved,
                        CreatedBy = userId,
                        ReviewedBy = req.ImportAsDraft ? null : userId,
                        ReviewedAt = req.ImportAsDraft ? null : now,
                        ReviewNote = req.ImportAsDraft ? "Import JSON ở chế độ chờ duyệt." : "Import JSON trực tiếp bởi Quản trị viên.",
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                    imported++;
                }

                if (batch.Count > 0)
                {
                    _db.QuestionBankItems.AddRange(batch);
                    await _db.SaveChangesAsync(ct);
                    await _bank.ReloadFromDatabaseAsync(_db, ct);
                }

                return Ok(new
                {
                    success = imported > 0,
                    imported,
                    skipped,
                    errors = errors.Take(10).ToList(),
                    message = imported > 0
                        ? $"Đã nhập thành công {imported} câu hỏi (bỏ qua trùng: {skipped}, lỗi: {errors.Count})."
                        : "Không có câu hỏi hợp lệ nào được nhập."
                });
            }
        }

        /// <summary>
        /// Gọi AI sinh 1 biến thể bám sát ĐỀ GỐC và BẮT BUỘC lưu ở trạng thái `draft` (Chờ duyệt 2 bước).
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateVariant(long id, [FromBody] GenerateVariantRequest? req, CancellationToken ct)
        {
            int userId = CurrentUserId;
            var seed = await _db.QuestionBankItems.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (seed == null) return NotFound(new { success = false, message = "Không tìm thấy câu hỏi gốc." });

            byte targetDiff = req?.TargetDifficulty is >= 1 and <= 3 ? req.TargetDifficulty.Value : seed.Difficulty;

            var sw = Stopwatch.StartNew();
            var (ok, topic, payloadJson, bloom, provider, err) = await GenerateGroundedVariantAsync(seed, targetDiff);
            sw.Stop();

            await WriteAiLogAsync(userId, "QuestionBank_Variant", provider, (int)sw.ElapsedMilliseconds, ok, err, ct);

            if (!ok)
                return BadRequest(new { success = false, message = err ?? "AI không sinh được biến thể lúc này." });

            DateTime now = DateTime.UtcNow;
            var draft = new QuestionBankItem
            {
                ExternalKey = $"ai-var-{seed.Id}-{Guid.NewGuid():N}"[..36],
                BankType = seed.BankType,
                TrackKey = seed.TrackKey,
                Topic = topic.Length > 120 ? topic[..120] : topic,
                Difficulty = targetDiff,
                BloomLevel = bloom,
                TagsJson = seed.TagsJson,
                PayloadJson = payloadJson,
                SourceName = seed.SourceName,
                SourceUrl = seed.SourceUrl,
                OriginType = QuestionBankItem.OriginAiVariant,
                ParentSeedId = seed.Id,
                // BẮT BUỘC lưu ở trạng thái Draft — chỉ Admin duyệt đối chiếu 2 cột mới mở thi
                Status = QuestionBankItem.StatusDraft,
                CreatedBy = userId,
                ReviewNote = $"Sinh biến thể bám gốc #{seed.ExternalKey} bởi {provider}. Đang chờ kiểm duyệt.",
                CreatedAt = now,
                UpdatedAt = now
            };

            _db.QuestionBankItems.Add(draft);
            await _db.SaveChangesAsync(ct);

            return Ok(new
            {
                success = true,
                draftId = draft.Id,
                topic = draft.Topic,
                provider,
                message = "Đã sinh bản nháp biến thể AI và đưa sang tab Chờ duyệt để đối chiếu 2 cột."
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Review(long id, [FromBody] ReviewQuestionRequest req, CancellationToken ct)
        {
            int userId = CurrentUserId;
            var item = await _db.QuestionBankItems.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (item == null) return NotFound(new { success = false, message = "Không tìm thấy câu hỏi." });

            string decision = (req.Decision ?? "approve").Trim().ToLowerInvariant();
            if (decision is not ("approve" or "reject"))
                return BadRequest(new { success = false, message = "Quyết định kiểm duyệt không hợp lệ." });

            if (!string.IsNullOrWhiteSpace(req.Topic))
                item.Topic = req.Topic.Trim().Length > 120 ? req.Topic.Trim()[..120] : req.Topic.Trim();
            if (req.Difficulty is >= 1 and <= 3)
                item.Difficulty = req.Difficulty.Value;
            if (!string.IsNullOrWhiteSpace(req.BloomLevel))
                item.BloomLevel = NormalizeBloom(req.BloomLevel, item.BloomLevel);
            if (!string.IsNullOrWhiteSpace(req.SourceName))
                item.SourceName = req.SourceName.Trim().Length > 160 ? req.SourceName.Trim()[..160] : req.SourceName.Trim();
            if (!string.IsNullOrWhiteSpace(req.SourceUrl))
            {
                if (!IsValidHttpUrl(req.SourceUrl))
                    return BadRequest(new { success = false, message = "Link nguồn tham khảo phải bắt đầu bằng https:// hoặc http://." });
                item.SourceUrl = req.SourceUrl.Trim().Length > 500 ? req.SourceUrl.Trim()[..500] : req.SourceUrl.Trim();
            }
            if (!string.IsNullOrWhiteSpace(req.PayloadJson))
            {
                if (!ValidatePayloadJson(item.BankType, req.PayloadJson, out string? vErr))
                    return BadRequest(new { success = false, message = vErr ?? "Payload JSON không hợp lệ." });
                item.PayloadJson = req.PayloadJson.Trim();
            }

            DateTime now = DateTime.UtcNow;
            item.Status = decision == "approve" ? QuestionBankItem.StatusApproved : QuestionBankItem.StatusRejected;
            item.ReviewedBy = userId;
            item.ReviewedAt = now;
            item.ReviewNote = string.IsNullOrWhiteSpace(req.ReviewNote)
                ? (decision == "approve" ? "Đã kiểm duyệt và mở thi." : "Từ chối sau khi đối chiếu.")
                : (req.ReviewNote.Trim().Length > 300 ? req.ReviewNote.Trim()[..300] : req.ReviewNote.Trim());
            item.UpdatedAt = now;

            if (decision == "approve" && item.ReportCount > 0)
            {
                var openReports = await _db.QuestionReports
                    .Where(r => r.QuestionItemId == item.Id && r.Status == QuestionReport.StatusOpen)
                    .ToListAsync(ct);
                foreach (var rep in openReports)
                {
                    rep.Status = QuestionReport.StatusResolved;
                    rep.ResolvedBy = userId;
                    rep.ResolvedAt = now;
                }
                item.ReportCount = 0;
            }

            await _db.SaveChangesAsync(ct);
            await _bank.ReloadFromDatabaseAsync(_db, ct);

            return Ok(new
            {
                success = true,
                status = item.Status,
                message = decision == "approve" ? "Đã duyệt câu hỏi và đưa vào phòng thi." : "Đã từ chối câu hỏi."
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(long id, [FromBody] UpdateQuestionRequest req, CancellationToken ct)
        {
            int userId = CurrentUserId;
            var item = await _db.QuestionBankItems.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (item == null) return NotFound(new { success = false, message = "Không tìm thấy câu hỏi." });

            if (!string.IsNullOrWhiteSpace(req.TrackKey))
                item.TrackKey = AdaptiveLevelService.ResolveTrackKey(req.TrackKey, null, item.Topic);
            if (!string.IsNullOrWhiteSpace(req.Topic))
                item.Topic = req.Topic.Trim().Length > 120 ? req.Topic.Trim()[..120] : req.Topic.Trim();
            if (req.Difficulty is >= 1 and <= 3)
                item.Difficulty = req.Difficulty.Value;
            if (!string.IsNullOrWhiteSpace(req.BloomLevel))
                item.BloomLevel = NormalizeBloom(req.BloomLevel, item.BloomLevel);
            if (!string.IsNullOrWhiteSpace(req.SourceName))
                item.SourceName = req.SourceName.Trim().Length > 160 ? req.SourceName.Trim()[..160] : req.SourceName.Trim();
            if (!string.IsNullOrWhiteSpace(req.SourceUrl))
            {
                if (!IsValidHttpUrl(req.SourceUrl))
                    return BadRequest(new { success = false, message = "Link nguồn tham khảo không hợp lệ." });
                item.SourceUrl = req.SourceUrl.Trim().Length > 500 ? req.SourceUrl.Trim()[..500] : req.SourceUrl.Trim();
            }
            if (!string.IsNullOrWhiteSpace(req.PayloadJson))
            {
                if (!ValidatePayloadJson(item.BankType, req.PayloadJson, out string? vErr))
                    return BadRequest(new { success = false, message = vErr ?? "Payload JSON không hợp lệ." });
                item.PayloadJson = req.PayloadJson.Trim();
            }
            if (!string.IsNullOrWhiteSpace(req.Status))
            {
                string st = req.Status.Trim().ToLowerInvariant();
                if (st is QuestionBankItem.StatusApproved or QuestionBankItem.StatusDraft or QuestionBankItem.StatusNeedsReview or QuestionBankItem.StatusRejected)
                    item.Status = st;
            }

            item.ReviewedBy = userId;
            item.ReviewedAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await _bank.ReloadFromDatabaseAsync(_db, ct);

            return Ok(new { success = true, message = "Đã cập nhật câu hỏi và đồng bộ lại kho đề." });
        }

        /// <summary>
        /// Tạm rút / ẩn nhanh một câu hỏi khỏi bộ đề đang mở thi (chuyển sang tab Chờ duyệt / Cần rà soát và làm mới RAM cache).
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> WithdrawFromExam(long id, CancellationToken ct)
        {
            var item = await _db.QuestionBankItems.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (item == null)
                return NotFound(new { success = false, message = "Không tìm thấy câu hỏi." });

            item.Status = QuestionBankItem.StatusNeedsReview;
            item.ReviewNote = "Quản trị viên tạm rút khỏi đề thi để rà soát.";
            item.ReviewedBy = CurrentUserId;
            item.ReviewedAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await _bank.ReloadFromDatabaseAsync(_db, ct);

            return Ok(new
            {
                success = true,
                message = $"Đã tạm rút câu hỏi \"{item.ExternalKey}\" sang mục Chờ duyệt và cập nhật kho đề thi."
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResolveReport(long id, [FromBody] ResolveReportRequest req, CancellationToken ct)
        {
            int userId = CurrentUserId;
            var rep = await _db.QuestionReports.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (rep == null) return NotFound(new { success = false, message = "Không tìm thấy báo lỗi." });

            string action = (req.Action ?? "resolved").Trim().ToLowerInvariant();
            if (action is not (QuestionReport.StatusResolved or QuestionReport.StatusDismissed))
                return BadRequest(new { success = false, message = "Trạng thái xử lý không hợp lệ." });

            DateTime now = DateTime.UtcNow;
            rep.Status = action;
            rep.ResolvedBy = userId;
            rep.ResolvedAt = now;
            await _db.SaveChangesAsync(ct);

            var item = await _db.QuestionBankItems.FirstOrDefaultAsync(x => x.Id == rep.QuestionItemId, ct);
            if (item != null)
            {
                item.ReportCount = await _db.QuestionReports
                    .CountAsync(r => r.QuestionItemId == item.Id && r.Status == QuestionReport.StatusOpen, ct);

                if (req.ReapproveItem && item.Status == QuestionBankItem.StatusNeedsReview)
                {
                    item.Status = QuestionBankItem.StatusApproved;
                    item.ReviewedBy = userId;
                    item.ReviewedAt = now;
                    item.ReviewNote = "Đã kiểm tra báo lỗi và xác nhận mở lại câu hỏi.";
                }
                item.UpdatedAt = now;
                await _db.SaveChangesAsync(ct);
                await _bank.ReloadFromDatabaseAsync(_db, ct);
            }

            return Ok(new { success = true, message = "Đã cập nhật trạng thái báo lỗi." });
        }

        private async Task<(bool Success, string Topic, string PayloadJson, string BloomLevel, string Provider, string? ErrorMessage)>
            GenerateGroundedVariantAsync(QuestionBankItem seedItem, byte targetDifficulty)
        {
            byte diff = Math.Clamp(targetDifficulty, (byte)1, (byte)3);
            string diffLabel = AdaptiveLevelService.GetDifficultyBadgeLabel(diff);
            string diffCode = AdaptiveLevelService.DifficultyToBankCode(diff);
            string bloomDefault = AdaptiveLevelService.DefaultBloomForDifficulty(diff);
            string seedPayloadShort = seedItem.PayloadJson.Length > 2200 ? seedItem.PayloadJson[..2200] + "..." : seedItem.PayloadJson;

            if (seedItem.BankType == "mcq")
            {
                string sysPrompt = @"Bạn là Giảng viên CNTT biên soạn câu hỏi biến thể từ ĐỀ GỐC đã kiểm chứng.
QUY TẮC NGHIÊM NGẶT:
- Bám sát cùng mảng kiến thức & nguồn tài liệu tham khảo của đề gốc, NHƯNG thay đổi bối cảnh kỹ thuật / góc hỏi để tạo câu mới không trùng lặp câu chữ.
- CHỐNG ĐOÁN MÒ: 4 phương án A/B/C/D phải có độ dài tương đương nhau; 3 phương án nhiễu phải là nhầm lẫn kỹ thuật có thật.
- CHỈ trả về 1 JSON hợp lệ:
{
  ""topic"": ""Tên chủ đề ngắn (2-6 từ)"",
  ""bloomLevel"": ""Remember | Understand | Apply | Analyze"",
  ""question"": ""Nội dung câu hỏi tiếng Việt mới"",
  ""codeSnippet"": null,
  ""options"": [""Phương án 1"", ""Phương án 2"", ""Phương án 3"", ""Phương án 4""],
  ""correctIndex"": 0,
  ""explanation"": ""Giải thích chuẩn xác kỹ thuật""
}";
                string userPrompt = $@"Chuyên ngành: {seedItem.TrackKey}
Mức độ khó mục tiêu cho biến thể: {diffLabel} ({diffCode})
Nguồn gốc chuẩn phải bám sát: {seedItem.SourceName} ({seedItem.SourceUrl})
ĐỀ GỐC (JSON):
{seedPayloadShort}";

                var res = await _aiService.GenerateContentWithMetadataAsync(userPrompt, isPro: true, systemInstruction: sysPrompt, temperature: 0.4, responseJson: true);
                string prov = string.IsNullOrWhiteSpace(res.ProviderLabel) ? "AI Gateway" : res.ProviderLabel;
                if (res.IsError || string.IsNullOrWhiteSpace(res.Content))
                    return (false, seedItem.Topic, "{}", bloomDefault, prov, res.Content);

                try
                {
                    using var doc = JsonDocument.Parse(StripJsonFence(res.Content));
                    var jo = doc.RootElement;
                    string q = ReadString(jo, "question", "");
                    var opts = new List<string>();
                    if (jo.TryGetProperty("options", out var oArr) && oArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var o in oArr.EnumerateArray())
                        {
                            string? os = o.GetString()?.Trim();
                            if (!string.IsNullOrWhiteSpace(os)) opts.Add(os);
                        }
                    }
                    if (string.IsNullOrWhiteSpace(q) || opts.Count < 4)
                        return (false, seedItem.Topic, "{}", bloomDefault, prov, "AI chưa sinh đủ câu hỏi và 4 phương án hợp lệ.");

                    string topic = ReadString(jo, "topic", seedItem.Topic);
                    if (topic.Length > 120) topic = topic[..120];
                    string bloom = NormalizeBloom(ReadString(jo, "bloomLevel", ""), bloomDefault);
                    int correctIdx = Math.Clamp(ReadInt(jo, "correctIndex", 0), 0, 3);
                    string exp = ReadString(jo, "explanation", "Xem giải thích kỹ thuật theo tài liệu tham khảo.");
                    string? snippet = jo.TryGetProperty("codeSnippet", out var snp) && snp.ValueKind == JsonValueKind.String ? snp.GetString() : null;

                    var tags = new List<string>();
                    try { tags = JsonSerializer.Deserialize<List<string>>(seedItem.TagsJson ?? "[]", JsonReadOpts) ?? new(); } catch { }

                    var mcqPayload = new McqBankItem
                    {
                        Id = $"ai-var-{Guid.NewGuid():N}"[..16],
                        Track = seedItem.TrackKey,
                        Topic = topic,
                        Difficulty = diffCode,
                        Tags = tags,
                        Question = q,
                        CodeSnippet = string.IsNullOrWhiteSpace(snippet) ? null : snippet,
                        Options = opts.Take(4).ToList(),
                        CorrectIndex = correctIdx,
                        Explanation = exp
                    };
                    return (true, topic, JsonSerializer.Serialize(mcqPayload, JsonWriteOpts), bloom, prov, null);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[QuestionBank] Lỗi parse biến thể MCQ.");
                    return (false, seedItem.Topic, "{}", bloomDefault, prov, "Định dạng JSON biến thể AI trả về chưa hợp lệ.");
                }
            }

            if (seedItem.BankType == "bughunt")
            {
                string sysPrompt = @"Bạn là Giảng viên CNTT biên soạn bài Săn lỗi (BugHunt) biến thể từ ĐỀ GỐC đã kiểm chứng.
Tạo đoạn code ngắn 6-10 dòng có ĐÚNG 1 dòng lỗi logic/hiệu năng/bảo mật (bugLine đánh số từ 1) và 4 phương án giải thích có độ dài cân đối.
CHỈ trả về 1 JSON hợp lệ:
{
  ""title"": ""Tiêu đề ngắn"",
  ""bloomLevel"": ""Apply | Analyze"",
  ""language"": ""csharp | javascript | python | sql | java"",
  ""prompt"": ""Yêu cầu tìm lỗi"",
  ""codeLines"": [""dòng 1"", ""dòng 2""],
  ""bugLine"": 2,
  ""options"": [""Phương án 1"", ""Phương án 2"", ""Phương án 3"", ""Phương án 4""],
  ""correctOptionIndex"": 0,
  ""fixedCode"": ""Đoạn code đã sửa"",
  ""explanation"": ""Giải thích chi tiết""
}";
                string userPrompt = $@"Mức độ khó mục tiêu: {diffLabel}
Nguồn tham khảo: {seedItem.SourceName} ({seedItem.SourceUrl})
ĐỀ GỐC:
{seedPayloadShort}";

                var res = await _aiService.GenerateContentWithMetadataAsync(userPrompt, isPro: true, systemInstruction: sysPrompt, temperature: 0.4, responseJson: true);
                string prov = string.IsNullOrWhiteSpace(res.ProviderLabel) ? "AI Gateway" : res.ProviderLabel;
                if (res.IsError || string.IsNullOrWhiteSpace(res.Content))
                    return (false, seedItem.Topic, "{}", bloomDefault, prov, res.Content);

                try
                {
                    using var doc = JsonDocument.Parse(StripJsonFence(res.Content));
                    var jo = doc.RootElement;
                    var lines = jo.TryGetProperty("codeLines", out var lArr) && lArr.ValueKind == JsonValueKind.Array
                        ? lArr.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList()
                        : new List<string>();
                    var opts = jo.TryGetProperty("options", out var oArr) && oArr.ValueKind == JsonValueKind.Array
                        ? oArr.EnumerateArray().Select(x => (x.GetString() ?? string.Empty).Trim()).Where(s => !string.IsNullOrWhiteSpace(s)).Take(4).ToList()
                        : new List<string>();
                    string title = ReadString(jo, "title", seedItem.Topic);

                    if (lines.Count < 3 || opts.Count != 4 || string.IsNullOrWhiteSpace(title))
                        return (false, seedItem.Topic, "{}", bloomDefault, prov, "AI sinh bài Săn lỗi chưa đủ codeLines hoặc 4 phương án.");

                    var tags = new List<string>();
                    try { tags = JsonSerializer.Deserialize<List<string>>(seedItem.TagsJson ?? "[]", JsonReadOpts) ?? new(); } catch { }

                    var bh = new BugHuntBankItem
                    {
                        Id = $"ai-bh-{Guid.NewGuid():N}"[..16],
                        Title = title.Length > 120 ? title[..120] : title,
                        Language = ReadString(jo, "language", "csharp").ToLowerInvariant(),
                        Difficulty = diffLabel,
                        Tags = tags,
                        Prompt = ReadString(jo, "prompt", "Tìm dòng code gây lỗi chính."),
                        CodeLines = lines,
                        BugLine = Math.Clamp(ReadInt(jo, "bugLine", 1), 1, lines.Count),
                        Options = opts,
                        CorrectOptionIndex = Math.Clamp(ReadInt(jo, "correctOptionIndex", 0), 0, 3),
                        FixedCode = ReadString(jo, "fixedCode", ""),
                        Explanation = ReadString(jo, "explanation", "Xem phân tích dòng lỗi.")
                    };
                    string bloom = NormalizeBloom(ReadString(jo, "bloomLevel", ""), bloomDefault);
                    return (true, bh.Title, JsonSerializer.Serialize(bh, JsonWriteOpts), bloom, prov, null);
                }
                catch
                {
                    return (false, seedItem.Topic, "{}", bloomDefault, prov, "Định dạng JSON biến thể BugHunt chưa hợp lệ.");
                }
            }

            return (false, seedItem.Topic, "{}", bloomDefault, "unsupported",
                $"AI sinh biến thể tự động hiện hỗ trợ Trắc nghiệm (MCQ) và Săn lỗi (BugHunt). Với dạng `{seedItem.BankType}`, vui lòng dùng Sửa/Thêm thủ công hoặc Import JSON để đảm bảo test case chuẩn xác 100%.");
        }

        private static bool IsValidHttpUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
        }

        private static string NormalizeBloom(string? raw, string fallback)
        {
            string s = (raw ?? string.Empty).Trim();
            if (s.Equals("Remember", StringComparison.OrdinalIgnoreCase)) return "Remember";
            if (s.Equals("Understand", StringComparison.OrdinalIgnoreCase)) return "Understand";
            if (s.Equals("Apply", StringComparison.OrdinalIgnoreCase)) return "Apply";
            if (s.Equals("Analyze", StringComparison.OrdinalIgnoreCase)) return "Analyze";
            return fallback;
        }

        private static bool ValidatePayloadJson(string bankType, string payloadJson, out string? error)
        {
            error = null;
            try
            {
                switch (bankType)
                {
                    case "mcq":
                        var m = JsonSerializer.Deserialize<McqBankItem>(payloadJson, JsonReadOpts);
                        if (m == null || string.IsNullOrWhiteSpace(m.Question) || m.Options.Count < 4)
                        {
                            error = "Payload MCQ phải có `question` và đúng 4 `options`.";
                            return false;
                        }
                        return true;
                    case "code_js":
                    case "code_python":
                        var c = JsonSerializer.Deserialize<CodeJsBankItem>(payloadJson, JsonReadOpts);
                        if (c == null || string.IsNullOrWhiteSpace(c.Title) || string.IsNullOrWhiteSpace(c.Prompt))
                        {
                            error = "Payload Code phải có `title` và `prompt`.";
                            return false;
                        }
                        return true;
                    case "code_sql":
                        var s = JsonSerializer.Deserialize<CodeSqlBankItem>(payloadJson, JsonReadOpts);
                        if (s == null || string.IsNullOrWhiteSpace(s.Title) || string.IsNullOrWhiteSpace(s.SetupSql))
                        {
                            error = "Payload SQL phải có `title` và `setupSql`.";
                            return false;
                        }
                        return true;
                    case "bughunt":
                        var b = JsonSerializer.Deserialize<BugHuntBankItem>(payloadJson, JsonReadOpts);
                        if (b == null || string.IsNullOrWhiteSpace(b.Title) || b.CodeLines.Count < 2 || b.Options.Count < 4)
                        {
                            error = "Payload BugHunt phải có `title`, `codeLines` và 4 `options`.";
                            return false;
                        }
                        return true;
                    case "casestudy":
                        var cs = JsonSerializer.Deserialize<CaseStudyBankItem>(payloadJson, JsonReadOpts);
                        if (cs == null || string.IsNullOrWhiteSpace(cs.Title) || cs.Steps.Count == 0)
                        {
                            error = "Payload CaseStudy phải có `title` và mảng `steps`.";
                            return false;
                        }
                        return true;
                    default:
                        error = "Loại câu hỏi không hỗ trợ.";
                        return false;
                }
            }
            catch (Exception ex)
            {
                error = $"Lỗi cú pháp Payload JSON: {ex.Message}";
                return false;
            }
        }

        private static string ReadString(JsonElement el, string prop, string fallback)
        {
            if (el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String)
            {
                string? s = p.GetString();
                if (!string.IsNullOrWhiteSpace(s)) return s.Trim();
            }
            return fallback;
        }

        private static int ReadInt(JsonElement el, string prop, int fallback)
        {
            if (el.TryGetProperty(prop, out var p))
            {
                if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out int v)) return v;
                if (p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), out int sv)) return sv;
            }
            return fallback;
        }

        private static string StripJsonFence(string raw)
        {
            string s = (raw ?? string.Empty).Trim();
            if (s.StartsWith("```", StringComparison.Ordinal))
            {
                int nl = s.IndexOf('\n');
                if (nl >= 0) s = s[(nl + 1)..];
                int end = s.LastIndexOf("```", StringComparison.Ordinal);
                if (end >= 0) s = s[..end];
            }
            int first = s.IndexOf('{');
            int last = s.LastIndexOf('}');
            if (first >= 0 && last > first) s = s[first..(last + 1)];
            return s.Trim();
        }

        private async Task WriteAiLogAsync(int userId, string actionType, string provider, int latencyMs, bool ok, string? err, CancellationToken ct)
        {
            try
            {
                var usage = LlmTelemetryContext.TakeLastUsage();
                _db.AILogs.Add(new AILog
                {
                    UserID = userId > 0 ? userId : null,
                    RequestType = actionType,
                    InputText = string.Empty,
                    OutputText = string.Empty,
                    ApiProvider = usage?.Provider ?? (provider.Length > 40 ? provider[..40] : provider),
                    ModelName = usage?.ModelName,
                    PromptTokens = usage?.PromptTokens ?? 0,
                    CompletionTokens = usage?.CompletionTokens ?? 0,
                    UsedTokens = usage?.TotalTokens ?? 0,
                    LatencyMs = latencyMs,
                    EstimatedCostUsd = usage?.EstimatedCostUsd ?? 0m,
                    IsSuccess = ok,
                    ErrorMessage = string.IsNullOrWhiteSpace(err) ? null : (err.Length > 300 ? err[..300] : err),
                    CreatedAt = DateTime.Now
                });
                await _db.SaveChangesAsync(ct);
            }
            catch { }
        }
    }
}
