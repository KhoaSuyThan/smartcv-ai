using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DoAnCS.Services
{
    public interface IInterviewScheduleService
    {
        ExternalChannelStatusDto GetExternalChannelStatus();
        Task SyncRecruiterSchedulesAsync(int userId);
        Task<InterviewScheduleOverviewDto> GetOverviewAsync(int userId);
        Task<KanbanOperationResult<List<InterviewEventDto>>> GetByTrackerAsync(int userId, int trackerId);
        Task<KanbanOperationResult<InterviewEventDto>> CreateEventAsync(int userId, CreateInterviewEventRequestDto request);
        Task<KanbanOperationResult<InterviewEventDto>> UpdateEventAsync(int userId, int eventId, UpdateInterviewEventRequestDto request);
        Task<KanbanOperationResult<InterviewEventDto>> ToggleReminderAsync(int userId, int eventId, ToggleReminderRequestDto request);
        Task<KanbanOperationResult<bool>> DeleteEventAsync(int userId, int eventId);
        Task<KanbanOperationResult<(string FileName, string Content)>> BuildIcsContentAsync(int userId, int eventId);
        Task<KanbanOperationResult<List<RecruitmentNoteDto>>> GetNotesAsync(int userId, int? trackerId);
        Task<KanbanOperationResult<RecruitmentNoteDto>> CreateNoteAsync(int userId, CreateRecruitmentNoteRequestDto request);
        Task<KanbanOperationResult<RecruitmentNoteDto>> UpdateNoteAsync(int userId, int noteId, UpdateRecruitmentNoteRequestDto request);
        Task<KanbanOperationResult<bool>> DeleteNoteAsync(int userId, int noteId);
    }

    /// <summary>
    /// Quản lý Lịch phỏng vấn theo múi giờ, nhắc hẹn kiểm soát consent, xuất .ics và Ghi chú tuyển dụng riêng tư (SMARTCV-21).
    /// </summary>
    public class InterviewScheduleService : IInterviewScheduleService
    {
        private readonly AppDbContext _context;
        private readonly IApplicationKanbanService _kanbanService;
        private readonly IConfiguration _configuration;

        private static readonly HashSet<string> ValidLocationTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "Online", "Offline", "Phone"
        };

        private static readonly HashSet<string> ValidEventStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "Scheduled", "Completed", "Cancelled"
        };

        private static readonly HashSet<string> ValidNoteCategories = new(StringComparer.OrdinalIgnoreCase)
        {
            "General", "Preparation", "Questions", "Feedback", "Salary"
        };

        private static readonly HashSet<int> ValidReminderMinutes = new() { 15, 30, 60, 1440 };

        private static readonly Dictionary<string, string> IanaToWindowsFallback = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Asia/Ho_Chi_Minh"] = "SE Asia Standard Time",
            ["Asia/Bangkok"] = "SE Asia Standard Time",
            ["Asia/Singapore"] = "Singapore Standard Time",
            ["Asia/Tokyo"] = "Tokyo Standard Time",
            ["Asia/Seoul"] = "Korea Standard Time",
            ["UTC"] = "UTC",
            ["Europe/London"] = "GMT Standard Time",
            ["America/New_York"] = "Eastern Standard Time",
            ["America/Los_Angeles"] = "Pacific Standard Time",
            ["Australia/Sydney"] = "AUS Eastern Standard Time"
        };

        public InterviewScheduleService(
            AppDbContext context,
            IApplicationKanbanService kanbanService,
            IConfiguration configuration)
        {
            _context = context;
            _kanbanService = kanbanService;
            _configuration = configuration;
        }

        public static bool IsExternalEmailConfigured(IConfiguration configuration)
        {
            var section = configuration.GetSection("EmailSettings");
            var smtp = section["SmtpServer"]?.Trim();
            var sender = section["SenderEmail"]?.Trim();
            var pass = section["SenderPassword"]?.Trim();

            if (string.IsNullOrWhiteSpace(smtp) || string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(pass))
            {
                return false;
            }

            string[] placeholders = { "your-", "example", "changeme", "placeholder" };
            return !placeholders.Any(p =>
                sender.Contains(p, StringComparison.OrdinalIgnoreCase) ||
                pass.Contains(p, StringComparison.OrdinalIgnoreCase));
        }

        public static bool TryResolveTimeZone(string? timeZoneId, out string normalizedId, out TimeZoneInfo tzInfo)
        {
            var candidate = string.IsNullOrWhiteSpace(timeZoneId) ? "Asia/Ho_Chi_Minh" : timeZoneId.Trim();
            normalizedId = candidate;

            if (TimeZoneInfo.TryFindSystemTimeZoneById(candidate, out var directTz) && directTz != null)
            {
                tzInfo = directTz;
                return true;
            }

            if (IanaToWindowsFallback.TryGetValue(candidate, out var winId) &&
                TimeZoneInfo.TryFindSystemTimeZoneById(winId, out var winTz) && winTz != null)
            {
                tzInfo = winTz;
                return true;
            }

            tzInfo = TimeZoneInfo.Utc;
            return false;
        }

        public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
        {
            return TryResolveTimeZone(timeZoneId, out _, out var tz) ? tz : TimeZoneInfo.Utc;
        }

        public static string NormalizeLocationType(string? locationType)
        {
            if (string.IsNullOrWhiteSpace(locationType)) return "Online";
            return ValidLocationTypes.FirstOrDefault(v => v.Equals(locationType.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Online";
        }

        public ExternalChannelStatusDto GetExternalChannelStatus()
        {
            bool emailConfigured = IsExternalEmailConfigured(_configuration);
            var channels = new List<string> { "None" };
            if (emailConfigured) channels.Add("Email");

            return new ExternalChannelStatusDto
            {
                EmailConfigured = emailConfigured,
                AllowedChannels = channels,
                Notice = emailConfigured
                    ? "Kênh Email SMTP sẵn sàng. Hệ thống chỉ gửi email nhắc hẹn khi bạn bật tùy chọn đồng ý (consent)."
                    : "Hệ thống chưa cấu hình Email SMTP hợp lệ; hiện chỉ bật nhắc hẹn trong ứng dụng."
            };
        }

        public async Task SyncRecruiterSchedulesAsync(int userId)
        {
            await _kanbanService.SyncUserTrackersAsync(userId);

            var trackersWithSchedule = await _context.ApplicationTrackers
                .Include(t => t.Job)
                .Include(t => t.Application)
                    .ThenInclude(a => a!.InterviewSchedule)
                .Where(t => t.UserID == userId && t.Application != null && t.Application.InterviewSchedule != null)
                .ToListAsync();

            if (!trackersWithSchedule.Any()) return;

            var existingByScheduleId = await _context.CandidateInterviewEvents
                .Where(e => e.UserID == userId && e.SourceScheduleID != null)
                .ToDictionaryAsync(e => e.SourceScheduleID!.Value, e => e);

            var vnTimeZone = ResolveTimeZone("Asia/Ho_Chi_Minh");
            bool hasChanges = false;

            foreach (var tracker in trackersWithSchedule)
            {
                var schedule = tracker.Application!.InterviewSchedule!;
                var localUnspecified = DateTime.SpecifyKind(schedule.InterviewTime, DateTimeKind.Unspecified);
                var scheduledUtc = TimeZoneInfo.ConvertTimeToUtc(localUnspecified, vnTimeZone);
                var locationType = NormalizeLocationType(schedule.LocationType);

                if (!existingByScheduleId.TryGetValue(schedule.ScheduleID, out var existing))
                {
                    var jobTitle = tracker.Job?.Title ?? "Phỏng vấn tuyển dụng";
                    var newEv = new CandidateInterviewEvent
                    {
                        UserID = userId,
                        TrackerID = tracker.TrackerID,
                        SourceScheduleID = schedule.ScheduleID,
                        SourceType = "Recruiter",
                        Title = $"Phỏng vấn từ NTD - {jobTitle}",
                        RoundNumber = 1,
                        ScheduledAtUtc = scheduledUtc,
                        DurationMinutes = 60,
                        TimeZoneId = "Asia/Ho_Chi_Minh",
                        LocationType = locationType,
                        Location = schedule.Location,
                        PreparationNotes = schedule.Notes,
                        Status = scheduledUtc < DateTime.UtcNow.AddHours(-2) ? "Completed" : "Scheduled",
                        ReminderEnabled = true,
                        ReminderMinutesBefore = 60,
                        ExternalReminderChannel = "None",
                        ExternalReminderConsent = false,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _context.CandidateInterviewEvents.Add(newEv);
                    existingByScheduleId[schedule.ScheduleID] = newEv;
                    hasChanges = true;
                }
                else
                {
                    // Cập nhật lại nếu nhà tuyển dụng đổi giờ/địa điểm
                    bool scheduleChanged = Math.Abs((existing.ScheduledAtUtc - scheduledUtc).TotalMinutes) >= 1
                        || !string.Equals(existing.Location, schedule.Location, StringComparison.Ordinal)
                        || !string.Equals(existing.LocationType, locationType, StringComparison.OrdinalIgnoreCase);

                    if (scheduleChanged)
                    {
                        existing.ScheduledAtUtc = scheduledUtc;
                        existing.LocationType = locationType;
                        existing.Location = schedule.Location;
                        existing.ReminderSentAtUtc = null;
                        existing.ExternalReminderSentAtUtc = null;
                        existing.UpdatedAt = DateTime.UtcNow;
                        hasChanges = true;
                    }
                }
            }

            if (hasChanges)
            {
                await _context.SaveChangesAsync();
            }
        }

        public async Task<InterviewScheduleOverviewDto> GetOverviewAsync(int userId)
        {
            await SyncRecruiterSchedulesAsync(userId);

            var events = await _context.CandidateInterviewEvents
                .AsNoTracking()
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Job)
                        .ThenInclude(j => j.Company)
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Resume)
                .Where(e => e.UserID == userId)
                .OrderBy(e => e.ScheduledAtUtc)
                .ToListAsync();

            var trackers = await _context.ApplicationTrackers
                .AsNoTracking()
                .Include(t => t.Job)
                    .ThenInclude(j => j.Company)
                .Include(t => t.Resume)
                .Where(t => t.UserID == userId)
                .OrderByDescending(t => t.UpdatedAt)
                .ToListAsync();

            var noteCountByEvent = await _context.RecruitmentNotes
                .AsNoTracking()
                .Where(n => n.UserID == userId && n.EventID != null)
                .GroupBy(n => n.EventID!.Value)
                .Select(g => new { EventId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EventId, x => x.Count);

            var practiceSessions = await _context.InterviewSessions
                .AsNoTracking()
                .Where(s => s.UserID == userId && s.JobID != null && s.InterviewType != 2)
                .Select(s => new { JobId = s.JobID!.Value, s.ResumeID })
                .ToListAsync();

            var eventDtos = events.Select(e =>
            {
                var jobId = e.Tracker?.JobID ?? 0;
                var resumeId = e.Tracker?.ResumeID;
                int practiceCount = jobId > 0
                    ? practiceSessions.Count(s => s.JobId == jobId && (!resumeId.HasValue || s.ResumeID == resumeId.Value))
                    : 0;
                int noteCount = noteCountByEvent.TryGetValue(e.EventID, out var cnt) ? cnt : 0;
                return MapToEventDto(e, practiceCount, noteCount);
            }).ToList();

            var trackerOptions = trackers.Select(t =>
            {
                int practiceCount = practiceSessions.Count(s => s.JobId == t.JobID && (!t.ResumeID.HasValue || s.ResumeID == t.ResumeID.Value));
                return new InterviewTrackerOptionDto
                {
                    TrackerId = t.TrackerID,
                    JobId = t.JobID,
                    JobTitle = t.Job?.Title ?? $"Tin tuyển dụng #{t.JobID}",
                    CompanyName = t.Job?.Company?.Name ?? "Doanh nghiệp",
                    ResumeId = t.ResumeID,
                    ResumeTitle = t.Resume?.Title,
                    KanbanStatus = t.KanbanStatus,
                    PracticeUrl = BuildPracticeUrl(t.JobID, t.ResumeID),
                    PracticeSessionCount = practiceCount
                };
            }).ToList();

            return new InterviewScheduleOverviewDto
            {
                Success = true,
                Events = eventDtos,
                Trackers = trackerOptions,
                ChannelStatus = GetExternalChannelStatus()
            };
        }

        public async Task<KanbanOperationResult<List<InterviewEventDto>>> GetByTrackerAsync(int userId, int trackerId)
        {
            await SyncRecruiterSchedulesAsync(userId);

            var tracker = await _context.ApplicationTrackers
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.TrackerID == trackerId);

            if (tracker == null)
                return KanbanOperationResult<List<InterviewEventDto>>.Fail(404, "Không tìm thấy thẻ theo dõi ứng tuyển.");

            if (tracker.UserID != userId)
                return KanbanOperationResult<List<InterviewEventDto>>.Fail(403, "Bạn không có quyền xem lịch phỏng vấn của người khác.");

            var events = await _context.CandidateInterviewEvents
                .AsNoTracking()
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Job)
                        .ThenInclude(j => j.Company)
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Resume)
                .Where(e => e.UserID == userId && e.TrackerID == trackerId)
                .OrderBy(e => e.RoundNumber)
                .ThenBy(e => e.ScheduledAtUtc)
                .ToListAsync();

            var noteCountByEvent = await _context.RecruitmentNotes
                .AsNoTracking()
                .Where(n => n.UserID == userId && n.TrackerID == trackerId && n.EventID != null)
                .GroupBy(n => n.EventID!.Value)
                .Select(g => new { EventId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EventId, x => x.Count);

            var practiceCount = await _context.InterviewSessions
                .AsNoTracking()
                .CountAsync(s => s.UserID == userId && s.JobID == tracker.JobID && s.InterviewType != 2 &&
                                 (!tracker.ResumeID.HasValue || s.ResumeID == tracker.ResumeID.Value));

            var dtos = events.Select(e =>
            {
                int noteCount = noteCountByEvent.TryGetValue(e.EventID, out var cnt) ? cnt : 0;
                return MapToEventDto(e, practiceCount, noteCount);
            }).ToList();

            return KanbanOperationResult<List<InterviewEventDto>>.Ok(dtos);
        }

        public async Task<KanbanOperationResult<InterviewEventDto>> CreateEventAsync(int userId, CreateInterviewEventRequestDto request)
        {
            ApplicationTracker? tracker = null;
            if (request.TrackerId.HasValue && request.TrackerId.Value > 0)
            {
                tracker = await _context.ApplicationTrackers
                    .Include(t => t.Job)
                        .ThenInclude(j => j.Company)
                    .Include(t => t.Resume)
                    .FirstOrDefaultAsync(t => t.TrackerID == request.TrackerId.Value);

                if (tracker == null)
                    return KanbanOperationResult<InterviewEventDto>.Fail(404, "Không tìm thấy thẻ ứng tuyển để gắn lịch phỏng vấn.");

                if (tracker.UserID != userId)
                    return KanbanOperationResult<InterviewEventDto>.Fail(403, "Bạn không có quyền tạo lịch phỏng vấn cho thẻ của người khác.");
            }
            else
            {
                if (string.IsNullOrWhiteSpace(request.CustomJobTitle) || string.IsNullOrWhiteSpace(request.CustomCompanyName))
                    return KanbanOperationResult<InterviewEventDto>.Fail(400, "Vui lòng chọn hoặc nhập đầy đủ Vị trí ứng tuyển và Tên doanh nghiệp.");
            }

            if (string.IsNullOrWhiteSpace(request.ContactPhone))
                return KanbanOperationResult<InterviewEventDto>.Fail(400, "Vui lòng nhập số điện thoại liên hệ.");

            string normalizedPhone = request.ContactPhone.Trim();
            int digitCount = normalizedPhone.Count(char.IsDigit);
            if (digitCount < 8 || digitCount > 15 || !System.Text.RegularExpressions.Regex.IsMatch(normalizedPhone, @"^[0-9+\-\s().]{8,30}$"))
                return KanbanOperationResult<InterviewEventDto>.Fail(400, "Số điện thoại liên hệ không hợp lệ (cần 8–15 chữ số).");

            if (!TryResolveTimeZone(request.TimeZoneId, out var normalizedTzId, out var tzInfo))
                return KanbanOperationResult<InterviewEventDto>.Fail(400, "Múi giờ được chọn không hợp lệ.");

            if (!TryParseLocalDateTime(request.LocalDateTime, out var localDt))
                return KanbanOperationResult<InterviewEventDto>.Fail(400, "Định dạng ngày giờ phỏng vấn không hợp lệ.");

            var externalValidation = ValidateExternalChannel(request.ExternalReminderChannel, request.ExternalReminderConsent);
            if (!externalValidation.IsValid)
                return KanbanOperationResult<InterviewEventDto>.Fail(400, externalValidation.ErrorMessage);

            var utcTime = ConvertLocalToUtcSafe(localDt, tzInfo);
            var reminderMinutes = Math.Clamp(request.ReminderMinutesBefore > 0 ? request.ReminderMinutesBefore : 1440, 5, 43200);

            var entity = new CandidateInterviewEvent
            {
                UserID = userId,
                TrackerID = tracker?.TrackerID,
                CustomJobTitle = string.IsNullOrWhiteSpace(request.CustomJobTitle) ? tracker?.Job?.Title : request.CustomJobTitle.Trim(),
                CustomCompanyName = string.IsNullOrWhiteSpace(request.CustomCompanyName) ? tracker?.Job?.Company?.Name : request.CustomCompanyName.Trim(),
                SourceType = "Personal",
                Title = request.Title.Trim(),
                RoundNumber = Math.Clamp(request.RoundNumber, 1, 20),
                ScheduledAtUtc = utcTime,
                DurationMinutes = Math.Clamp(request.DurationMinutes, 15, 480),
                TimeZoneId = normalizedTzId,
                LocationType = NormalizeLocationType(request.LocationType),
                Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim(),
                ContactPhone = request.ContactPhone.Trim(),
                InterviewerName = string.IsNullOrWhiteSpace(request.InterviewerName) ? null : request.InterviewerName.Trim(),
                PreparationNotes = string.IsNullOrWhiteSpace(request.PreparationNotes) ? null : request.PreparationNotes.Trim(),
                Status = "Scheduled",
                ReminderEnabled = request.ReminderEnabled,
                ReminderMinutesBefore = reminderMinutes,
                ExternalReminderChannel = externalValidation.Channel,
                ExternalReminderConsent = externalValidation.Consent,
                ExternalConsentAtUtc = externalValidation.Consent ? DateTime.UtcNow : null,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.CandidateInterviewEvents.Add(entity);
            await _context.SaveChangesAsync();

            entity.Tracker = tracker;
            var practiceCount = tracker != null ? await CountPracticeSessionsAsync(userId, tracker.JobID, tracker.ResumeID) : 0;
            return KanbanOperationResult<InterviewEventDto>.Ok(MapToEventDto(entity, practiceCount, 0), "Đã thêm lịch phỏng vấn mới.");
        }

        public async Task<KanbanOperationResult<InterviewEventDto>> UpdateEventAsync(int userId, int eventId, UpdateInterviewEventRequestDto request)
        {
            var entity = await _context.CandidateInterviewEvents
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Job)
                        .ThenInclude(j => j.Company)
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Resume)
                .FirstOrDefaultAsync(e => e.EventID == eventId);

            if (entity == null)
                return KanbanOperationResult<InterviewEventDto>.Fail(404, "Không tìm thấy lịch phỏng vấn.");

            if (entity.UserID != userId)
                return KanbanOperationResult<InterviewEventDto>.Fail(403, "Bạn không có quyền chỉnh sửa lịch phỏng vấn của người khác.");

            var externalValidation = ValidateExternalChannel(request.ExternalReminderChannel, request.ExternalReminderConsent);
            if (!externalValidation.IsValid)
                return KanbanOperationResult<InterviewEventDto>.Fail(400, externalValidation.ErrorMessage);

            bool scheduleTimingChanged = false;
            var targetTzId = entity.TimeZoneId;
            TimeZoneInfo targetTz = ResolveTimeZone(targetTzId);

            if (!string.IsNullOrWhiteSpace(request.TimeZoneId))
            {
                if (!TryResolveTimeZone(request.TimeZoneId, out var normalizedTzId, out var resolvedTz))
                    return KanbanOperationResult<InterviewEventDto>.Fail(400, "Múi giờ được chọn không hợp lệ.");

                targetTzId = normalizedTzId;
                targetTz = resolvedTz;
            }

            if (entity.SourceType == "Personal")
            {
                if (request.CustomJobTitle != null && !string.IsNullOrWhiteSpace(request.CustomJobTitle))
                    entity.CustomJobTitle = request.CustomJobTitle.Trim();

                if (request.CustomCompanyName != null && !string.IsNullOrWhiteSpace(request.CustomCompanyName))
                    entity.CustomCompanyName = request.CustomCompanyName.Trim();

                if (!string.IsNullOrWhiteSpace(request.Title))
                    entity.Title = request.Title.Trim();

                if (request.RoundNumber.HasValue)
                    entity.RoundNumber = Math.Clamp(request.RoundNumber.Value, 1, 20);

                if (!string.IsNullOrWhiteSpace(request.LocationType))
                    entity.LocationType = NormalizeLocationType(request.LocationType);

                if (request.Location != null)
                    entity.Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim();

                if (request.ContactPhone != null)
                {
                    if (string.IsNullOrWhiteSpace(request.ContactPhone))
                        return KanbanOperationResult<InterviewEventDto>.Fail(400, "Số điện thoại liên hệ không được để trống.");
                    string normPhone = request.ContactPhone.Trim();
                    int dCount = normPhone.Count(char.IsDigit);
                    if (dCount < 8 || dCount > 15 || !System.Text.RegularExpressions.Regex.IsMatch(normPhone, @"^[0-9+\-\s().]{8,30}$"))
                        return KanbanOperationResult<InterviewEventDto>.Fail(400, "Số điện thoại liên hệ không hợp lệ (cần 8–15 chữ số).");
                    entity.ContactPhone = normPhone;
                }

                if (!string.IsNullOrWhiteSpace(request.LocalDateTime))
                {
                    if (!TryParseLocalDateTime(request.LocalDateTime, out var localDt))
                        return KanbanOperationResult<InterviewEventDto>.Fail(400, "Định dạng ngày giờ phỏng vấn không hợp lệ.");

                    var nextUtc = ConvertLocalToUtcSafe(localDt, targetTz);
                    if (Math.Abs((entity.ScheduledAtUtc - nextUtc).TotalSeconds) >= 60)
                    {
                        entity.ScheduledAtUtc = nextUtc;
                        scheduleTimingChanged = true;
                    }
                }
            }

            entity.TimeZoneId = targetTzId;

            if (request.DurationMinutes.HasValue)
                entity.DurationMinutes = Math.Clamp(request.DurationMinutes.Value, 15, 480);

            if (request.InterviewerName != null)
                entity.InterviewerName = string.IsNullOrWhiteSpace(request.InterviewerName) ? null : request.InterviewerName.Trim();

            if (request.PreparationNotes != null)
                entity.PreparationNotes = string.IsNullOrWhiteSpace(request.PreparationNotes) ? null : request.PreparationNotes.Trim();

            if (!string.IsNullOrWhiteSpace(request.Status))
            {
                var normStatus = ValidEventStatuses.FirstOrDefault(s => s.Equals(request.Status.Trim(), StringComparison.OrdinalIgnoreCase));
                if (normStatus == null)
                    return KanbanOperationResult<InterviewEventDto>.Fail(400, "Trạng thái buổi phỏng vấn không hợp lệ.");

                if (entity.SourceType == "Recruiter" && normStatus == "Cancelled")
                    return KanbanOperationResult<InterviewEventDto>.Fail(400, "Không thể hủy lịch phỏng vấn do nhà tuyển dụng đặt từ mục cá nhân.");

                entity.Status = normStatus;
            }

            int nextMinutes = request.ReminderMinutesBefore > 0
                ? Math.Clamp(request.ReminderMinutesBefore, 5, 43200)
                : entity.ReminderMinutesBefore;
            if (entity.ReminderMinutesBefore != nextMinutes || (!entity.ReminderEnabled && request.ReminderEnabled))
            {
                scheduleTimingChanged = true;
            }

            entity.ReminderEnabled = request.ReminderEnabled;
            entity.ReminderMinutesBefore = nextMinutes;

            if (scheduleTimingChanged)
            {
                entity.ReminderSentAtUtc = null;
                entity.ExternalReminderSentAtUtc = null;
            }

            entity.ExternalReminderChannel = externalValidation.Channel;
            entity.ExternalReminderConsent = externalValidation.Consent;
            entity.ExternalConsentAtUtc = externalValidation.Consent
                ? (entity.ExternalConsentAtUtc ?? DateTime.UtcNow)
                : null;
            if (!externalValidation.Consent || externalValidation.Channel == "None")
            {
                entity.ExternalReminderSentAtUtc = null;
            }

            entity.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            var practiceCount = entity.Tracker != null
                ? await CountPracticeSessionsAsync(userId, entity.Tracker.JobID, entity.Tracker.ResumeID)
                : 0;
            var noteCount = await _context.RecruitmentNotes.CountAsync(n => n.UserID == userId && n.EventID == entity.EventID);
            return KanbanOperationResult<InterviewEventDto>.Ok(MapToEventDto(entity, practiceCount, noteCount), "Đã cập nhật lịch phỏng vấn.");
        }

        public async Task<KanbanOperationResult<InterviewEventDto>> ToggleReminderAsync(int userId, int eventId, ToggleReminderRequestDto request)
        {
            var entity = await _context.CandidateInterviewEvents
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Job)
                        .ThenInclude(j => j.Company)
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Resume)
                .FirstOrDefaultAsync(e => e.EventID == eventId);

            if (entity == null)
                return KanbanOperationResult<InterviewEventDto>.Fail(404, "Không tìm thấy lịch phỏng vấn.");

            if (entity.UserID != userId)
                return KanbanOperationResult<InterviewEventDto>.Fail(403, "Bạn không có quyền thay đổi nhắc hẹn của người khác.");

            entity.ReminderEnabled = request.ReminderEnabled;
            if (request.ReminderMinutesBefore.HasValue && ValidReminderMinutes.Contains(request.ReminderMinutesBefore.Value))
            {
                if (entity.ReminderMinutesBefore != request.ReminderMinutesBefore.Value)
                {
                    entity.ReminderMinutesBefore = request.ReminderMinutesBefore.Value;
                    entity.ReminderSentAtUtc = null;
                    entity.ExternalReminderSentAtUtc = null;
                }
            }

            if (entity.ReminderEnabled)
            {
                entity.ReminderSentAtUtc = null;
                entity.ExternalReminderSentAtUtc = null;
            }

            entity.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            var practiceCount = entity.Tracker != null
                ? await CountPracticeSessionsAsync(userId, entity.Tracker.JobID, entity.Tracker.ResumeID)
                : 0;
            var noteCount = await _context.RecruitmentNotes.CountAsync(n => n.UserID == userId && n.EventID == entity.EventID);
            string msg = entity.ReminderEnabled ? "Đã bật nhắc hẹn phỏng vấn." : "Đã tắt nhắc hẹn phỏng vấn.";
            return KanbanOperationResult<InterviewEventDto>.Ok(MapToEventDto(entity, practiceCount, noteCount), msg);
        }

        public async Task<KanbanOperationResult<bool>> DeleteEventAsync(int userId, int eventId)
        {
            var entity = await _context.CandidateInterviewEvents
                .FirstOrDefaultAsync(e => e.EventID == eventId);

            if (entity == null)
                return KanbanOperationResult<bool>.Fail(404, "Không tìm thấy lịch phỏng vấn.");

            if (entity.UserID != userId)
                return KanbanOperationResult<bool>.Fail(403, "Bạn không có quyền xóa lịch phỏng vấn của người khác.");

            if (entity.SourceType == "Recruiter")
                return KanbanOperationResult<bool>.Fail(400, "Không thể xóa lịch phỏng vấn do nhà tuyển dụng gửi. Bạn có thể tắt nhắc hẹn hoặc đánh dấu hoàn thành.");

            var linkedNotes = await _context.RecruitmentNotes
                .Where(n => n.UserID == userId && n.EventID == eventId)
                .ToListAsync();

            foreach (var note in linkedNotes)
            {
                note.EventID = null;
            }

            _context.CandidateInterviewEvents.Remove(entity);
            await _context.SaveChangesAsync();
            return KanbanOperationResult<bool>.Ok(true, "Đã xóa lịch phỏng vấn.");
        }

        public async Task<KanbanOperationResult<(string FileName, string Content)>> BuildIcsContentAsync(int userId, int eventId)
        {
            var ev = await _context.CandidateInterviewEvents
                .AsNoTracking()
                .Include(e => e.Tracker)
                    .ThenInclude(t => t!.Job)
                        .ThenInclude(j => j.Company)
                .FirstOrDefaultAsync(e => e.EventID == eventId);

            if (ev == null)
                return KanbanOperationResult<(string, string)>.Fail(404, "Không tìm thấy lịch phỏng vấn.");

            if (ev.UserID != userId)
                return KanbanOperationResult<(string, string)>.Fail(403, "Bạn không có quyền xuất lịch phỏng vấn của người khác.");

            var startUtc = DateTime.SpecifyKind(ev.ScheduledAtUtc, DateTimeKind.Utc);
            var endUtc = startUtc.AddMinutes(Math.Clamp(ev.DurationMinutes, 15, 480));
            var company = ev.Tracker?.Job?.Company?.Name ?? ev.CustomCompanyName ?? "Doanh nghiệp";
            var jobTitle = ev.Tracker?.Job?.Title ?? ev.CustomJobTitle ?? ev.Title;

            var summary = $"{ev.Title} ({company} - {jobTitle})";
            var descParts = new List<string>
            {
                $"Vị trí: {jobTitle}",
                $"Công ty: {company}",
                $"Hình thức: {ev.LocationType}",
                $"Múi giờ hiển thị: {ev.TimeZoneId}"
            };
            if (!string.IsNullOrWhiteSpace(ev.ContactPhone))
                descParts.Add($"SĐT liên hệ: {ev.ContactPhone}");
            if (!string.IsNullOrWhiteSpace(ev.InterviewerName))
                descParts.Add($"Người phỏng vấn: {ev.InterviewerName}");
            if (!string.IsNullOrWhiteSpace(ev.PreparationNotes))
                descParts.Add($"Ghi chú: {ev.PreparationNotes}");

            var sb = new StringBuilder();
            sb.Append("BEGIN:VCALENDAR\r\n");
            sb.Append("VERSION:2.0\r\n");
            sb.Append("PRODID:-//SmartCV AI//Interview Schedule//VI\r\n");
            sb.Append("CALSCALE:GREGORIAN\r\n");
            sb.Append("METHOD:PUBLISH\r\n");
            sb.Append("BEGIN:VEVENT\r\n");
            sb.Append($"UID:smartcv-interview-{ev.EventID}@smartcv.local\r\n");
            sb.Append($"DTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}\r\n");
            sb.Append($"DTSTART:{startUtc:yyyyMMddTHHmmssZ}\r\n");
            sb.Append($"DTEND:{endUtc:yyyyMMddTHHmmssZ}\r\n");
            sb.Append($"SUMMARY:{EscapeIcsText(summary)}\r\n");
            if (!string.IsNullOrWhiteSpace(ev.Location))
                sb.Append($"LOCATION:{EscapeIcsText(ev.Location)}\r\n");
            sb.Append($"DESCRIPTION:{EscapeIcsText(string.Join("\n", descParts))}\r\n");
            sb.Append("STATUS:CONFIRMED\r\n");

            if (ev.ReminderEnabled)
            {
                int mins = Math.Max(5, ev.ReminderMinutesBefore);
                sb.Append("BEGIN:VALARM\r\n");
                sb.Append($"TRIGGER:-PT{mins}M\r\n");
                sb.Append("ACTION:DISPLAY\r\n");
                sb.Append($"DESCRIPTION:{EscapeIcsText("Nhắc lịch phỏng vấn: " + summary)}\r\n");
                sb.Append("END:VALARM\r\n");
            }

            sb.Append("END:VEVENT\r\n");
            sb.Append("END:VCALENDAR\r\n");

            return KanbanOperationResult<(string, string)>.Ok(($"smartcv-interview-{ev.EventID}.ics", sb.ToString()));
        }

        public async Task<KanbanOperationResult<List<RecruitmentNoteDto>>> GetNotesAsync(int userId, int? trackerId)
        {
            if (trackerId.HasValue)
            {
                var tracker = await _context.ApplicationTrackers
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.TrackerID == trackerId.Value);

                if (tracker == null)
                    return KanbanOperationResult<List<RecruitmentNoteDto>>.Fail(404, "Không tìm thấy thẻ ứng tuyển.");

                if (tracker.UserID != userId)
                    return KanbanOperationResult<List<RecruitmentNoteDto>>.Fail(403, "Bạn không có quyền xem ghi chú của người khác.");
            }

            var query = _context.RecruitmentNotes
                .AsNoTracking()
                .Include(n => n.Tracker)
                    .ThenInclude(t => t.Job)
                        .ThenInclude(j => j.Company)
                .Include(n => n.InterviewEvent)
                .Where(n => n.UserID == userId);

            if (trackerId.HasValue)
            {
                query = query.Where(n => n.TrackerID == trackerId.Value);
            }

            var notes = await query
                .OrderByDescending(n => n.IsPinned)
                .ThenByDescending(n => n.UpdatedAt)
                .ToListAsync();

            return KanbanOperationResult<List<RecruitmentNoteDto>>.Ok(notes.Select(MapToNoteDto).ToList());
        }

        public async Task<KanbanOperationResult<RecruitmentNoteDto>> CreateNoteAsync(int userId, CreateRecruitmentNoteRequestDto request)
        {
            var tracker = await _context.ApplicationTrackers
                .Include(t => t.Job)
                    .ThenInclude(j => j.Company)
                .FirstOrDefaultAsync(t => t.TrackerID == request.TrackerId);

            if (tracker == null)
                return KanbanOperationResult<RecruitmentNoteDto>.Fail(404, "Không tìm thấy thẻ ứng tuyển.");

            if (tracker.UserID != userId)
                return KanbanOperationResult<RecruitmentNoteDto>.Fail(403, "Bạn không có quyền tạo ghi chú cho thẻ của người khác.");

            CandidateInterviewEvent? linkedEvent = null;
            if (request.EventId.HasValue)
            {
                linkedEvent = await _context.CandidateInterviewEvents
                    .FirstOrDefaultAsync(e => e.EventID == request.EventId.Value && e.UserID == userId && e.TrackerID == tracker.TrackerID);

                if (linkedEvent == null)
                    return KanbanOperationResult<RecruitmentNoteDto>.Fail(400, "Buổi phỏng vấn liên kết không hợp lệ.");
            }

            var category = NormalizeNoteCategory(request.Category);
            var entity = new RecruitmentNote
            {
                UserID = userId,
                TrackerID = tracker.TrackerID,
                EventID = linkedEvent?.EventID,
                Category = category,
                Title = request.Title.Trim(),
                Content = request.Content.Trim(),
                IsPinned = request.IsPinned,
                IsPrivate = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.RecruitmentNotes.Add(entity);
            await _context.SaveChangesAsync();

            entity.Tracker = tracker;
            entity.InterviewEvent = linkedEvent;
            return KanbanOperationResult<RecruitmentNoteDto>.Ok(MapToNoteDto(entity), "Đã lưu ghi chú tuyển dụng.");
        }

        public async Task<KanbanOperationResult<RecruitmentNoteDto>> UpdateNoteAsync(int userId, int noteId, UpdateRecruitmentNoteRequestDto request)
        {
            var entity = await _context.RecruitmentNotes
                .Include(n => n.Tracker)
                    .ThenInclude(t => t.Job)
                        .ThenInclude(j => j.Company)
                .Include(n => n.InterviewEvent)
                .FirstOrDefaultAsync(n => n.NoteID == noteId);

            if (entity == null)
                return KanbanOperationResult<RecruitmentNoteDto>.Fail(404, "Không tìm thấy ghi chú.");

            if (entity.UserID != userId)
                return KanbanOperationResult<RecruitmentNoteDto>.Fail(403, "Bạn không có quyền chỉnh sửa ghi chú của người khác.");

            CandidateInterviewEvent? linkedEvent = null;
            if (request.EventId.HasValue)
            {
                linkedEvent = await _context.CandidateInterviewEvents
                    .FirstOrDefaultAsync(e => e.EventID == request.EventId.Value && e.UserID == userId && e.TrackerID == entity.TrackerID);

                if (linkedEvent == null)
                    return KanbanOperationResult<RecruitmentNoteDto>.Fail(400, "Buổi phỏng vấn liên kết không hợp lệ.");
            }

            entity.EventID = linkedEvent?.EventID;
            entity.InterviewEvent = linkedEvent;
            entity.Category = NormalizeNoteCategory(request.Category);
            entity.Title = request.Title.Trim();
            entity.Content = request.Content.Trim();
            entity.IsPinned = request.IsPinned;
            entity.IsPrivate = true;
            entity.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return KanbanOperationResult<RecruitmentNoteDto>.Ok(MapToNoteDto(entity), "Đã cập nhật ghi chú.");
        }

        public async Task<KanbanOperationResult<bool>> DeleteNoteAsync(int userId, int noteId)
        {
            var entity = await _context.RecruitmentNotes.FirstOrDefaultAsync(n => n.NoteID == noteId);
            if (entity == null)
                return KanbanOperationResult<bool>.Fail(404, "Không tìm thấy ghi chú.");

            if (entity.UserID != userId)
                return KanbanOperationResult<bool>.Fail(403, "Bạn không có quyền xóa ghi chú của người khác.");

            _context.RecruitmentNotes.Remove(entity);
            await _context.SaveChangesAsync();
            return KanbanOperationResult<bool>.Ok(true, "Đã xóa ghi chú.");
        }

        private (bool IsValid, string Channel, bool Consent, string ErrorMessage) ValidateExternalChannel(string? requestedChannel, bool consent)
        {
            var channel = string.IsNullOrWhiteSpace(requestedChannel) ? "None" : requestedChannel.Trim();
            if (channel.Equals("None", StringComparison.OrdinalIgnoreCase))
            {
                return (true, "None", false, string.Empty);
            }

            if (!channel.Equals("Email", StringComparison.OrdinalIgnoreCase))
            {
                return (false, "None", false, "Kênh thông báo ngoài ứng dụng không được hỗ trợ.");
            }

            if (!consent)
            {
                return (false, "None", false, "Cần xác nhận đồng ý (consent) trước khi bật nhắc hẹn qua Email.");
            }

            if (!IsExternalEmailConfigured(_configuration))
            {
                return (false, "None", false, "Hệ thống chưa cấu hình kênh Email SMTP, chỉ hỗ trợ nhắc hẹn trong ứng dụng.");
            }

            return (true, "Email", true, string.Empty);
        }

        private static string NormalizeNoteCategory(string? category)
        {
            if (string.IsNullOrWhiteSpace(category)) return "General";
            return ValidNoteCategories.FirstOrDefault(c => c.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "General";
        }

        private static bool TryParseLocalDateTime(string input, out DateTime parsed)
        {
            string[] formats =
            {
                "yyyy-MM-ddTHH:mm",
                "yyyy-MM-ddTHH:mm:ss",
                "yyyy-MM-dd HH:mm",
                "yyyy-MM-dd HH:mm:ss"
            };
            if (DateTime.TryParseExact(input.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                parsed = DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified);
                return true;
            }
            if (DateTime.TryParse(input.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                parsed = DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified);
                return true;
            }
            return false;
        }

        private static DateTime ConvertLocalToUtcSafe(DateTime localUnspecified, TimeZoneInfo tz)
        {
            if (tz.IsInvalidTime(localUnspecified))
            {
                localUnspecified = localUnspecified.AddHours(1);
            }
            return TimeZoneInfo.ConvertTimeToUtc(localUnspecified, tz);
        }

        private async Task<int> CountPracticeSessionsAsync(int userId, int jobId, int? resumeId)
        {
            return await _context.InterviewSessions
                .AsNoTracking()
                .CountAsync(s => s.UserID == userId && s.JobID == jobId && s.InterviewType != 2 &&
                                 (!resumeId.HasValue || s.ResumeID == resumeId.Value));
        }

        private static string BuildPracticeUrl(int jobId, int? resumeId)
        {
            return resumeId.HasValue && resumeId.Value > 0
                ? $"/Interview/Practice?jobId={jobId}&resumeId={resumeId.Value}"
                : $"/Interview/Practice?jobId={jobId}";
        }

        private static string EscapeIcsText(string text)
        {
            return (text ?? string.Empty)
                .Replace("\\", "\\\\")
                .Replace(";", "\\;")
                .Replace(",", "\\,")
                .Replace("\r\n", "\\n")
                .Replace("\n", "\\n");
        }

        private static InterviewEventDto MapToEventDto(CandidateInterviewEvent e, int practiceCount, int noteCount)
        {
            var tz = ResolveTimeZone(e.TimeZoneId);
            var utc = DateTime.SpecifyKind(e.ScheduledAtUtc, DateTimeKind.Utc);
            var localDt = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
            var offset = tz.GetUtcOffset(utc);
            string sign = offset >= TimeSpan.Zero ? "+" : "-";
            string offsetLabel = $"UTC{sign}{Math.Abs(offset.Hours):D2}:{Math.Abs(offset.Minutes):D2}";

            int jobId = e.Tracker?.JobID ?? 0;
            int? resumeId = e.Tracker?.ResumeID;

            return new InterviewEventDto
            {
                EventId = e.EventID,
                TrackerId = e.TrackerID,
                SourceScheduleId = e.SourceScheduleID,
                SourceType = e.SourceType,
                JobId = jobId,
                JobTitle = e.Tracker?.Job?.Title ?? e.CustomJobTitle ?? $"Phỏng vấn #{e.EventID}",
                CompanyName = e.Tracker?.Job?.Company?.Name ?? e.CustomCompanyName ?? "Doanh nghiệp",
                CustomJobTitle = e.CustomJobTitle,
                CustomCompanyName = e.CustomCompanyName,
                CompanyLogoUrl = e.Tracker?.Job?.Company?.LogoUrl,
                ResumeId = resumeId,
                ResumeTitle = e.Tracker?.Resume?.Title,
                PracticeUrl = jobId > 0 ? BuildPracticeUrl(jobId, resumeId) : "/Interview/Practice",
                PracticeSessionCount = practiceCount,
                Title = e.Title,
                RoundNumber = e.RoundNumber,
                ScheduledAtUtc = utc,
                LocalDateTimeIso = localDt.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture),
                DurationMinutes = e.DurationMinutes,
                TimeZoneId = e.TimeZoneId,
                TimeZoneOffsetLabel = offsetLabel,
                LocationType = e.LocationType,
                Location = e.Location,
                ContactPhone = e.ContactPhone,
                InterviewerName = e.InterviewerName,
                PreparationNotes = e.PreparationNotes,
                Status = e.Status,
                ReminderEnabled = e.ReminderEnabled,
                ReminderMinutesBefore = e.ReminderMinutesBefore,
                ReminderSentAtUtc = e.ReminderSentAtUtc.HasValue ? DateTime.SpecifyKind(e.ReminderSentAtUtc.Value, DateTimeKind.Utc) : null,
                ExternalReminderChannel = e.ExternalReminderChannel,
                ExternalReminderConsent = e.ExternalReminderConsent,
                ExternalConsentAtUtc = e.ExternalConsentAtUtc.HasValue ? DateTime.SpecifyKind(e.ExternalConsentAtUtc.Value, DateTimeKind.Utc) : null,
                NoteCount = noteCount,
                CreatedAt = DateTime.SpecifyKind(e.CreatedAt, DateTimeKind.Utc),
                UpdatedAt = DateTime.SpecifyKind(e.UpdatedAt, DateTimeKind.Utc)
            };
        }

        private static RecruitmentNoteDto MapToNoteDto(RecruitmentNote n)
        {
            return new RecruitmentNoteDto
            {
                NoteId = n.NoteID,
                TrackerId = n.TrackerID,
                EventId = n.EventID,
                EventTitle = n.InterviewEvent?.Title,
                JobId = n.Tracker?.JobID ?? 0,
                JobTitle = n.Tracker?.Job?.Title ?? $"Tin tuyển dụng #{n.Tracker?.JobID ?? 0}",
                CompanyName = n.Tracker?.Job?.Company?.Name ?? "Doanh nghiệp",
                Category = n.Category,
                Title = n.Title,
                Content = n.Content,
                IsPinned = n.IsPinned,
                IsPrivate = n.IsPrivate,
                CreatedAt = DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc),
                UpdatedAt = DateTime.SpecifyKind(n.UpdatedAt, DateTimeKind.Utc)
            };
        }
    }
}
