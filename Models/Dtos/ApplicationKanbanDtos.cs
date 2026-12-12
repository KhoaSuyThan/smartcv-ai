using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace DoAnCS.Models.Dtos
{
    public class KanbanColumnMetaDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string ShortLabel { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public class KanbanFilterOptionDto
    {
        public int Id { get; set; }
        public string Label { get; set; } = string.Empty;
        public string? SubLabel { get; set; }
    }

    public class KanbanInterviewScheduleDto
    {
        public DateTime InterviewTime { get; set; }
        public string LocationType { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string? Notes { get; set; }
    }

    public class KanbanJobOfferDto
    {
        public string Salary { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public string? WorkLocation { get; set; }
        public string? Notes { get; set; }
        public string Status { get; set; } = "Pending";
    }

    public class KanbanCardDto
    {
        public int TrackerId { get; set; }
        public int JobId { get; set; }
        public string JobTitle { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string? CompanyLogoUrl { get; set; }
        public string? Salary { get; set; }
        public string? Location { get; set; }
        public DateTime? Deadline { get; set; }
        public int? ResumeId { get; set; }
        public string? ResumeTitle { get; set; }
        public int? ApplicationId { get; set; }
        public string? OfficialStatus { get; set; }
        public string KanbanStatus { get; set; } = "Interested";
        public int SortOrder { get; set; }
        public string? Notes { get; set; }
        public DateTime? AppliedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public int HistoryCount { get; set; }
        public bool CanRollback { get; set; }
        public int UpcomingInterviewCount { get; set; }
        public int NotesCount { get; set; }
        public KanbanInterviewScheduleDto? InterviewSchedule { get; set; }
        public KanbanJobOfferDto? JobOffer { get; set; }
        public int? AssignedInterviewSessionId { get; set; }
        public int? AssignedInterviewStatus { get; set; }
        public int? AssignedInterviewScore { get; set; }
    }

    public class KanbanConfigDto
    {
        public string TransitionMode { get; set; } = "Flexible";
        public Dictionary<string, List<string>> AllowedTransitions { get; set; } = new();
        public bool RequireConfirmOnClosed { get; set; } = true;
    }

    public class KanbanBoardResponseDto
    {
        public bool Success { get; set; } = true;
        public string? Message { get; set; }
        public List<KanbanCardDto> Cards { get; set; } = new();
        public List<KanbanFilterOptionDto> Resumes { get; set; } = new();
        public List<KanbanFilterOptionDto> Jobs { get; set; } = new();
        public KanbanConfigDto Config { get; set; } = new();
        public List<KanbanColumnMetaDto> Statuses { get; set; } = new();
    }

    public class KanbanMoveRequestDto
    {
        [Range(1, int.MaxValue)]
        public int TrackerId { get; set; }

        [Required]
        [MaxLength(30)]
        public string TargetStatus { get; set; } = string.Empty;

        public int? TargetSortOrder { get; set; }

        [MaxLength(30)]
        public string? ChangeSource { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }
    }

    public class KanbanRollbackRequestDto
    {
        [Range(1, int.MaxValue)]
        public int TrackerId { get; set; }
    }

    public class UpdateKanbanConfigRequestDto
    {
        [Required]
        [MaxLength(30)]
        public string TransitionMode { get; set; } = "Flexible";

        public Dictionary<string, List<string>>? AllowedTransitions { get; set; }

        public bool RequireConfirmOnClosed { get; set; } = true;
    }

    public class KanbanLinkResumeRequestDto
    {
        [Range(1, int.MaxValue)]
        public int TrackerId { get; set; }

        public int? ResumeId { get; set; }
    }

    public class KanbanUpdateNoteRequestDto
    {
        [Range(1, int.MaxValue)]
        public int TrackerId { get; set; }

        [MaxLength(2000)]
        public string? Notes { get; set; }
    }

    public class KanbanHistoryItemDto
    {
        public int HistoryId { get; set; }
        public string? FromStatus { get; set; }
        public string ToStatus { get; set; } = string.Empty;
        public string ChangeSource { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTime ChangedAt { get; set; }
    }
}
