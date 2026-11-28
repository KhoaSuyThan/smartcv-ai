using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace DoAnCS.Models.Dtos
{
    public class ExternalChannelStatusDto
    {
        public bool EmailConfigured { get; set; }
        public List<string> AllowedChannels { get; set; } = new() { "None" };
        public string Notice { get; set; } = string.Empty;
    }

    public class InterviewEventDto
    {
        public int EventId { get; set; }
        public int? TrackerId { get; set; }
        public int? SourceScheduleId { get; set; }
        public string SourceType { get; set; } = "Personal";
        public int JobId { get; set; }
        public string JobTitle { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string? CustomJobTitle { get; set; }
        public string? CustomCompanyName { get; set; }
        public string? CompanyLogoUrl { get; set; }
        public int? ResumeId { get; set; }
        public string? ResumeTitle { get; set; }
        public string PracticeUrl { get; set; } = "/Interview/Practice";
        public int PracticeSessionCount { get; set; }
        public string Title { get; set; } = string.Empty;
        public int RoundNumber { get; set; }
        public DateTime ScheduledAtUtc { get; set; }
        public string LocalDateTimeIso { get; set; } = string.Empty;
        public int DurationMinutes { get; set; }
        public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
        public string TimeZoneOffsetLabel { get; set; } = "UTC+07:00";
        public string LocationType { get; set; } = "Online";
        public string? Location { get; set; }
        public string? ContactPhone { get; set; }
        public string? InterviewerName { get; set; }
        public string? PreparationNotes { get; set; }
        public string Status { get; set; } = "Scheduled";
        public bool ReminderEnabled { get; set; }
        public int ReminderMinutesBefore { get; set; }
        public DateTime? ReminderSentAtUtc { get; set; }
        public string ExternalReminderChannel { get; set; } = "None";
        public bool ExternalReminderConsent { get; set; }
        public DateTime? ExternalConsentAtUtc { get; set; }
        public int NoteCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CreateInterviewEventRequestDto
    {
        public int? TrackerId { get; set; }

        [MaxLength(200)]
        public string? CustomJobTitle { get; set; }

        [MaxLength(200)]
        public string? CustomCompanyName { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Range(1, 20)]
        public int RoundNumber { get; set; } = 1;

        [Required]
        [MaxLength(40)]
        public string LocalDateTime { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";

        [Range(15, 480)]
        public int DurationMinutes { get; set; } = 60;

        [Required]
        [MaxLength(20)]
        public string LocationType { get; set; } = "Online";

        [MaxLength(500)]
        public string? Location { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập số điện thoại liên hệ.")]
        [MaxLength(30)]
        public string ContactPhone { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? InterviewerName { get; set; }

        [MaxLength(4000)]
        public string? PreparationNotes { get; set; }

        public bool ReminderEnabled { get; set; } = true;

        [Range(5, 43200)]
        public int ReminderMinutesBefore { get; set; } = 1440;

        [MaxLength(20)]
        public string ExternalReminderChannel { get; set; } = "None";

        public bool ExternalReminderConsent { get; set; } = false;
    }

    public class UpdateInterviewEventRequestDto
    {
        [MaxLength(200)]
        public string? CustomJobTitle { get; set; }

        [MaxLength(200)]
        public string? CustomCompanyName { get; set; }

        [MaxLength(200)]
        public string? Title { get; set; }

        [Range(1, 20)]
        public int? RoundNumber { get; set; }

        [MaxLength(40)]
        public string? LocalDateTime { get; set; }

        [MaxLength(100)]
        public string? TimeZoneId { get; set; }

        [Range(15, 480)]
        public int? DurationMinutes { get; set; }

        [MaxLength(20)]
        public string? LocationType { get; set; }

        [MaxLength(500)]
        public string? Location { get; set; }

        [MaxLength(30)]
        public string? ContactPhone { get; set; }

        [MaxLength(150)]
        public string? InterviewerName { get; set; }

        [MaxLength(4000)]
        public string? PreparationNotes { get; set; }

        [MaxLength(20)]
        public string? Status { get; set; }

        public bool ReminderEnabled { get; set; } = true;

        [Range(5, 43200)]
        public int ReminderMinutesBefore { get; set; } = 1440;

        [MaxLength(20)]
        public string ExternalReminderChannel { get; set; } = "None";

        public bool ExternalReminderConsent { get; set; } = false;
    }

    public class ToggleReminderRequestDto
    {
        public bool ReminderEnabled { get; set; }
        public int? ReminderMinutesBefore { get; set; }
    }

    public class RecruitmentNoteDto
    {
        public int NoteId { get; set; }
        public int TrackerId { get; set; }
        public int? EventId { get; set; }
        public string? EventTitle { get; set; }
        public int JobId { get; set; }
        public string JobTitle { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Category { get; set; } = "General";
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public bool IsPinned { get; set; }
        public bool IsPrivate { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CreateRecruitmentNoteRequestDto
    {
        [Range(1, int.MaxValue)]
        public int TrackerId { get; set; }

        public int? EventId { get; set; }

        [Required]
        [MaxLength(30)]
        public string Category { get; set; } = "General";

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [MaxLength(5000)]
        public string Content { get; set; } = string.Empty;

        public bool IsPinned { get; set; } = false;

        public bool IsPrivate { get; set; } = true;
    }

    public class UpdateRecruitmentNoteRequestDto
    {
        public int? EventId { get; set; }

        [Required]
        [MaxLength(30)]
        public string Category { get; set; } = "General";

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [MaxLength(5000)]
        public string Content { get; set; } = string.Empty;

        public bool IsPinned { get; set; } = false;

        public bool IsPrivate { get; set; } = true;
    }

    public class InterviewTrackerOptionDto
    {
        public int TrackerId { get; set; }
        public int JobId { get; set; }
        public string JobTitle { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public int? ResumeId { get; set; }
        public string? ResumeTitle { get; set; }
        public string KanbanStatus { get; set; } = string.Empty;
        public string PracticeUrl { get; set; } = "/Interview/Practice";
        public int PracticeSessionCount { get; set; }
    }

    public class InterviewScheduleOverviewDto
    {
        public bool Success { get; set; } = true;
        public List<InterviewEventDto> Events { get; set; } = new();
        public List<InterviewTrackerOptionDto> Trackers { get; set; } = new();
        public ExternalChannelStatusDto ChannelStatus { get; set; } = new();
    }
}
