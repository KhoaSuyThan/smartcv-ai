using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace DoAnCS.Services
{
    public class KanbanOperationResult<T>
    {
        public bool Success { get; set; }
        public int StatusCode { get; set; } = 200;
        public string Message { get; set; } = string.Empty;
        public T? Data { get; set; }

        public static KanbanOperationResult<T> Ok(T data, string message = "Thành công") =>
            new() { Success = true, StatusCode = 200, Message = message, Data = data };

        public static KanbanOperationResult<T> Fail(int statusCode, string message) =>
            new() { Success = false, StatusCode = statusCode, Message = message };
    }

    public interface IApplicationKanbanService
    {
        Task SyncUserTrackersAsync(int userId);
        Task<KanbanBoardResponseDto> GetBoardAsync(int userId);
        Task<KanbanOperationResult<KanbanCardDto>> MoveCardAsync(int userId, KanbanMoveRequestDto request);
        Task<KanbanOperationResult<KanbanCardDto>> RollbackLastTransitionAsync(int userId, int trackerId);
        Task<KanbanOperationResult<List<KanbanHistoryItemDto>>> GetHistoryAsync(int userId, int trackerId);
        Task<KanbanConfigDto> GetOrCreateConfigAsync(int userId);
        Task<KanbanOperationResult<KanbanConfigDto>> UpdateConfigAsync(int userId, UpdateKanbanConfigRequestDto request);
        Task<KanbanOperationResult<KanbanCardDto>> LinkResumeAsync(int userId, KanbanLinkResumeRequestDto request);
        Task<KanbanOperationResult<KanbanCardDto>> UpdateNoteAsync(int userId, KanbanUpdateNoteRequestDto request);
    }

    /// <summary>
    /// Xử lý đồng bộ dữ liệu, kiểm tra luật chuyển trạng thái, hoàn tác (rollback) và lưu lịch sử cho Bảng Kanban ứng tuyển (SMARTCV-19).
    /// </summary>
    public class ApplicationKanbanService : IApplicationKanbanService
    {
        private readonly AppDbContext _context;

        public static readonly string[] ValidStatuses =
        {
            "Interested",
            "Applied",
            "Interview",
            "Offer",
            "Closed"
        };

        private static readonly HashSet<string> AllowedChangeSources = new(StringComparer.OrdinalIgnoreCase)
        {
            "KanbanDrag",
            "KeyboardMove",
            "DropdownMove",
            "SystemSync",
            "OfficialUpdate",
            "UndoRollback"
        };

        public static readonly List<KanbanColumnMetaDto> ColumnDefinitions = new()
        {
            new KanbanColumnMetaDto
            {
                Key = "Interested",
                Label = "Đang quan tâm",
                ShortLabel = "Quan tâm",
                Description = "Việc làm đã lưu hoặc đang cân nhắc ứng tuyển"
            },
            new KanbanColumnMetaDto
            {
                Key = "Applied",
                Label = "Đã nộp",
                ShortLabel = "Đã nộp",
                Description = "Hồ sơ đã nộp hoặc đang chờ nhà tuyển dụng xem xét"
            },
            new KanbanColumnMetaDto
            {
                Key = "Interview",
                Label = "Phỏng vấn",
                ShortLabel = "Phỏng vấn",
                Description = "Đang trong vòng phỏng vấn hoặc đã có lịch hẹn"
            },
            new KanbanColumnMetaDto
            {
                Key = "Offer",
                Label = "Offer / Đã nhận",
                ShortLabel = "Offer",
                Description = "Đã nhận thư mời làm việc hoặc đã đồng ý nhận việc"
            },
            new KanbanColumnMetaDto
            {
                Key = "Closed",
                Label = "Từ chối / Đã đóng",
                ShortLabel = "Đã đóng",
                Description = "Đã bị từ chối, từ chối offer hoặc ngừng theo dõi"
            }
        };

        public ApplicationKanbanService(AppDbContext context)
        {
            _context = context;
        }

        public static string? NormalizeStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return null;
            return ValidStatuses.FirstOrDefault(s => s.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public static string GetStatusLabel(string? status)
        {
            return ColumnDefinitions.FirstOrDefault(c => c.Key.Equals(status, StringComparison.OrdinalIgnoreCase))?.Label ?? (status ?? "");
        }

        public static string MapOfficialStatusToKanban(string? officialStatus)
        {
            return officialStatus switch
            {
                "Pending" => "Applied",
                "Reviewing" => "Applied",
                "Interviewing" => "Interview",
                "Offered" => "Offer",
                "Accepted" => "Offer",
                "Rejected" => "Closed",
                "Từ chối" => "Closed",
                "DeclinedOffer" => "Closed",
                _ => "Applied"
            };
        }

        public static Dictionary<string, List<string>> GetDefaultTransitions(string mode)
        {
            if (string.Equals(mode, "Strict", StringComparison.OrdinalIgnoreCase))
            {
                return new Dictionary<string, List<string>>
                {
                    ["Interested"] = new() { "Applied", "Closed" },
                    ["Applied"] = new() { "Interview", "Closed" },
                    ["Interview"] = new() { "Offer", "Closed" },
                    ["Offer"] = new() { "Closed" },
                    ["Closed"] = new() { "Interested", "Applied" }
                };
            }

            // Mặc định Flexible: cho phép chuyển qua lại tự do giữa 5 cột
            var flexible = new Dictionary<string, List<string>>();
            foreach (var src in ValidStatuses)
            {
                flexible[src] = ValidStatuses.Where(dst => dst != src).ToList();
            }
            return flexible;
        }

        public static Dictionary<string, List<string>> SanitizeTransitionMatrix(Dictionary<string, List<string>>? input)
        {
            var result = new Dictionary<string, List<string>>();
            foreach (var src in ValidStatuses)
            {
                var targets = new List<string>();
                if (input != null && input.TryGetValue(src, out var rawTargets) && rawTargets != null)
                {
                    foreach (var t in rawTargets)
                    {
                        var norm = NormalizeStatus(t);
                        if (norm != null && norm != src && !targets.Contains(norm))
                        {
                            targets.Add(norm);
                        }
                    }
                }
                result[src] = targets;
            }
            return result;
        }

        public static Dictionary<string, List<string>> ResolveAllowedMatrix(UserKanbanConfig config)
        {
            if (string.Equals(config.TransitionMode, "Flexible", StringComparison.OrdinalIgnoreCase))
            {
                return GetDefaultTransitions("Flexible");
            }
            if (string.Equals(config.TransitionMode, "Strict", StringComparison.OrdinalIgnoreCase))
            {
                return GetDefaultTransitions("Strict");
            }

            try
            {
                var parsed = JsonConvert.DeserializeObject<Dictionary<string, List<string>>>(config.AllowedTransitionsJson ?? "{}");
                return SanitizeTransitionMatrix(parsed);
            }
            catch
            {
                return GetDefaultTransitions("Flexible");
            }
        }

        public static (bool IsAllowed, string ErrorMessage) ValidateTransition(UserKanbanConfig config, string fromStatus, string toStatus)
        {
            if (string.Equals(fromStatus, toStatus, StringComparison.OrdinalIgnoreCase))
            {
                return (true, string.Empty);
            }

            var matrix = ResolveAllowedMatrix(config);
            if (matrix.TryGetValue(fromStatus, out var allowedTargets) && allowedTargets.Contains(toStatus))
            {
                return (true, string.Empty);
            }

            string modeName = config.TransitionMode switch
            {
                "Strict" => "Tuần tự chuẩn",
                "Custom" => "Tùy chỉnh",
                _ => "Linh hoạt"
            };
            return (false, $"Cấu hình hiện tại ({modeName}) không cho phép chuyển từ \"{GetStatusLabel(fromStatus)}\" sang \"{GetStatusLabel(toStatus)}\".");
        }

        public async Task SyncUserTrackersAsync(int userId)
        {
            // 1. Lấy các đơn ứng tuyển chính thức của user (chỉ project các trường cần thiết, nhóm theo JobID lấy bản mới nhất)
            var applications = await _context.Applications
                .AsNoTracking()
                .Where(a => a.Resume.UserID == userId)
                .OrderByDescending(a => a.AppliedAt)
                .ThenByDescending(a => a.ApplicationID)
                .Select(a => new
                {
                    a.ApplicationID,
                    a.JobID,
                    a.ResumeID,
                    a.Status,
                    a.AppliedAt
                })
                .ToListAsync();

            var latestAppsByJob = applications
                .GroupBy(a => a.JobID)
                .Select(g => g.First())
                .ToDictionary(a => a.JobID, a => a);

            // 2. Lấy danh sách việc làm đã lưu của user (kiểm tra an toàn tồn tại bảng SavedJobs)
            var hasSavedJobsTable = await _context.Database
                .SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('SavedJobs', 'U') IS NOT NULL THEN 1 ELSE 0 END AS Value")
                .FirstOrDefaultAsync() == 1;

            var savedJobs = hasSavedJobsTable
                ? await _context.SavedJobs
                    .Where(s => s.UserId == userId)
                    .OrderByDescending(s => s.SavedAt)
                    .ToListAsync()
                : new List<SavedJob>();

            // 3. Lấy toàn bộ thẻ Kanban hiện có của user
            var existingTrackers = await _context.ApplicationTrackers
                .Where(t => t.UserID == userId)
                .ToListAsync();

            var trackerByJobId = existingTrackers.ToDictionary(t => t.JobID, t => t);
            bool hasChanges = false;

            // Đồng bộ từ Applications trước (ưu tiên cao hơn SavedJobs nếu trùng Job)
            foreach (var kvp in latestAppsByJob)
            {
                int jobId = kvp.Key;
                var app = kvp.Value;
                string mappedStatus = MapOfficialStatusToKanban(app.Status);

                if (!trackerByJobId.TryGetValue(jobId, out var tracker))
                {
                    tracker = new ApplicationTracker
                    {
                        UserID = userId,
                        JobID = jobId,
                        ResumeID = app.ResumeID,
                        ApplicationID = app.ApplicationID,
                        KanbanStatus = mappedStatus,
                        LastSyncedOfficialStatus = app.Status,
                        SortOrder = 0,
                        CreatedAt = app.AppliedAt,
                        UpdatedAt = app.AppliedAt
                    };
                    tracker.StatusHistories.Add(new ApplicationStatusHistory
                    {
                        UserID = userId,
                        FromStatus = null,
                        ToStatus = mappedStatus,
                        ChangeSource = "SystemSync",
                        Note = "Đồng bộ từ hồ sơ đã ứng tuyển",
                        ChangedAt = app.AppliedAt
                    });
                    _context.ApplicationTrackers.Add(tracker);
                    trackerByJobId[jobId] = tracker;
                    hasChanges = true;
                }
                else
                {
                    if (tracker.ApplicationID != app.ApplicationID)
                    {
                        tracker.ApplicationID = app.ApplicationID;
                        hasChanges = true;
                    }
                    if (tracker.ResumeID != app.ResumeID)
                    {
                        tracker.ResumeID = app.ResumeID;
                        hasChanges = true;
                    }

                    // Luôn tự động đồng bộ đúng cột tương ứng với trạng thái chính thức của đơn ứng tuyển
                    if (!string.Equals(tracker.LastSyncedOfficialStatus, app.Status, StringComparison.OrdinalIgnoreCase)
                        || !string.Equals(tracker.KanbanStatus, mappedStatus, StringComparison.OrdinalIgnoreCase))
                    {
                        string oldStatus = tracker.KanbanStatus;
                        tracker.LastSyncedOfficialStatus = app.Status;

                        if (!string.Equals(oldStatus, mappedStatus, StringComparison.OrdinalIgnoreCase))
                        {
                            tracker.KanbanStatus = mappedStatus;
                            tracker.UpdatedAt = DateTime.Now;
                            _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                            {
                                TrackerID = tracker.TrackerID,
                                UserID = userId,
                                FromStatus = oldStatus,
                                ToStatus = mappedStatus,
                                ChangeSource = "OfficialUpdate",
                                Note = $"Tự động đồng bộ từ trạng thái hồ sơ ({app.Status})",
                                ChangedAt = DateTime.Now
                            });
                        }
                        hasChanges = true;
                    }
                }
            }

            // Đồng bộ từ SavedJobs cho các việc làm chưa nộp đơn (luôn ở cột Đang quan tâm)
            foreach (var saved in savedJobs)
            {
                if (trackerByJobId.TryGetValue(saved.JobId, out var existingSavedTracker))
                {
                    if (!existingSavedTracker.ApplicationID.HasValue && !string.Equals(existingSavedTracker.KanbanStatus, "Interested", StringComparison.OrdinalIgnoreCase))
                    {
                        string prevStatus = existingSavedTracker.KanbanStatus;
                        existingSavedTracker.KanbanStatus = "Interested";
                        existingSavedTracker.UpdatedAt = DateTime.Now;
                        _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                        {
                            TrackerID = existingSavedTracker.TrackerID,
                            UserID = userId,
                            FromStatus = prevStatus,
                            ToStatus = "Interested",
                            ChangeSource = "SystemSync",
                            Note = "Tự động đồng bộ việc làm đã lưu về Đang quan tâm",
                            ChangedAt = DateTime.Now
                        });
                        hasChanges = true;
                    }
                    continue;
                }

                var tracker = new ApplicationTracker
                {
                    UserID = userId,
                    JobID = saved.JobId,
                    KanbanStatus = "Interested",
                    SortOrder = 0,
                    CreatedAt = saved.SavedAt,
                    UpdatedAt = saved.SavedAt
                };
                tracker.StatusHistories.Add(new ApplicationStatusHistory
                {
                    UserID = userId,
                    FromStatus = null,
                    ToStatus = "Interested",
                    ChangeSource = "SystemSync",
                    Note = "Đồng bộ từ danh sách việc làm đã lưu",
                    ChangedAt = saved.SavedAt
                });
                _context.ApplicationTrackers.Add(tracker);
                trackerByJobId[saved.JobId] = tracker;
                hasChanges = true;
            }

            if (hasChanges)
            {
                await _context.SaveChangesAsync();
            }
        }

        public async Task<KanbanBoardResponseDto> GetBoardAsync(int userId)
        {
            await SyncUserTrackersAsync(userId);

            var trackers = await _context.ApplicationTrackers
                .AsNoTracking()
                .Include(t => t.Job)
                    .ThenInclude(j => j.Company)
                .Include(t => t.Resume)
                .Include(t => t.Application)
                    .ThenInclude(a => a!.InterviewSchedule)
                .Include(t => t.Application)
                    .ThenInclude(a => a!.JobOffer)
                .Include(t => t.StatusHistories)
                .Where(t => t.UserID == userId)
                .OrderBy(t => t.SortOrder)
                .ThenByDescending(t => t.UpdatedAt)
                .ToListAsync();

            var userResumes = await _context.Resumes
                .AsNoTracking()
                .Where(r => r.UserID == userId)
                .OrderByDescending(r => r.UpdatedAt)
                .Select(r => new KanbanFilterOptionDto
                {
                    Id = r.ResumeID,
                    Label = string.IsNullOrWhiteSpace(r.Title) ? $"CV #{r.ResumeID}" : r.Title,
                    SubLabel = r.TargetCompanyName
                })
                .ToListAsync();

            var jobOptions = trackers
                .Where(t => t.Job != null)
                .GroupBy(t => t.JobID)
                .Select(g =>
                {
                    var first = g.First();
                    return new KanbanFilterOptionDto
                    {
                        Id = first.JobID,
                        Label = first.Job.Title,
                        SubLabel = first.Job.Company?.Name
                    };
                })
                .OrderBy(j => j.Label)
                .ToList();

            var config = await GetOrCreateConfigAsync(userId);

            var utcNow = DateTime.UtcNow;
            var interviewCounts = await _context.CandidateInterviewEvents
                .AsNoTracking()
                .Where(e => e.UserID == userId && e.Status == "Scheduled" && e.ScheduledAtUtc >= utcNow.AddHours(-2) && e.TrackerID.HasValue)
                .GroupBy(e => e.TrackerID!.Value)
                .Select(g => new { TrackerId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TrackerId, x => x.Count);

            var noteCounts = await _context.RecruitmentNotes
                .AsNoTracking()
                .Where(n => n.UserID == userId)
                .GroupBy(n => n.TrackerID)
                .Select(g => new { TrackerId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TrackerId, x => x.Count);

            // Nạp các bài test sơ loại do Nhà tuyển dụng giao (InterviewType == 2) theo từng JobID để hiển thị nút Làm bài test ngay trên thẻ Kanban
            var assignedSessions = await _context.InterviewSessions
                .AsNoTracking()
                .Where(s => s.UserID == userId && s.InterviewType == 2 && s.JobID.HasValue)
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => new { JobId = s.JobID!.Value, s.SessionID, s.Status, s.OverallScore })
                .ToListAsync();
            var assignedByJob = assignedSessions
                .GroupBy(s => s.JobId)
                .ToDictionary(g => g.Key, g => g.First());

            var cardDtos = trackers.Select(t =>
            {
                var dto = MapToCardDto(t);
                dto.UpcomingInterviewCount = interviewCounts.TryGetValue(t.TrackerID, out var ivCnt) ? ivCnt : 0;
                dto.NotesCount = noteCounts.TryGetValue(t.TrackerID, out var nCnt) ? nCnt : 0;
                if (assignedByJob.TryGetValue(t.JobID, out var assigned))
                {
                    dto.AssignedInterviewSessionId = assigned.SessionID;
                    dto.AssignedInterviewStatus = assigned.Status;
                    dto.AssignedInterviewScore = assigned.OverallScore;
                }
                return dto;
            }).ToList();

            return new KanbanBoardResponseDto
            {
                Success = true,
                Cards = cardDtos,
                Resumes = userResumes,
                Jobs = jobOptions,
                Config = config,
                Statuses = ColumnDefinitions
            };
        }

        public Task<KanbanOperationResult<KanbanCardDto>> MoveCardAsync(int userId, KanbanMoveRequestDto request)
        {
            return Task.FromResult(KanbanOperationResult<KanbanCardDto>.Fail(
                403,
                "Bảng Kanban tự động chuyển cột theo tiến trình ứng tuyển thực tế, không hỗ trợ chuyển trạng thái thủ công."
            ));
        }

        public Task<KanbanOperationResult<KanbanCardDto>> RollbackLastTransitionAsync(int userId, int trackerId)
        {
            return Task.FromResult(KanbanOperationResult<KanbanCardDto>.Fail(
                403,
                "Bảng Kanban tự động đồng bộ theo tiến trình thực tế, không hỗ trợ hoàn tác thủ công."
            ));
        }

        public async Task<KanbanOperationResult<List<KanbanHistoryItemDto>>> GetHistoryAsync(int userId, int trackerId)
        {
            var tracker = await _context.ApplicationTrackers
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.TrackerID == trackerId);

            if (tracker == null)
            {
                return KanbanOperationResult<List<KanbanHistoryItemDto>>.Fail(404, "Không tìm thấy thẻ theo dõi ứng tuyển.");
            }

            if (tracker.UserID != userId)
            {
                return KanbanOperationResult<List<KanbanHistoryItemDto>>.Fail(403, "Bạn không có quyền xem lịch sử thẻ của người khác.");
            }

            var items = await _context.ApplicationStatusHistories
                .AsNoTracking()
                .Where(h => h.TrackerID == trackerId)
                .OrderByDescending(h => h.ChangedAt)
                .ThenByDescending(h => h.HistoryID)
                .Select(h => new KanbanHistoryItemDto
                {
                    HistoryId = h.HistoryID,
                    FromStatus = h.FromStatus,
                    ToStatus = h.ToStatus,
                    ChangeSource = h.ChangeSource,
                    Note = h.Note,
                    ChangedAt = h.ChangedAt
                })
                .ToListAsync();

            return KanbanOperationResult<List<KanbanHistoryItemDto>>.Ok(items);
        }

        public async Task<KanbanConfigDto> GetOrCreateConfigAsync(int userId)
        {
            var entity = await GetOrCreateConfigEntityAsync(userId);
            return MapToConfigDto(entity);
        }

        public async Task<KanbanOperationResult<KanbanConfigDto>> UpdateConfigAsync(int userId, UpdateKanbanConfigRequestDto request)
        {
            var validModes = new[] { "Flexible", "Strict", "Custom" };
            var mode = validModes.FirstOrDefault(m => m.Equals(request.TransitionMode?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (mode == null)
            {
                return KanbanOperationResult<KanbanConfigDto>.Fail(400, "Chế độ cấu hình chuyển trạng thái không hợp lệ.");
            }

            var entity = await GetOrCreateConfigEntityAsync(userId);
            entity.TransitionMode = mode;
            entity.RequireConfirmOnClosed = request.RequireConfirmOnClosed;
            entity.UpdatedAt = DateTime.Now;

            var matrix = mode == "Custom"
                ? SanitizeTransitionMatrix(request.AllowedTransitions)
                : GetDefaultTransitions(mode);
            entity.AllowedTransitionsJson = JsonConvert.SerializeObject(matrix);

            await _context.SaveChangesAsync();
            return KanbanOperationResult<KanbanConfigDto>.Ok(MapToConfigDto(entity), "Đã lưu cấu hình luồng chuyển trạng thái.");
        }

        public async Task<KanbanOperationResult<KanbanCardDto>> LinkResumeAsync(int userId, KanbanLinkResumeRequestDto request)
        {
            var tracker = await LoadSingleTrackerAsync(request.TrackerId);
            if (tracker == null)
            {
                return KanbanOperationResult<KanbanCardDto>.Fail(404, "Không tìm thấy thẻ theo dõi.");
            }

            if (tracker.UserID != userId)
            {
                return KanbanOperationResult<KanbanCardDto>.Fail(403, "Bạn không có quyền chỉnh sửa thẻ theo dõi này.");
            }

            if (tracker.ApplicationID.HasValue)
            {
                return KanbanOperationResult<KanbanCardDto>.Fail(400, "Đơn này đã nộp chính thức cho nhà tuyển dụng, không thể thay đổi CV đã nộp.");
            }

            if (request.ResumeId.HasValue)
            {
                bool ownsResume = await _context.Resumes.AnyAsync(r => r.ResumeID == request.ResumeId.Value && r.UserID == userId);
                if (!ownsResume)
                {
                    return KanbanOperationResult<KanbanCardDto>.Fail(403, "CV được chọn không tồn tại hoặc không thuộc quyền sở hữu của bạn.");
                }
            }

            tracker.ResumeID = request.ResumeId;
            tracker.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            var reloaded = await LoadSingleTrackerAsync(tracker.TrackerID);
            return KanbanOperationResult<KanbanCardDto>.Ok(MapToCardDto(reloaded!), "Đã cập nhật CV liên kết cho thẻ theo dõi.");
        }

        public async Task<KanbanOperationResult<KanbanCardDto>> UpdateNoteAsync(int userId, KanbanUpdateNoteRequestDto request)
        {
            var tracker = await LoadSingleTrackerAsync(request.TrackerId);
            if (tracker == null)
            {
                return KanbanOperationResult<KanbanCardDto>.Fail(404, "Không tìm thấy thẻ theo dõi.");
            }

            if (tracker.UserID != userId)
            {
                return KanbanOperationResult<KanbanCardDto>.Fail(403, "Bạn không có quyền chỉnh sửa ghi chú của thẻ này.");
            }

            string? trimmedNote = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            if (trimmedNote != null && trimmedNote.Length > 2000)
            {
                trimmedNote = trimmedNote.Substring(0, 2000);
            }

            tracker.Notes = trimmedNote;
            tracker.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            var reloaded = await LoadSingleTrackerAsync(tracker.TrackerID);
            return KanbanOperationResult<KanbanCardDto>.Ok(MapToCardDto(reloaded!), "Đã lưu ghi chú ứng tuyển.");
        }

        private async Task<UserKanbanConfig> GetOrCreateConfigEntityAsync(int userId)
        {
            var existing = await _context.UserKanbanConfigs.FirstOrDefaultAsync(c => c.UserID == userId);
            if (existing != null) return existing;

            var created = new UserKanbanConfig
            {
                UserID = userId,
                TransitionMode = "Flexible",
                AllowedTransitionsJson = JsonConvert.SerializeObject(GetDefaultTransitions("Flexible")),
                RequireConfirmOnClosed = true,
                UpdatedAt = DateTime.Now
            };
            _context.UserKanbanConfigs.Add(created);
            await _context.SaveChangesAsync();
            return created;
        }

        private Task<ApplicationTracker?> LoadSingleTrackerAsync(int trackerId)
        {
            return _context.ApplicationTrackers
                .Include(t => t.Job)
                    .ThenInclude(j => j.Company)
                .Include(t => t.Resume)
                .Include(t => t.Application)
                    .ThenInclude(a => a!.InterviewSchedule)
                .Include(t => t.Application)
                    .ThenInclude(a => a!.JobOffer)
                .Include(t => t.StatusHistories)
                .FirstOrDefaultAsync(t => t.TrackerID == trackerId);
        }

        private static KanbanConfigDto MapToConfigDto(UserKanbanConfig entity)
        {
            return new KanbanConfigDto
            {
                TransitionMode = entity.TransitionMode,
                AllowedTransitions = ResolveAllowedMatrix(entity),
                RequireConfirmOnClosed = entity.RequireConfirmOnClosed
            };
        }

        private static KanbanCardDto MapToCardDto(ApplicationTracker t)
        {
            var schedule = t.Application?.InterviewSchedule;
            var offer = t.Application?.JobOffer;

            return new KanbanCardDto
            {
                TrackerId = t.TrackerID,
                JobId = t.JobID,
                JobTitle = t.Job?.Title ?? $"Tin tuyển dụng #{t.JobID}",
                CompanyName = t.Job?.Company?.Name ?? "Doanh nghiệp",
                CompanyLogoUrl = t.Job?.Company?.LogoUrl,
                Salary = t.Job?.Salary,
                Location = t.Job?.Location ?? t.Job?.Company?.Address,
                Deadline = t.Job?.Deadline,
                ResumeId = t.ResumeID,
                ResumeTitle = t.Resume?.Title,
                ApplicationId = t.ApplicationID,
                OfficialStatus = t.Application?.Status,
                KanbanStatus = t.KanbanStatus,
                SortOrder = t.SortOrder,
                Notes = t.Notes,
                AppliedAt = t.Application?.AppliedAt,
                UpdatedAt = t.UpdatedAt,
                HistoryCount = t.StatusHistories?.Count ?? 0,
                CanRollback = t.StatusHistories != null && t.StatusHistories.Any(h => h.FromStatus != null),
                InterviewSchedule = schedule == null ? null : new KanbanInterviewScheduleDto
                {
                    InterviewTime = schedule.InterviewTime,
                    LocationType = schedule.LocationType,
                    Location = schedule.Location,
                    Notes = schedule.Notes
                },
                JobOffer = offer == null ? null : new KanbanJobOfferDto
                {
                    Salary = offer.Salary,
                    StartDate = offer.StartDate,
                    WorkLocation = offer.WorkLocation,
                    Notes = offer.Notes,
                    Status = offer.Status
                }
            };
        }
    }
}
