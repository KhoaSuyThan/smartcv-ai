using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Controllers;
using DoAnCS.Data;
using DoAnCS.Hubs;
using DoAnCS.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    public sealed class AddEnterpriseQuestionRequestDto
    {
        public int? ApplicationId { get; set; }
        public int? JobId { get; set; }
        public int? ResumeId { get; set; }
        public string SourceType { get; set; } = "hr_custom"; // github_live_code | github_qa | cv_deep | hr_custom
        public string RoundType { get; set; } = "star_qa";    // quiz | live_code | case_study | star_qa
        public string? Topic { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public object? Payload { get; set; }
    }

    public sealed class AddEnterpriseQuestionsBatchRequestDto
    {
        public int? ApplicationId { get; set; }
        public int? JobId { get; set; }
        public int? ResumeId { get; set; }
        public List<AddEnterpriseQuestionRequestDto> Items { get; set; } = new();
    }

    public sealed class SendEnterpriseAssessmentRequestDto
    {
        public int? ApplicationId { get; set; }
        public int? JobId { get; set; }
        public int? ResumeId { get; set; }
        public int? AssessmentId { get; set; }
        public string? Title { get; set; }
        public int? TimeLimitMinutes { get; set; }
        public int ExpiresInDays { get; set; } = 7;
    }

    public sealed class ProctoringEventRequestDto
    {
        public string Type { get; set; } = string.Empty;
        public string Severity { get; set; } = "warning";
        public string Detail { get; set; } = string.Empty;
        public int Penalty { get; set; }
        public int DurationSeconds { get; set; }
        public int OutCount { get; set; }
        public string? SnapshotDataUrl { get; set; }
    }

    public sealed class SubmitAssessmentAnswerItemDto
    {
        public long QuestionId { get; set; }
        public int? SelectedOptionIndex { get; set; }
        public int? SelectedBugLine { get; set; }
        public string? FixedCodeLine { get; set; }
        public string? TextAnswer { get; set; }
    }

    public sealed class SubmitEnterpriseAssessmentRequestDto
    {
        public string SubmitReason { get; set; } = "candidate_submit";
        public int OutOfFocusCount { get; set; }
        public int TotalOutSeconds { get; set; }
        public List<SubmitAssessmentAnswerItemDto> Answers { get; set; } = new();
    }

    public sealed class SaveEnterpriseDraftRequestDto
    {
        public List<SubmitAssessmentAnswerItemDto> Answers { get; set; } = new();
    }

    public sealed class EnterpriseAssessmentActionResult
    {
        public bool Success { get; set; }
        public int StatusCode { get; set; } = 200;
        public string Message { get; set; } = string.Empty;
        public object? Payload { get; set; }
    }

    public interface IEnterpriseAssessmentService
    {
        Task<EnterpriseAssessmentActionResult> GetQueueAsync(int? companyId, bool isAdmin, int? applicationId, int? jobId, int? resumeId, CancellationToken ct = default);
        Task<EnterpriseAssessmentActionResult> AddQuestionAsync(int? companyId, int recruiterUserId, bool isAdmin, AddEnterpriseQuestionRequestDto req, CancellationToken ct = default);
        Task<EnterpriseAssessmentActionResult> AddQuestionsBatchAsync(int? companyId, int recruiterUserId, bool isAdmin, AddEnterpriseQuestionsBatchRequestDto req, CancellationToken ct = default);
        Task<EnterpriseAssessmentActionResult> RemoveQuestionAsync(int? companyId, bool isAdmin, long questionId, CancellationToken ct = default);
        Task<EnterpriseAssessmentActionResult> SendAssessmentAsync(int? companyId, int recruiterUserId, bool isAdmin, SendEnterpriseAssessmentRequestDto req, string? baseUrl, CancellationToken ct = default);
        Task<EnterpriseAssessmentActionResult> GetReportForEnterpriseAsync(int? companyId, bool isAdmin, int assessmentId, CancellationToken ct = default);
        Task<EnterpriseAssessment?> LoadForCandidateAsync(int assessmentId, int candidateUserId, bool isAdmin, CancellationToken ct = default);
        Task<(EnterpriseAssessment? Assessment, bool ReloadPenalized)> HandleCandidateAccessAndAutoFinalizeAsync(int assessmentId, int candidateUserId, bool isAdmin, bool countReloadViolation, CancellationToken ct = default);
        Task<EnterpriseAssessmentActionResult> SaveDraftAnswersAsync(int assessmentId, int candidateUserId, bool isAdmin, SaveEnterpriseDraftRequestDto? req, CancellationToken ct = default);
        Task<(bool Ok, string? Error)> ResetAssessmentForDemoAsync(int assessmentId, int candidateUserId, bool isAdmin, CancellationToken ct = default);
        Task<(bool Ok, string? Error, EnterpriseAssessment? Assessment)> StartAttemptAsync(int assessmentId, int candidateUserId, bool isAdmin, CancellationToken ct = default);
        Task<EnterpriseAssessmentActionResult> RecordProctoringEventAsync(int assessmentId, int candidateUserId, bool isAdmin, ProctoringEventRequestDto evt, CancellationToken ct = default);
        Task<EnterpriseAssessmentActionResult> SubmitAssessmentAsync(int assessmentId, int candidateUserId, bool isAdmin, SubmitEnterpriseAssessmentRequestDto req, CancellationToken ct = default);
    }

    /// <summary>
    /// Engine Phỏng vấn Online Chính thức của Doanh nghiệp (PHẦN IV — 4B):
    /// - Gom đề từ 4 nguồn (github_live_code | github_qa | cv_deep | hr_custom), chống IDOR tuyệt đối theo CompanyID &amp; CandidateUserID.
    /// - Tự động chia tối đa 2 vòng (V1: quiz + live_code | V2: case_study + star_qa), tự bỏ vòng rỗng, không chặn điểm sàn chuyển vòng.
    /// - Khóa cứng MaxOutCount/MaxOutSeconds từ cấu hình tập trung của Admin.
    /// - Chấm V1 tất định 100% (Live Code 50/30/20, Quiz 100), V2 chấm AI STAR có hiệu chuẩn chống chấm ảo; tách bạch OverallScore và IntegrityScore.
    /// </summary>
    public sealed class EnterpriseAssessmentService : IEnterpriseAssessmentService
    {
        private readonly AppDbContext _db;
        private readonly IAIService _aiService;
        private readonly IInterviewConfigService _interviewConfig;
        private readonly IHubContext<UserSessionHub>? _hubContext;
        private readonly IEmailService? _emailService;
        private readonly ILogger<EnterpriseAssessmentService> _logger;

        public EnterpriseAssessmentService(
            AppDbContext db,
            IAIService aiService,
            IInterviewConfigService interviewConfig,
            ILogger<EnterpriseAssessmentService> logger,
            IHubContext<UserSessionHub>? hubContext = null,
            IEmailService? emailService = null)
        {
            _db = db;
            _aiService = aiService;
            _interviewConfig = interviewConfig;
            _logger = logger;
            _hubContext = hubContext;
            _emailService = emailService;
        }

        public static byte ResolveRoundNumber(string? roundType) =>
            (roundType ?? string.Empty).Trim().ToLowerInvariant() is "quiz" or "live_code" ? (byte)1 : (byte)2;

        public static string NormalizeRoundType(string? raw)
        {
            return (raw ?? "star_qa").Trim().ToLowerInvariant() switch
            {
                "quiz" or "quiz_custom" => "quiz",
                "live_code" or "bug_hunt" => "live_code",
                "case_study" or "case" => "case_study",
                _ => "star_qa"
            };
        }

        public static string ResolveIntegrityVerdict(int score) =>
            score >= 80 ? "clean" : (score >= 50 ? "warning" : "high_risk");

        public static int ComputeSuggestedMinutes(IEnumerable<EnterpriseAssessmentQuestion> questions)
        {
            double total = 0;
            foreach (var q in questions)
            {
                total += q.RoundType switch
                {
                    "quiz" => 1.5,
                    "live_code" => 3.0,
                    "case_study" => 5.0,
                    _ => 3.0
                };
            }
            return Math.Clamp((int)Math.Ceiling(total), 10, 120);
        }

        private sealed class ResolvedTargetContext
        {
            public bool Allowed { get; init; }
            public int StatusCode { get; init; } = 200;
            public string? Error { get; init; }
            public int CompanyId { get; init; }
            public int? ApplicationId { get; init; }
            public int CandidateUserId { get; init; }
            public int? JobId { get; init; }
            public string JobTitle { get; init; } = string.Empty;
            public string CompanyName { get; init; } = string.Empty;
            public string CandidateName { get; init; } = string.Empty;
            public string CandidateEmail { get; init; } = string.Empty;
        }

        private async Task<ResolvedTargetContext> ResolveTargetContextAsync(
            int? recruiterCompanyId,
            bool isAdmin,
            int? applicationId,
            int? jobId,
            int? resumeId,
            CancellationToken ct)
        {
            if (applicationId.HasValue && applicationId.Value > 0)
            {
                var app = await _db.Applications
                    .AsNoTracking()
                    .Include(a => a.Job)
                        .ThenInclude(j => j.Company)
                    .Include(a => a.Resume)
                        .ThenInclude(r => r.User)
                    .FirstOrDefaultAsync(a => a.ApplicationID == applicationId.Value, ct);

                if (app == null || app.Job == null || app.Resume == null)
                    return new ResolvedTargetContext { Allowed = false, StatusCode = 404, Error = "Không tìm thấy đơn ứng tuyển." };

                if (!isAdmin && (!recruiterCompanyId.HasValue || app.Job.CompanyID != recruiterCompanyId.Value))
                    return new ResolvedTargetContext { Allowed = false, StatusCode = 403, Error = "Bạn không có quyền thao tác đề phỏng vấn cho đơn ứng tuyển này." };

                return new ResolvedTargetContext
                {
                    Allowed = true,
                    CompanyId = app.Job.CompanyID,
                    ApplicationId = app.ApplicationID,
                    CandidateUserId = app.Resume.UserID,
                    JobId = app.JobID,
                    JobTitle = app.Job.Title,
                    CompanyName = app.Job.Company?.Name ?? "Doanh nghiệp tuyển dụng",
                    CandidateName = app.Resume.User?.FullName ?? app.Resume.FullName ?? $"Ứng viên #{app.ResumeID}",
                    CandidateEmail = app.Resume.User?.Email ?? app.Resume.Email ?? string.Empty
                };
            }

            if (jobId.HasValue && jobId.Value > 0 && resumeId.HasValue && resumeId.Value > 0)
            {
                // Ưu tiên tìm Application khớp (JobId, ResumeId) nếu ứng viên đã nộp đơn
                var linkedApp = await _db.Applications
                    .AsNoTracking()
                    .Where(a => a.JobID == jobId.Value && a.ResumeID == resumeId.Value)
                    .Select(a => (int?)a.ApplicationID)
                    .FirstOrDefaultAsync(ct);

                if (linkedApp.HasValue)
                    return await ResolveTargetContextAsync(recruiterCompanyId, isAdmin, linkedApp.Value, null, null, ct);

                var job = await _db.Jobs.AsNoTracking().Include(j => j.Company).FirstOrDefaultAsync(j => j.JobID == jobId.Value, ct);
                if (job == null)
                    return new ResolvedTargetContext { Allowed = false, StatusCode = 404, Error = "Không tìm thấy tin tuyển dụng." };

                if (!isAdmin && (!recruiterCompanyId.HasValue || job.CompanyID != recruiterCompanyId.Value))
                    return new ResolvedTargetContext { Allowed = false, StatusCode = 403, Error = "Bạn không có quyền thao tác tin tuyển dụng này." };

                var resume = await _db.Resumes.AsNoTracking().Include(r => r.User).FirstOrDefaultAsync(r => r.ResumeID == resumeId.Value, ct);
                if (resume == null)
                    return new ResolvedTargetContext { Allowed = false, StatusCode = 404, Error = "Không tìm thấy hồ sơ CV của ứng viên." };

                if (!isAdmin && !(resume.IsPublic && !resume.IsDraft))
                    return new ResolvedTargetContext { Allowed = false, StatusCode = 403, Error = "Hồ sơ ứng viên đang ở chế độ riêng tư và chưa ứng tuyển vào vị trí này." };

                return new ResolvedTargetContext
                {
                    Allowed = true,
                    CompanyId = job.CompanyID,
                    ApplicationId = null,
                    CandidateUserId = resume.UserID,
                    JobId = job.JobID,
                    JobTitle = job.Title,
                    CompanyName = job.Company?.Name ?? "Doanh nghiệp tuyển dụng",
                    CandidateName = resume.User?.FullName ?? resume.FullName ?? $"Ứng viên #{resume.ResumeID}",
                    CandidateEmail = resume.User?.Email ?? resume.Email ?? string.Empty
                };
            }

            return new ResolvedTargetContext { Allowed = false, StatusCode = 400, Error = "Thiếu mã đơn ứng tuyển hoặc cặp (jobId, resumeId)." };
        }

        private IQueryable<EnterpriseAssessment> QueryAssessmentsForTarget(ResolvedTargetContext target)
        {
            var q = _db.EnterpriseAssessments
                .Include(a => a.Questions)
                .Where(a => a.CompanyID == target.CompanyId && a.CandidateUserID == target.CandidateUserId);

            if (target.ApplicationId.HasValue)
                q = q.Where(a => a.ApplicationID == target.ApplicationId.Value || (a.ApplicationID == null && a.JobID == target.JobId));
            else if (target.JobId.HasValue)
                q = q.Where(a => a.JobID == target.JobId.Value);

            return q;
        }

        public async Task<EnterpriseAssessmentActionResult> GetQueueAsync(
            int? companyId,
            bool isAdmin,
            int? applicationId,
            int? jobId,
            int? resumeId,
            CancellationToken ct = default)
        {
            var target = await ResolveTargetContextAsync(companyId, isAdmin, applicationId, jobId, resumeId, ct);
            if (!target.Allowed)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = target.StatusCode, Message = target.Error ?? "Không có quyền." };

            var policy = await _interviewConfig.GetEnterpriseProctorPolicyAsync(ct);
            var list = await QueryAssessmentsForTarget(target)
                .OrderByDescending(a => a.Id)
                .Take(6)
                .ToListAsync(ct);

            var draft = list.FirstOrDefault(a => a.Status == EnterpriseAssessment.StatusDraft);
            var latestActiveOrDone = list.FirstOrDefault(a => a.Status != EnterpriseAssessment.StatusDraft);

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Payload = new
                {
                    success = true,
                    candidateName = target.CandidateName,
                    jobTitle = target.JobTitle,
                    companyName = target.CompanyName,
                    adminPolicy = new { maxOutCount = (int)policy.MaxOutCount, maxOutSeconds = policy.MaxOutSeconds },
                    assessment = draft != null ? ProjectAssessmentDto(draft, includeSolutions: true) : null,
                    latestSubmitted = latestActiveOrDone != null ? ProjectAssessmentDto(latestActiveOrDone, includeSolutions: true) : null,
                    historyCount = list.Count
                }
            };
        }

        public async Task<EnterpriseAssessmentActionResult> AddQuestionAsync(
            int? companyId,
            int recruiterUserId,
            bool isAdmin,
            AddEnterpriseQuestionRequestDto req,
            CancellationToken ct = default)
        {
            if (req == null)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 400, Message = "Dữ liệu câu hỏi không hợp lệ." };

            var target = await ResolveTargetContextAsync(companyId, isAdmin, req.ApplicationId, req.JobId, req.ResumeId, ct);
            if (!target.Allowed)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = target.StatusCode, Message = target.Error ?? "Không có quyền." };

            string qText = (req.QuestionText ?? string.Empty).Trim();
            if (qText.Length < 8)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 400, Message = "Nội dung câu hỏi quá ngắn (tối thiểu 8 ký tự)." };

            var draft = await GetOrCreateDraftAsync(target, recruiterUserId, ct);
            var (added, alreadyExists, entity) = AppendQuestionToDraft(draft, req, qText);

            if (added)
            {
                draft.TimeLimitMinutes = ComputeSuggestedMinutes(draft.Questions);
                draft.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
            }

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Message = alreadyExists
                    ? "Câu hỏi này đã có trong Đề Phỏng vấn Online của ứng viên."
                    : $"Đã lưu vào Vòng {entity!.RoundNumber} ({GetRoundTypeLabel(entity.RoundType)}).",
                Payload = new
                {
                    success = true,
                    alreadyExists,
                    addedQuestionId = entity?.Id,
                    message = alreadyExists
                        ? "Câu hỏi này đã có trong Đề Phỏng vấn Online của ứng viên."
                        : $"Đã lưu vào Vòng {entity!.RoundNumber} ({GetRoundTypeLabel(entity.RoundType)}).",
                    assessment = ProjectAssessmentDto(draft, includeSolutions: true)
                }
            };
        }

        public async Task<EnterpriseAssessmentActionResult> AddQuestionsBatchAsync(
            int? companyId,
            int recruiterUserId,
            bool isAdmin,
            AddEnterpriseQuestionsBatchRequestDto req,
            CancellationToken ct = default)
        {
            if (req == null || req.Items == null || req.Items.Count == 0)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 400, Message = "Chưa có câu hỏi nào để lưu." };

            var target = await ResolveTargetContextAsync(companyId, isAdmin, req.ApplicationId, req.JobId, req.ResumeId, ct);
            if (!target.Allowed)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = target.StatusCode, Message = target.Error ?? "Không có quyền." };

            var draft = await GetOrCreateDraftAsync(target, recruiterUserId, ct);
            int addedCount = 0;
            int skippedDup = 0;

            foreach (var item in req.Items.Take(20))
            {
                string qText = (item.QuestionText ?? string.Empty).Trim();
                if (qText.Length < 8) continue;
                var (added, dup, _) = AppendQuestionToDraft(draft, item, qText);
                if (added) addedCount++;
                else if (dup) skippedDup++;
            }

            if (addedCount > 0)
            {
                draft.TimeLimitMinutes = ComputeSuggestedMinutes(draft.Questions);
                draft.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
            }

            string msg = addedCount > 0
                ? $"Đã gom {addedCount} câu hỏi vào Đề PV Online" + (skippedDup > 0 ? $" (bỏ qua {skippedDup} câu trùng)." : ".")
                : "Toàn bộ câu hỏi đã tồn tại trong Đề PV Online.";

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Message = msg,
                Payload = new
                {
                    success = true,
                    addedCount,
                    skippedDuplicates = skippedDup,
                    message = msg,
                    assessment = ProjectAssessmentDto(draft, includeSolutions: true)
                }
            };
        }

        private async Task<EnterpriseAssessment> GetOrCreateDraftAsync(ResolvedTargetContext target, int recruiterUserId, CancellationToken ct)
        {
            var draft = await QueryAssessmentsForTarget(target)
                .Where(a => a.Status == EnterpriseAssessment.StatusDraft)
                .OrderByDescending(a => a.Id)
                .FirstOrDefaultAsync(ct);

            if (draft != null) return draft;

            var policy = await _interviewConfig.GetEnterpriseProctorPolicyAsync(ct);
            string title = $"Phỏng vấn Online — {target.JobTitle}";
            draft = new EnterpriseAssessment
            {
                CompanyID = target.CompanyId,
                RecruiterUserID = recruiterUserId > 0 ? recruiterUserId : 1,
                ApplicationID = target.ApplicationId,
                CandidateUserID = target.CandidateUserId,
                JobID = target.JobId,
                Title = title.Length > 250 ? title[..250] : title,
                Status = EnterpriseAssessment.StatusDraft,
                TimeLimitMinutes = 20,
                MaxOutCount = policy.MaxOutCount,
                MaxOutSeconds = policy.MaxOutSeconds,
                IntegrityScore = 100,
                IntegrityVerdict = "clean",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.EnterpriseAssessments.Add(draft);
            await _db.SaveChangesAsync(ct);
            return draft;
        }

        private static (bool Added, bool Duplicate, EnterpriseAssessmentQuestion? Entity) AppendQuestionToDraft(
            EnterpriseAssessment draft,
            AddEnterpriseQuestionRequestDto req,
            string qText)
        {
            bool duplicated = draft.Questions.Any(q => q.QuestionText.Trim().Equals(qText, StringComparison.OrdinalIgnoreCase));
            if (duplicated)
                return (false, true, null);

            string roundType = NormalizeRoundType(req.RoundType);
            byte roundNum = ResolveRoundNumber(roundType);
            string srcType = string.IsNullOrWhiteSpace(req.SourceType) ? "hr_custom" : req.SourceType.Trim().ToLowerInvariant();
            if (srcType.Length > 30) srcType = srcType[..30];

            // Xử lý đúng System.Text.Json.JsonElement để tránh lỗi Newtonsoft serialize thành {"ValueKind":1}
            string? payloadJson = req.Payload switch
            {
                null => null,
                string rawStr => string.IsNullOrWhiteSpace(rawStr) ? null : rawStr,
                System.Text.Json.JsonElement je => je.ValueKind is System.Text.Json.JsonValueKind.Null or System.Text.Json.JsonValueKind.Undefined
                    ? null
                    : je.GetRawText(),
                _ => JsonConvert.SerializeObject(req.Payload)
            };

            int nextSort = draft.Questions.Count(q => q.RoundNumber == roundNum) + 1;
            var entity = new EnterpriseAssessmentQuestion
            {
                AssessmentId = draft.Id,
                SourceType = srcType,
                RoundType = roundType,
                RoundNumber = roundNum,
                SortOrder = nextSort,
                Topic = string.IsNullOrWhiteSpace(req.Topic) ? null : (req.Topic.Trim().Length > 175 ? req.Topic.Trim()[..175] : req.Topic.Trim()),
                QuestionText = qText,
                PayloadJson = payloadJson,
                CreatedAt = DateTime.UtcNow
            };
            draft.Questions.Add(entity);
            return (true, false, entity);
        }

        public async Task<EnterpriseAssessmentActionResult> RemoveQuestionAsync(int? companyId, bool isAdmin, long questionId, CancellationToken ct = default)
        {
            var q = await _db.EnterpriseAssessmentQuestions
                .Include(x => x.Assessment)
                    .ThenInclude(a => a!.Questions)
                .FirstOrDefaultAsync(x => x.Id == questionId, ct);

            if (q == null || q.Assessment == null)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 404, Message = "Không tìm thấy câu hỏi trong đề." };

            if (!isAdmin && (!companyId.HasValue || q.Assessment.CompanyID != companyId.Value))
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 403, Message = "Bạn không có quyền xóa câu hỏi này." };

            if (q.Assessment.Status != EnterpriseAssessment.StatusDraft)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 400, Message = "Đề đã phát hành cho ứng viên, không thể xóa câu hỏi." };

            var assessment = q.Assessment;
            assessment.Questions.Remove(q);
            _db.EnterpriseAssessmentQuestions.Remove(q);
            assessment.TimeLimitMinutes = ComputeSuggestedMinutes(assessment.Questions);
            assessment.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Message = "Đã gỡ câu hỏi khỏi hàng đợi.",
                Payload = new
                {
                    success = true,
                    message = "Đã gỡ câu hỏi khỏi hàng đợi.",
                    assessment = ProjectAssessmentDto(assessment, includeSolutions: true)
                }
            };
        }

        public async Task<EnterpriseAssessmentActionResult> SendAssessmentAsync(
            int? companyId,
            int recruiterUserId,
            bool isAdmin,
            SendEnterpriseAssessmentRequestDto req,
            string? baseUrl,
            CancellationToken ct = default)
        {
            if (req == null)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 400, Message = "Thiếu dữ liệu phát hành đề." };

            EnterpriseAssessment? draft = null;
            ResolvedTargetContext? target = null;

            if (req.AssessmentId.HasValue && req.AssessmentId.Value > 0)
            {
                draft = await _db.EnterpriseAssessments
                    .Include(a => a.Questions)
                    .Include(a => a.Company)
                    .Include(a => a.Job)
                    .Include(a => a.CandidateUser)
                    .FirstOrDefaultAsync(a => a.Id == req.AssessmentId.Value, ct);

                if (draft == null)
                    return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 404, Message = "Không tìm thấy đề phỏng vấn Online." };

                if (!isAdmin && (!companyId.HasValue || draft.CompanyID != companyId.Value))
                    return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 403, Message = "Bạn không có quyền phát hành đề này." };
            }
            else
            {
                target = await ResolveTargetContextAsync(companyId, isAdmin, req.ApplicationId, req.JobId, req.ResumeId, ct);
                if (!target.Allowed)
                    return new EnterpriseAssessmentActionResult { Success = false, StatusCode = target.StatusCode, Message = target.Error ?? "Không có quyền." };

                draft = await QueryAssessmentsForTarget(target)
                    .Where(a => a.Status == EnterpriseAssessment.StatusDraft)
                    .OrderByDescending(a => a.Id)
                    .FirstOrDefaultAsync(ct);
            }

            if (draft == null || draft.Questions.Count == 0)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 400, Message = "Hàng đợi chưa có câu hỏi nào. Hãy gom ít nhất 1 câu từ GitHub, CV hoặc tự thêm trước khi phát hành." };

            if (!string.IsNullOrWhiteSpace(req.Title))
                draft.Title = req.Title.Trim().Length > 250 ? req.Title.Trim()[..250] : req.Title.Trim();

            draft.TimeLimitMinutes = req.TimeLimitMinutes.HasValue && req.TimeLimitMinutes.Value >= 5
                ? Math.Clamp(req.TimeLimitMinutes.Value, 5, 180)
                : ComputeSuggestedMinutes(draft.Questions);

            // Khóa cứng quy chế chống gian lận từ cấu hình tập trung của Admin (HR không tự sửa)
            var adminPolicy = await _interviewConfig.GetEnterpriseProctorPolicyAsync(ct);
            draft.MaxOutCount = adminPolicy.MaxOutCount;
            draft.MaxOutSeconds = adminPolicy.MaxOutSeconds;
            draft.RecruiterUserID = recruiterUserId > 0 ? recruiterUserId : draft.RecruiterUserID;
            draft.Status = EnterpriseAssessment.StatusSent;
            draft.SentAt = DateTime.UtcNow;
            draft.ExpiresAt = DateTime.UtcNow.AddDays(Math.Clamp(req.ExpiresInDays > 0 ? req.ExpiresInDays : 7, 1, 30));
            draft.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);

            string takePath = $"/EnterpriseAssessment/Take/{draft.Id}";
            string companyName = target?.CompanyName ?? draft.Company?.Name ?? (await _db.Companies.AsNoTracking().Where(c => c.CompanyID == draft.CompanyID).Select(c => c.Name).FirstOrDefaultAsync(ct)) ?? "Doanh nghiệp tuyển dụng";
            string jobTitle = target?.JobTitle ?? draft.Job?.Title ?? (draft.JobID.HasValue ? await _db.Jobs.AsNoTracking().Where(j => j.JobID == draft.JobID.Value).Select(j => j.Title).FirstOrDefaultAsync(ct) : null) ?? draft.Title;
            var candidate = draft.CandidateUser ?? await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == draft.CandidateUserID, ct);

            // 1. Gửi Thông báo chuông (DB + SignalR realtime) dẫn thẳng tới /EnterpriseAssessment/Take/{id}
            try
            {
                if (_hubContext != null)
                {
                    await NotificationController.CreateNotification(
                        _db,
                        _hubContext,
                        draft.CandidateUserID,
                        "Interview",
                        $"Mời làm Phỏng vấn Online — {companyName}",
                        $"Doanh nghiệp {companyName} vừa gửi Đề Phỏng vấn Online ({draft.Questions.Count} câu · {draft.TimeLimitMinutes} phút) cho vị trí \"{jobTitle}\". Bấm để vào phòng thi.",
                        takePath);
                }
                else
                {
                    _db.Notifications.Add(new Notification
                    {
                        UserID = draft.CandidateUserID,
                        Type = "Interview",
                        Title = $"Mời làm Phỏng vấn Online — {companyName}",
                        Message = $"Doanh nghiệp {companyName} vừa gửi Đề Phỏng vấn Online ({draft.Questions.Count} câu · {draft.TimeLimitMinutes} phút) cho vị trí \"{jobTitle}\".",
                        Link = takePath,
                        IsRead = false,
                        CreatedAt = DateTime.Now
                    });
                    await _db.SaveChangesAsync(ct);
                }
            }
            catch (Exception notifEx)
            {
                _logger.LogWarning(notifEx, "[EnterpriseAssessment] Không thể tạo thông báo chuông cho Assessment #{Id}", draft.Id);
            }

            // 2. Gửi Email mời làm bài (best-effort)
            if (_emailService != null && !string.IsNullOrWhiteSpace(candidate?.Email))
            {
                try
                {
                    string fullUrl = string.IsNullOrWhiteSpace(baseUrl) ? takePath : $"{baseUrl.TrimEnd('/')}{takePath}";
                    string subject = $"[SmartCV] Thư mời Phỏng vấn Online — {jobTitle} ({companyName})";
                    string html = $@"
<div style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto;color:#0f172a;line-height:1.6;'>
  <h2 style='color:#1d4ed8;'>Thư mời tham gia Phỏng vấn Online Chính thức</h2>
  <p>Xin chào <strong>{System.Net.WebUtility.HtmlEncode(candidate.FullName)}</strong>,</p>
  <p>Doanh nghiệp <strong>{System.Net.WebUtility.HtmlEncode(companyName)}</strong> vừa phát hành Đề Phỏng vấn Online cho vị trí <strong>{System.Net.WebUtility.HtmlEncode(jobTitle)}</strong>:</p>
  <ul>
    <li><strong>Tên đề:</strong> {System.Net.WebUtility.HtmlEncode(draft.Title)}</li>
    <li><strong>Cấu trúc:</strong> {draft.Questions.Count} câu hỏi · Thời lượng {draft.TimeLimitMinutes} phút</li>
    <li><strong>Hạn hoàn thành:</strong> {draft.ExpiresAt?.AddHours(7):dd/MM/yyyy HH:mm}</li>
    <li><strong>Quy chế phòng thi:</strong> Toàn màn hình liên tục, tối đa {draft.MaxOutCount} lần rời màn hình (mỗi lần tối đa {draft.MaxOutSeconds}s).</li>
  </ul>
  <p style='margin:20px 0;'>
    <a href='{fullUrl}' style='display:inline-block;padding:12px 22px;background:#2563eb;color:#fff;text-decoration:none;border-radius:8px;font-weight:bold;'>Vào Phòng Phỏng vấn Online ngay</a>
  </p>
</div>";
                    await _emailService.SendEmailAsync(candidate.Email, subject, html);
                }
                catch (Exception mailEx)
                {
                    _logger.LogWarning(mailEx, "[EnterpriseAssessment] Gửi email thất bại cho Assessment #{Id}", draft.Id);
                }
            }

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Message = $"Đã phát hành Đề Phỏng vấn Online ({draft.Questions.Count} câu) và gửi thông báo tới ứng viên.",
                Payload = new
                {
                    success = true,
                    message = $"Đã phát hành Đề Phỏng vấn Online ({draft.Questions.Count} câu) và gửi thông báo tới ứng viên.",
                    takePath,
                    assessment = ProjectAssessmentDto(draft, includeSolutions: true)
                }
            };
        }

        public async Task<EnterpriseAssessmentActionResult> GetReportForEnterpriseAsync(int? companyId, bool isAdmin, int assessmentId, CancellationToken ct = default)
        {
            var assessment = await _db.EnterpriseAssessments
                .Include(a => a.Questions)
                .Include(a => a.Job)
                .FirstOrDefaultAsync(a => a.Id == assessmentId, ct);

            if (assessment == null)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 404, Message = "Không tìm thấy bài phỏng vấn Online." };

            if (!isAdmin && (!companyId.HasValue || assessment.CompanyID != companyId.Value))
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 403, Message = "Bạn không có quyền xem báo cáo bài phỏng vấn này." };

            // Nếu ứng viên tắt hẳn tab khi đang làm dở và đã hết giờ -> tự thu bản nháp & chấm điểm trước khi xuất báo cáo cho HR
            if (IsInProgressExpired(assessment))
            {
                await AutoFinalizeFromSavedDraftAsync(assessment, "time_up", ct);
            }

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Payload = new
                {
                    success = true,
                    assessment = ProjectAssessmentDto(assessment, includeSolutions: true)
                }
            };
        }

        private static bool IsInProgressExpired(EnterpriseAssessment a) =>
            a.Status == EnterpriseAssessment.StatusInProgress
            && a.StartedAt.HasValue
            && DateTime.UtcNow >= a.StartedAt.Value.AddMinutes(Math.Max(1, a.TimeLimitMinutes)).AddSeconds(15);

        /// <summary>
        /// Xử lý truy cập phòng thi của ứng viên (GET Take):
        /// 1. Nếu đề đang mở nhưng đã quá thời lượng -> tự thu bản nháp và chấm điểm ngay (`time_up`).
        /// 2. Nếu đề đang `in_progress` mà ứng viên tải lại trang (F5 / mở lại tab) -> ghi nhận +1 lần rời màn hình (-15đ toàn vẹn);
        ///    nếu chạm ngưỡng `MaxOutCount` thì tự khóa đề (`disqualified`) và chấm bản nháp ngay trên máy chủ.
        /// </summary>
        public async Task<(EnterpriseAssessment? Assessment, bool ReloadPenalized)> HandleCandidateAccessAndAutoFinalizeAsync(
            int assessmentId,
            int candidateUserId,
            bool isAdmin,
            bool countReloadViolation,
            CancellationToken ct = default)
        {
            var assessment = await LoadForCandidateAsync(assessmentId, candidateUserId, isAdmin, ct);
            if (assessment == null) return (null, false);

            if (IsInProgressExpired(assessment))
            {
                await AutoFinalizeFromSavedDraftAsync(assessment, "time_up", ct);
                return (assessment, false);
            }

            bool penalized = false;
            if (countReloadViolation && !isAdmin && assessment.Status == EnterpriseAssessment.StatusInProgress && assessment.StartedAt.HasValue)
            {
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var logs = ParseJsonList<JObject>(assessment.ProctoringLogJson);
                long lastReloadMs = logs
                    .Where(x => string.Equals(x["type"]?.ToString(), "page_reload", StringComparison.OrdinalIgnoreCase))
                    .Select(x => x["utcMs"]?.Value<long>() ?? 0L)
                    .DefaultIfEmpty(0L)
                    .Max();

                // Chống tính trùng nếu trình duyệt redirect hoặc gọi GET lặp trong vòng 3 giây
                double sinceStartSec = (DateTime.UtcNow - assessment.StartedAt.Value).TotalSeconds;
                if (sinceStartSec >= 3.0 && (nowMs - lastReloadMs) >= 3000)
                {
                    penalized = true;
                    assessment.OutOfFocusCount += 1;
                    assessment.IntegrityScore = Math.Clamp(assessment.IntegrityScore - 15, 0, 100);
                    assessment.IntegrityVerdict = ResolveIntegrityVerdict(assessment.IntegrityScore);

                    logs.Add(new JObject
                    {
                        ["at"] = DateTime.UtcNow.AddHours(7).ToString("HH:mm:ss"),
                        ["utcMs"] = nowMs,
                        ["type"] = "page_reload",
                        ["severity"] = "critical",
                        ["detail"] = $"Ứng viên tải lại trang (F5) hoặc mở lại tab khi bài thi đang diễn ra (Lần {assessment.OutOfFocusCount}/{assessment.MaxOutCount}).",
                        ["penalty"] = 15,
                        ["durationSec"] = 0
                    });
                    if (logs.Count > 120) logs = logs.TakeLast(120).ToList();
                    assessment.ProctoringLogJson = JsonConvert.SerializeObject(logs);
                    assessment.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(ct);

                    if (assessment.OutOfFocusCount >= assessment.MaxOutCount)
                    {
                        await AutoFinalizeFromSavedDraftAsync(assessment, "max_out_count", ct);
                    }
                }
            }

            return (assessment, penalized);
        }

        /// <summary>
        /// Lưu nháp đáp án tự động trong lúc ứng viên làm bài vào `CandidateAnswerJson` sẵn có (0 sửa cấu trúc CSDL)
        /// để khôi phục khi F5 và đảm bảo máy chủ luôn có bài làm thực tế khi tự thu bài.
        /// </summary>
        public async Task<EnterpriseAssessmentActionResult> SaveDraftAnswersAsync(
            int assessmentId,
            int candidateUserId,
            bool isAdmin,
            SaveEnterpriseDraftRequestDto? req,
            CancellationToken ct = default)
        {
            var assessment = await LoadForCandidateAsync(assessmentId, candidateUserId, isAdmin, ct);
            if (assessment == null)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 404, Message = "Không tìm thấy bài phỏng vấn." };

            if (assessment.Status != EnterpriseAssessment.StatusInProgress)
            {
                return new EnterpriseAssessmentActionResult
                {
                    Success = true,
                    Payload = new { success = false, alreadyClosed = true, status = assessment.Status }
                };
            }

            if (IsInProgressExpired(assessment))
            {
                await AutoFinalizeFromSavedDraftAsync(assessment, "time_up", ct);
                return new EnterpriseAssessmentActionResult
                {
                    Success = true,
                    Payload = new { success = false, alreadyClosed = true, expired = true, status = assessment.Status }
                };
            }

            var items = req?.Answers ?? new List<SubmitAssessmentAnswerItemDto>();
            if (items.Count == 0)
            {
                return new EnterpriseAssessmentActionResult
                {
                    Success = true,
                    Payload = new { success = true, saved = 0 }
                };
            }

            var ansMap = items.GroupBy(a => a.QuestionId).ToDictionary(g => g.Key, g => g.Last());
            int updated = 0;
            foreach (var q in assessment.Questions)
            {
                if (!ansMap.TryGetValue(q.Id, out var draftAns)) continue;
                q.CandidateAnswerJson = JsonConvert.SerializeObject(draftAns);
                updated++;
            }

            if (updated > 0)
            {
                assessment.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
            }

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Payload = new { success = true, saved = updated }
            };
        }

        /// <summary>
        /// Reset đề phỏng vấn Online về trạng thái mới phát hành (`sent`), xóa đáp án nháp và lịch sử vi phạm
        /// để phục vụ quay demo / bảo vệ hội đồng trên Localhost hoặc tài khoản Admin (giữ nguyên bộ câu hỏi).
        /// </summary>
        public async Task<(bool Ok, string? Error)> ResetAssessmentForDemoAsync(
            int assessmentId,
            int candidateUserId,
            bool isAdmin,
            CancellationToken ct = default)
        {
            var assessment = await LoadForCandidateAsync(assessmentId, candidateUserId, isAdmin, ct);
            if (assessment == null)
                return (false, "Không tìm thấy đề phỏng vấn Online.");

            assessment.Status = EnterpriseAssessment.StatusSent;
            assessment.StartedAt = null;
            assessment.SubmittedAt = null;
            assessment.SubmitReason = null;
            assessment.Round1Score = null;
            assessment.Round2Score = null;
            assessment.OverallScore = null;
            assessment.IntegrityScore = 100;
            assessment.IntegrityVerdict = "clean";
            assessment.OutOfFocusCount = 0;
            assessment.TotalOutSeconds = 0;
            assessment.ProctoringLogJson = null;
            assessment.ViolationSnapshotsJson = null;
            if (assessment.ExpiresAt.HasValue && assessment.ExpiresAt.Value < DateTime.UtcNow.AddDays(1))
                assessment.ExpiresAt = DateTime.UtcNow.AddDays(7);

            foreach (var q in assessment.Questions)
            {
                q.CandidateAnswerJson = null;
                q.AiScore = null;
                q.AiFeedback = null;
                q.GradedAt = null;
            }

            assessment.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return (true, null);
        }

        private async Task AutoFinalizeFromSavedDraftAsync(EnterpriseAssessment assessment, string reason, CancellationToken ct)
        {
            var savedAnswers = new List<SubmitAssessmentAnswerItemDto>();
            foreach (var q in assessment.Questions)
            {
                if (string.IsNullOrWhiteSpace(q.CandidateAnswerJson)) continue;
                try
                {
                    var parsed = JsonConvert.DeserializeObject<SubmitAssessmentAnswerItemDto>(q.CandidateAnswerJson);
                    if (parsed != null)
                    {
                        parsed.QuestionId = q.Id;
                        savedAnswers.Add(parsed);
                    }
                }
                catch { }
            }

            await GradeAndFinalizeCoreAsync(
                assessment,
                new SubmitEnterpriseAssessmentRequestDto
                {
                    SubmitReason = reason,
                    OutOfFocusCount = assessment.OutOfFocusCount,
                    TotalOutSeconds = assessment.TotalOutSeconds,
                    Answers = savedAnswers
                },
                ct);
        }

        public async Task<EnterpriseAssessment?> LoadForCandidateAsync(int assessmentId, int candidateUserId, bool isAdmin, CancellationToken ct = default)
        {
            var query = _db.EnterpriseAssessments
                .Include(a => a.Questions)
                .Include(a => a.Company)
                .Include(a => a.Job)
                .Where(a => a.Id == assessmentId);

            if (!isAdmin)
                query = query.Where(a => a.CandidateUserID == candidateUserId);

            return await query.FirstOrDefaultAsync(ct);
        }

        public async Task<(bool Ok, string? Error, EnterpriseAssessment? Assessment)> StartAttemptAsync(int assessmentId, int candidateUserId, bool isAdmin, CancellationToken ct = default)
        {
            var assessment = await LoadForCandidateAsync(assessmentId, candidateUserId, isAdmin, ct);
            if (assessment == null)
                return (false, "Không tìm thấy đề phỏng vấn Online dành cho tài khoản của bạn.", null);
            if (assessment.Status == EnterpriseAssessment.StatusDraft)
                return (false, "Đề phỏng vấn này vẫn đang ở trạng thái nháp và chưa được doanh nghiệp phát hành.", null);
            if (assessment.Status is EnterpriseAssessment.StatusSubmitted or EnterpriseAssessment.StatusDisqualified)
                return (true, null, assessment);
            if (assessment.ExpiresAt.HasValue && assessment.ExpiresAt.Value < DateTime.UtcNow)
                return (false, "Đề phỏng vấn Online này đã hết hạn làm bài.", null);

            if (!assessment.StartedAt.HasValue)
            {
                assessment.StartedAt = DateTime.UtcNow;
                assessment.Status = EnterpriseAssessment.StatusInProgress;
                assessment.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
            }

            return (true, null, assessment);
        }

        public async Task<EnterpriseAssessmentActionResult> RecordProctoringEventAsync(
            int assessmentId,
            int candidateUserId,
            bool isAdmin,
            ProctoringEventRequestDto evt,
            CancellationToken ct = default)
        {
            var assessment = await LoadForCandidateAsync(assessmentId, candidateUserId, isAdmin, ct);
            if (assessment == null)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 404, Message = "Không tìm thấy bài thi." };

            if (assessment.Status is EnterpriseAssessment.StatusSubmitted or EnterpriseAssessment.StatusDisqualified)
            {
                return new EnterpriseAssessmentActionResult
                {
                    Success = true,
                    Payload = new { success = true, alreadySubmitted = true, integrityScore = assessment.IntegrityScore }
                };
            }

            var logs = ParseJsonList<JObject>(assessment.ProctoringLogJson);
            int penalty = Math.Clamp(evt.Penalty, 0, 40);
            string evtType = (evt.Type ?? "warning").Trim().ToLowerInvariant();
            string safeDetail = string.IsNullOrWhiteSpace(evt.Detail) ? evtType : (evt.Detail.Length > 240 ? evt.Detail[..240] : evt.Detail);

            logs.Add(new JObject
            {
                ["at"] = DateTime.UtcNow.AddHours(7).ToString("HH:mm:ss"),
                ["type"] = evtType,
                ["severity"] = string.IsNullOrWhiteSpace(evt.Severity) ? "warning" : evt.Severity,
                ["detail"] = safeDetail,
                ["penalty"] = penalty,
                ["durationSec"] = Math.Max(0, evt.DurationSeconds)
            });
            if (logs.Count > 120) logs = logs.TakeLast(120).ToList();

            // Lưu tối đa 5 ảnh JPEG bằng chứng khoảnh khắc vi phạm (nén nhỏ < 85KB/ảnh)
            if (!string.IsNullOrWhiteSpace(evt.SnapshotDataUrl)
                && evt.SnapshotDataUrl.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase)
                && evt.SnapshotDataUrl.Length <= 85000)
            {
                var snaps = ParseJsonList<JObject>(assessment.ViolationSnapshotsJson);
                if (snaps.Count < 5)
                {
                    snaps.Add(new JObject
                    {
                        ["at"] = DateTime.UtcNow.AddHours(7).ToString("HH:mm:ss"),
                        ["type"] = evtType,
                        ["detail"] = safeDetail.Length > 140 ? safeDetail[..140] : safeDetail,
                        ["image"] = evt.SnapshotDataUrl,
                        ["dataUrl"] = evt.SnapshotDataUrl
                    });
                    assessment.ViolationSnapshotsJson = JsonConvert.SerializeObject(snaps);
                }
            }

            if (evt.OutCount > assessment.OutOfFocusCount)
                assessment.OutOfFocusCount = evt.OutCount;
            if (evt.DurationSeconds > 0 && evtType is "out_of_focus" or "exit_fullscreen" or "camera_lost")
                assessment.TotalOutSeconds += evt.DurationSeconds;

            assessment.IntegrityScore = Math.Clamp(assessment.IntegrityScore - penalty, 0, 100);
            assessment.IntegrityVerdict = ResolveIntegrityVerdict(assessment.IntegrityScore);
            assessment.ProctoringLogJson = JsonConvert.SerializeObject(logs);
            assessment.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            bool forceAutoSubmit = assessment.OutOfFocusCount >= assessment.MaxOutCount
                || (evtType is "out_of_focus" or "exit_fullscreen" or "camera_lost" && evt.DurationSeconds >= assessment.MaxOutSeconds);

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Payload = new
                {
                    success = true,
                    integrityScore = assessment.IntegrityScore,
                    integrityVerdict = assessment.IntegrityVerdict,
                    outOfFocusCount = assessment.OutOfFocusCount,
                    forceAutoSubmit
                }
            };
        }

        public async Task<EnterpriseAssessmentActionResult> SubmitAssessmentAsync(
            int assessmentId,
            int candidateUserId,
            bool isAdmin,
            SubmitEnterpriseAssessmentRequestDto req,
            CancellationToken ct = default)
        {
            var assessment = await LoadForCandidateAsync(assessmentId, candidateUserId, isAdmin, ct);
            if (assessment == null)
                return new EnterpriseAssessmentActionResult { Success = false, StatusCode = 404, Message = "Không tìm thấy đề phỏng vấn Online." };

            if (assessment.Status is EnterpriseAssessment.StatusSubmitted or EnterpriseAssessment.StatusDisqualified)
            {
                return new EnterpriseAssessmentActionResult
                {
                    Success = true,
                    Payload = new { success = true, alreadySubmitted = true, assessment = ProjectAssessmentDto(assessment, includeSolutions: false) }
                };
            }

            await GradeAndFinalizeCoreAsync(assessment, req ?? new SubmitEnterpriseAssessmentRequestDto(), ct);

            return new EnterpriseAssessmentActionResult
            {
                Success = true,
                Payload = new
                {
                    success = true,
                    assessment = ProjectAssessmentDto(assessment, includeSolutions: false)
                }
            };
        }

        private async Task GradeAndFinalizeCoreAsync(
            EnterpriseAssessment assessment,
            SubmitEnterpriseAssessmentRequestDto req,
            CancellationToken ct)
        {
            var ansMap = (req.Answers ?? new List<SubmitAssessmentAnswerItemDto>())
                .GroupBy(a => a.QuestionId)
                .ToDictionary(g => g.Key, g => g.Last());

            string targetRole = assessment.Job?.Title ?? assessment.Title;
            var r1Scores = new List<int>();
            var r2Scores = new List<int>();

            foreach (var q in assessment.Questions.OrderBy(x => x.RoundNumber).ThenBy(x => x.SortOrder).ThenBy(x => x.Id))
            {
                if (!ansMap.TryGetValue(q.Id, out var ans) && !string.IsNullOrWhiteSpace(q.CandidateAnswerJson))
                {
                    // Khôi phục từ bản nháp đã lưu trên máy chủ khi hệ thống tự thu bài
                    try { ans = JsonConvert.DeserializeObject<SubmitAssessmentAnswerItemDto>(q.CandidateAnswerJson); } catch { }
                }
                q.CandidateAnswerJson = ans != null ? JsonConvert.SerializeObject(ans) : null;

                if (q.RoundType == "quiz")
                {
                    var (score, fb) = GradeQuizQuestion(q, ans);
                    q.AiScore = score;
                    q.AiFeedback = fb;
                    q.GradedAt = DateTime.UtcNow;
                    r1Scores.Add(score);
                }
                else if (q.RoundType == "live_code")
                {
                    var (score, fb) = GradeLiveCodeMutationQuestion(q, ans);
                    q.AiScore = score;
                    q.AiFeedback = fb;
                    q.GradedAt = DateTime.UtcNow;
                    r1Scores.Add(score);
                }
                else
                {
                    var (score, fb) = await GradeSubjectiveQuestionAsync(targetRole, q, ans, ct);
                    q.AiScore = score;
                    q.AiFeedback = fb;
                    q.GradedAt = DateTime.UtcNow;
                    r2Scores.Add(score);
                }
            }

            assessment.Round1Score = r1Scores.Count > 0 ? (int)Math.Round(r1Scores.Average()) : null;
            assessment.Round2Score = r2Scores.Count > 0 ? (int)Math.Round(r2Scores.Average()) : null;

            if (assessment.Round1Score.HasValue && assessment.Round2Score.HasValue)
                assessment.OverallScore = (int)Math.Round(assessment.Round1Score.Value * 0.4 + assessment.Round2Score.Value * 0.6);
            else
                assessment.OverallScore = assessment.Round1Score ?? assessment.Round2Score ?? 0;

            if (req.OutOfFocusCount > assessment.OutOfFocusCount)
                assessment.OutOfFocusCount = req.OutOfFocusCount;
            if (req.TotalOutSeconds > assessment.TotalOutSeconds)
                assessment.TotalOutSeconds = req.TotalOutSeconds;

            string reason = string.IsNullOrWhiteSpace(req.SubmitReason) ? "candidate_submit" : req.SubmitReason.Trim();
            assessment.SubmitReason = reason.Length > 115 ? reason[..115] : reason;

            bool isCheatLock = reason is "max_out_count" or "max_out_duration" or "camera_lost";
            if (isCheatLock)
            {
                assessment.IntegrityScore = Math.Min(assessment.IntegrityScore, 35);
                assessment.Status = EnterpriseAssessment.StatusDisqualified;
            }
            else
            {
                assessment.Status = EnterpriseAssessment.StatusSubmitted;
            }

            assessment.IntegrityVerdict = ResolveIntegrityVerdict(assessment.IntegrityScore);
            assessment.SubmittedAt = DateTime.UtcNow;
            assessment.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            // Gửi thông báo lại cho Nhà tuyển dụng biết ứng viên đã nộp bài
            try
            {
                if (_hubContext != null && assessment.RecruiterUserID > 0)
                {
                    await NotificationController.CreateNotification(
                        _db,
                        _hubContext,
                        assessment.RecruiterUserID,
                        "Interview",
                        $"Ứng viên đã nộp bài PV Online ({assessment.OverallScore}/100)",
                        $"Đề \"{assessment.Title}\" vừa hoàn tất — Năng lực: {assessment.OverallScore}/100 · Toàn vẹn: {assessment.IntegrityScore}/100.",
                        assessment.JobID.HasValue ? $"/Jobs/Candidates/{assessment.JobID.Value}" : "/Jobs/Manage");
                }
            }
            catch { }
        }

        public static (int Score, string Feedback) GradeQuizQuestion(EnterpriseAssessmentQuestion q, SubmitAssessmentAnswerItemDto? ans)
        {
            if (ans?.SelectedOptionIndex == null)
                return (0, "Ứng viên bỏ trống câu trắc nghiệm này.");
            try
            {
                var p = JObject.Parse(q.PayloadJson ?? "{}");
                int correctIdx = (int?)p["correctOptionIndex"] ?? 0;
                string exp = p["explanation"]?.ToString() ?? string.Empty;
                if (ans.SelectedOptionIndex.Value == correctIdx)
                    return (100, string.IsNullOrWhiteSpace(exp) ? "Chính xác." : $"Chính xác. {exp}");
                return (0, string.IsNullOrWhiteSpace(exp) ? $"Chưa đúng (đáp án đúng là lựa chọn #{correctIdx + 1})." : $"Chưa đúng. {exp}");
            }
            catch
            {
                return (0, "Không đọc được đáp án chuẩn của câu trắc nghiệm.");
            }
        }

        /// <summary>
        /// Chấm tất định 100% câu Live Code Đột biến từ GitHub ứng viên:
        /// - 50đ: chọn đúng dòng lỗi (`bugLine`).
        /// - 30đ: chọn đúng hậu quả / nguyên nhân (`correctOptionIndex`).
        /// - 20đ: viết dòng vá khớp mã gốc tại commit SHA (`originalLine`).
        /// </summary>
        public static (int Score, string Feedback) GradeLiveCodeMutationQuestion(EnterpriseAssessmentQuestion q, SubmitAssessmentAnswerItemDto? ans)
        {
            if (ans == null || (ans.SelectedBugLine == null && ans.SelectedOptionIndex == null && string.IsNullOrWhiteSpace(ans.FixedCodeLine)))
                return (0, "Ứng viên chưa hoàn thành câu Live Code săn lỗi này.");
            try
            {
                var p = JObject.Parse(q.PayloadJson ?? "{}");
                int bugLine = (int?)p["bugLine"] ?? 1;
                int correctOpt = (int?)p["correctOptionIndex"] ?? 0;
                string origLine = (p["originalLine"]?.ToString() ?? string.Empty).Trim();
                string mutatedLine = (p["mutatedLine"]?.ToString() ?? string.Empty).Trim();
                string exp = p["explanation"]?.ToString() ?? string.Empty;

                int score = 0;
                var notes = new List<string>();

                if (ans.SelectedBugLine.HasValue && ans.SelectedBugLine.Value == bugLine)
                {
                    score += 50;
                    notes.Add($"Chọn đúng dòng lỗi (#{bugLine}) (+50đ).");
                }
                else
                {
                    notes.Add($"Chọn sai dòng lỗi (chọn dòng {ans.SelectedBugLine?.ToString() ?? "chưa chọn"}, thực tế là dòng #{bugLine}).");
                }

                if (ans.SelectedOptionIndex.HasValue && ans.SelectedOptionIndex.Value == correctOpt)
                {
                    score += 30;
                    notes.Add("Xác định đúng hậu quả/nguyên nhân (+30đ).");
                }
                else
                {
                    notes.Add("Chưa chọn đúng nguyên nhân/hậu quả lỗi.");
                }

                string userFix = Regex.Replace((ans.FixedCodeLine ?? string.Empty).Trim(), @"\s+", " ");
                string normOrig = Regex.Replace(origLine, @"\s+", " ");
                string normMut = Regex.Replace(mutatedLine, @"\s+", " ");
                if (!string.IsNullOrWhiteSpace(userFix) && !userFix.Equals(normMut, StringComparison.OrdinalIgnoreCase))
                {
                    bool exactMatch = userFix.Equals(normOrig, StringComparison.OrdinalIgnoreCase);
                    bool tokenMatch = !string.IsNullOrEmpty(normOrig) && ComputeTokenOverlap(userFix, normOrig) >= 0.72;
                    if (exactMatch || tokenMatch)
                    {
                        score += 20;
                        notes.Add("Viết bản vá khớp mã gốc tại commit SHA (+20đ).");
                    }
                    else
                    {
                        notes.Add("Bản vá đề xuất chưa khớp hoàn toàn với dòng gốc.");
                    }
                }

                if (!string.IsNullOrWhiteSpace(exp)) notes.Add(exp);
                return (Math.Clamp(score, 0, 100), string.Join(" ", notes));
            }
            catch
            {
                return (0, "Lỗi đọc dữ liệu câu Live Code.");
            }
        }

        private async Task<(int Score, string Feedback)> GradeSubjectiveQuestionAsync(
            string targetRole,
            EnterpriseAssessmentQuestion q,
            SubmitAssessmentAnswerItemDto? ans,
            CancellationToken ct)
        {
            string textAns = (ans?.TextAnswer ?? string.Empty).Trim();
            if (textAns.Length < 10)
                return (0, "Ứng viên bỏ trống hoặc trả lời quá ngắn (< 10 ký tự).");

            string? codeCtx = null;
            if (!string.IsNullOrWhiteSpace(q.PayloadJson))
            {
                try
                {
                    var jo = JObject.Parse(q.PayloadJson);
                    string fp = jo["filePath"]?.ToString() ?? "";
                    string lr = jo["lineRange"]?.ToString() ?? "";
                    string snip = jo["codeSnippet"]?.ToString() ?? "";
                    string insight = jo["expectedInsight"]?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(snip) || !string.IsNullOrWhiteSpace(insight))
                    {
                        codeCtx = $"File: {fp} ({lr})\nÝ HR cần kiểm chứng: {insight}\nMã nguồn:\n{snip}";
                    }
                }
                catch { }
            }

            try
            {
                string prompt = StarEvaluationCalibrator.BuildStarEvaluationPrompt(
                    targetRole,
                    $"Phỏng vấn Online chính thức vị trí {targetRole}",
                    q.QuestionText,
                    textAns,
                    codeEvidenceContext: codeCtx);

                var res = await _aiService.GenerateContentWithMetadataAsync(
                    prompt: prompt,
                    isPro: true,
                    systemInstruction: "Bạn là Giám khảo Phỏng vấn Kỹ thuật Cấp cao. Chỉ trả về đúng 1 JSON hợp lệ theo schema STAR.",
                    temperature: 0.2,
                    responseJson: true);

                if (!res.IsError && !string.IsNullOrWhiteSpace(res.Content))
                {
                    var jo = LlmJsonRepairHelper.ParseOrRepairJsonObject(res.Content);
                    int s = (int?)jo["situationScore"] ?? 10;
                    int t = (int?)jo["taskScore"] ?? 10;
                    int a = (int?)jo["actionScore"] ?? 20;
                    int r = (int?)jo["resultScore"] ?? 10;
                    string fb = jo["generalFeedback"]?.ToString() ?? "Đã chấm tự luận theo khung STAR.";

                    var cal = StarEvaluationCalibrator.Calibrate(
                        q.QuestionText, textAns, s, t, a, r, fb);
                    return (Math.Clamp(cal.Total, 0, 100), cal.Feedback);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[EnterpriseAssessment] Lỗi gọi AI chấm câu #{QId}, dùng fallback hiệu chuẩn", q.Id);
            }

            // Fallback an toàn vẫn đi qua Calibrator chống chấm ảo cho câu trả lời rỗng/né tránh
            int wc = textAns.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
            int rawEst = Math.Clamp(32 + Math.Min(42, wc / 2), 20, 74);
            var fbCal = StarEvaluationCalibrator.Calibrate(
                q.QuestionText,
                textAns,
                (int)Math.Round(rawEst * 0.2),
                (int)Math.Round(rawEst * 0.2),
                (int)Math.Round(rawEst * 0.4),
                (int)Math.Round(rawEst * 0.2),
                "AI tạm bận nên áp dụng ước lượng định lượng có hiệu chuẩn — NTD có thể đọc trực tiếp bài làm chi tiết.");
            return (Math.Clamp(fbCal.Total, 0, 100), fbCal.Feedback);
        }

        private static double ComputeTokenOverlap(string a, string b)
        {
            var ta = Regex.Matches(a.ToLowerInvariant(), @"[a-z0-9_]+|&&|\|\||==|!=|<=|>=|[+\-*/]").Select(m => m.Value).ToHashSet();
            var tb = Regex.Matches(b.ToLowerInvariant(), @"[a-z0-9_]+|&&|\|\||==|!=|<=|>=|[+\-*/]").Select(m => m.Value).ToHashSet();
            if (tb.Count == 0) return 0;
            return ta.Intersect(tb).Count() / (double)tb.Count;
        }

        private static string GetRoundTypeLabel(string rt) => rt switch
        {
            "quiz" => "Trắc nghiệm",
            "live_code" => "Live Code & Săn lỗi",
            "case_study" => "Tình huống thực tế",
            _ => "Tự luận 1-1"
        };

        private static List<T> ParseJsonList<T>(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new List<T>();
            try { return JsonConvert.DeserializeObject<List<T>>(raw) ?? new List<T>(); }
            catch { return new List<T>(); }
        }

        public static object ProjectAssessmentDto(EnterpriseAssessment a, bool includeSolutions)
        {
            var orderedQs = a.Questions
                .OrderBy(q => q.RoundNumber)
                .ThenBy(q => q.RoundType == "quiz" ? 1 : (q.RoundType == "live_code" ? 2 : (q.RoundType == "case_study" ? 3 : 4)))
                .ThenBy(q => q.SortOrder)
                .ThenBy(q => q.Id)
                .ToList();

            var projectedQs = orderedQs.Select(q =>
            {
                JObject? payloadObj = null;
                if (!string.IsNullOrWhiteSpace(q.PayloadJson))
                {
                    try { payloadObj = JObject.Parse(q.PayloadJson); } catch { }
                }
                if (!includeSolutions && payloadObj != null)
                {
                    // Ẩn tuyệt đối đáp án chuẩn khi trả đề cho ứng viên đang làm bài
                    payloadObj.Remove("bugLine");
                    payloadObj.Remove("absoluteBugLine");
                    payloadObj.Remove("originalLine");
                    payloadObj.Remove("correctOptionIndex");
                    payloadObj.Remove("explanation");
                    payloadObj.Remove("expectedInsight");
                }

                object? candAns = null;
                if (!string.IsNullOrWhiteSpace(q.CandidateAnswerJson))
                {
                    try { candAns = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(q.CandidateAnswerJson); } catch { }
                }
                object? safePayload = null;
                if (payloadObj != null)
                {
                    try { safePayload = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(payloadObj.ToString(Formatting.None)); } catch { }
                }

                return new
                {
                    id = q.Id,
                    sourceType = q.SourceType,
                    roundType = q.RoundType,
                    roundTypeLabel = GetRoundTypeLabel(q.RoundType),
                    roundNumber = (int)q.RoundNumber,
                    sortOrder = q.SortOrder,
                    topic = q.Topic ?? string.Empty,
                    questionText = q.QuestionText,
                    payload = safePayload,
                    candidateAnswer = candAns,
                    aiScore = q.AiScore,
                    aiFeedback = q.AiFeedback
                };
            }).ToList();

            object? logsObj = null;
            if (!string.IsNullOrWhiteSpace(a.ProctoringLogJson))
            {
                try { logsObj = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(a.ProctoringLogJson); } catch { }
            }
            object? snapsObj = null;
            if (includeSolutions && !string.IsNullOrWhiteSpace(a.ViolationSnapshotsJson))
            {
                try { snapsObj = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(a.ViolationSnapshotsJson); } catch { }
            }

            return new
            {
                id = a.Id,
                companyId = a.CompanyID,
                applicationId = a.ApplicationID,
                candidateUserId = a.CandidateUserID,
                jobId = a.JobID,
                title = a.Title,
                status = a.Status,
                timeLimitMinutes = a.TimeLimitMinutes,
                maxOutCount = (int)a.MaxOutCount,
                maxOutSeconds = a.MaxOutSeconds,
                sentAt = a.SentAt?.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                startedAt = a.StartedAt?.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                submittedAt = a.SubmittedAt?.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                expiresAt = a.ExpiresAt?.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                submitReason = a.SubmitReason,
                round1Count = orderedQs.Count(q => q.RoundNumber == 1),
                round2Count = orderedQs.Count(q => q.RoundNumber == 2),
                totalQuestions = orderedQs.Count,
                round1Score = a.Round1Score,
                round2Score = a.Round2Score,
                overallScore = a.OverallScore,
                integrityScore = a.IntegrityScore,
                integrityVerdict = a.IntegrityVerdict,
                outOfFocusCount = a.OutOfFocusCount,
                totalOutSeconds = a.TotalOutSeconds,
                proctoringLogs = logsObj,
                violationSnapshots = snapsObj,
                questions = projectedQs
            };
        }
    }
}
