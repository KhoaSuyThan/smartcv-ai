using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Khởi tạo Schema CSDL idempotent và đồng bộ dữ liệu lịch phỏng vấn ban đầu
    /// từ InterviewSchedules sang CandidateInterviewEvents (SMARTCV-21).
    /// </summary>
    public static class InterviewScheduleDatabaseInitializer
    {
        public static async Task EnsureSchemaAndSeedAsync(AppDbContext context)
        {
            await context.Database.ExecuteSqlRawAsync(@"
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'CandidateInterviewEvents')
                BEGIN
                    CREATE TABLE CandidateInterviewEvents (
                        EventID INT PRIMARY KEY IDENTITY(1,1),
                        UserID INT NOT NULL,
                        TrackerID INT NULL,
                        CustomJobTitle NVARCHAR(200) NULL,
                        CustomCompanyName NVARCHAR(200) NULL,
                        SourceScheduleID INT NULL,
                        SourceType NVARCHAR(20) NOT NULL CONSTRAINT DF_CandidateInterviewEvents_SourceType DEFAULT 'Personal',
                        Title NVARCHAR(200) NOT NULL,
                        RoundNumber INT NOT NULL CONSTRAINT DF_CandidateInterviewEvents_RoundNumber DEFAULT 1,
                        ScheduledAtUtc DATETIME2 NOT NULL,
                        DurationMinutes INT NOT NULL CONSTRAINT DF_CandidateInterviewEvents_DurationMinutes DEFAULT 60,
                        TimeZoneId NVARCHAR(100) NOT NULL CONSTRAINT DF_CandidateInterviewEvents_TimeZoneId DEFAULT 'Asia/Ho_Chi_Minh',
                        LocationType NVARCHAR(20) NOT NULL CONSTRAINT DF_CandidateInterviewEvents_LocationType DEFAULT 'Online',
                        Location NVARCHAR(500) NULL,
                        ContactPhone NVARCHAR(30) NULL,
                        InterviewerName NVARCHAR(150) NULL,
                        PreparationNotes NVARCHAR(MAX) NULL,
                        Status NVARCHAR(20) NOT NULL CONSTRAINT DF_CandidateInterviewEvents_Status DEFAULT 'Scheduled',
                        ReminderEnabled BIT NOT NULL CONSTRAINT DF_CandidateInterviewEvents_ReminderEnabled DEFAULT 1,
                        ReminderMinutesBefore INT NOT NULL CONSTRAINT DF_CandidateInterviewEvents_ReminderMinutesBefore DEFAULT 1440,
                        ReminderSentAtUtc DATETIME2 NULL,
                        ExternalReminderChannel NVARCHAR(20) NOT NULL CONSTRAINT DF_CandidateInterviewEvents_ExternalChannel DEFAULT 'None',
                        ExternalReminderConsent BIT NOT NULL CONSTRAINT DF_CandidateInterviewEvents_ExternalConsent DEFAULT 0,
                        ExternalConsentAtUtc DATETIME2 NULL,
                        ExternalReminderSentAtUtc DATETIME2 NULL,
                        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_CandidateInterviewEvents_CreatedAt DEFAULT GETUTCDATE(),
                        UpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_CandidateInterviewEvents_UpdatedAt DEFAULT GETUTCDATE(),
                        CONSTRAINT FK_CandidateInterviewEvents_Trackers FOREIGN KEY (TrackerID) REFERENCES ApplicationTrackers(TrackerID) ON DELETE CASCADE,
                        CONSTRAINT FK_CandidateInterviewEvents_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION,
                        CONSTRAINT FK_CandidateInterviewEvents_InterviewSchedules FOREIGN KEY (SourceScheduleID) REFERENCES InterviewSchedules(ScheduleID) ON DELETE NO ACTION
                    );

                    CREATE INDEX IX_CandidateInterviewEvents_User_ScheduledAtUtc ON CandidateInterviewEvents(UserID, ScheduledAtUtc);
                    CREATE INDEX IX_CandidateInterviewEvents_TrackerID ON CandidateInterviewEvents(TrackerID);
                    CREATE INDEX IX_CandidateInterviewEvents_ReminderScan ON CandidateInterviewEvents(Status, ReminderEnabled, ScheduledAtUtc);
                    CREATE UNIQUE INDEX UX_CandidateInterviewEvents_User_SourceSchedule ON CandidateInterviewEvents(UserID, SourceScheduleID) WHERE SourceScheduleID IS NOT NULL;
                END
                ELSE
                BEGIN
                    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('CandidateInterviewEvents') AND name = 'TrackerID' AND is_nullable = 0)
                        ALTER TABLE CandidateInterviewEvents ALTER COLUMN TrackerID INT NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('CandidateInterviewEvents') AND name = 'CustomJobTitle')
                        ALTER TABLE CandidateInterviewEvents ADD CustomJobTitle NVARCHAR(200) NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('CandidateInterviewEvents') AND name = 'CustomCompanyName')
                        ALTER TABLE CandidateInterviewEvents ADD CustomCompanyName NVARCHAR(200) NULL;
                    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('CandidateInterviewEvents') AND name = 'ContactPhone')
                        ALTER TABLE CandidateInterviewEvents ADD ContactPhone NVARCHAR(30) NULL;
                END

                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'RecruitmentNotes')
                BEGIN
                    CREATE TABLE RecruitmentNotes (
                        NoteID INT PRIMARY KEY IDENTITY(1,1),
                        UserID INT NOT NULL,
                        TrackerID INT NOT NULL,
                        EventID INT NULL,
                        Category NVARCHAR(30) NOT NULL CONSTRAINT DF_RecruitmentNotes_Category DEFAULT 'General',
                        Title NVARCHAR(200) NOT NULL,
                        Content NVARCHAR(MAX) NOT NULL,
                        IsPinned BIT NOT NULL CONSTRAINT DF_RecruitmentNotes_IsPinned DEFAULT 0,
                        IsPrivate BIT NOT NULL CONSTRAINT DF_RecruitmentNotes_IsPrivate DEFAULT 1,
                        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_RecruitmentNotes_CreatedAt DEFAULT GETUTCDATE(),
                        UpdatedAt DATETIME2 NOT NULL CONSTRAINT DF_RecruitmentNotes_UpdatedAt DEFAULT GETUTCDATE(),
                        CONSTRAINT FK_RecruitmentNotes_Trackers FOREIGN KEY (TrackerID) REFERENCES ApplicationTrackers(TrackerID) ON DELETE CASCADE,
                        CONSTRAINT FK_RecruitmentNotes_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION,
                        CONSTRAINT FK_RecruitmentNotes_Events FOREIGN KEY (EventID) REFERENCES CandidateInterviewEvents(EventID) ON DELETE NO ACTION
                    );

                    CREATE INDEX IX_RecruitmentNotes_User_Tracker ON RecruitmentNotes(UserID, TrackerID, IsPinned DESC, UpdatedAt DESC);
                END
            ");

            // Đồng bộ 1 lần các lịch phỏng vấn hiện có do nhà tuyển dụng đặt vào CandidateInterviewEvents
            var existingSyncedIds = (await context.CandidateInterviewEvents
                .AsNoTracking()
                .Where(e => e.SourceScheduleID != null)
                .Select(e => e.SourceScheduleID!.Value)
                .ToListAsync())
                .ToHashSet();

            var recruiterSchedules = await context.InterviewSchedules
                .AsNoTracking()
                .Include(s => s.Application)
                    .ThenInclude(a => a.Job)
                .ToListAsync();

            if (!recruiterSchedules.Any())
            {
                return;
            }

            var trackersByAppId = (await context.ApplicationTrackers
                .AsNoTracking()
                .Where(t => t.ApplicationID != null)
                .ToListAsync())
                .GroupBy(t => t.ApplicationID!.Value)
                .ToDictionary(g => g.Key, g => g.First());

            var vnTimeZone = InterviewScheduleService.ResolveTimeZone("Asia/Ho_Chi_Minh");
            var newEvents = new List<CandidateInterviewEvent>();

            foreach (var schedule in recruiterSchedules)
            {
                if (existingSyncedIds.Contains(schedule.ScheduleID)) continue;
                if (!trackersByAppId.TryGetValue(schedule.ApplicationID, out var tracker)) continue;

                var unspecifiedLocal = DateTime.SpecifyKind(schedule.InterviewTime, DateTimeKind.Unspecified);
                var utcTime = TimeZoneInfo.ConvertTimeToUtc(unspecifiedLocal, vnTimeZone);
                var jobTitle = schedule.Application?.Job?.Title ?? "Phỏng vấn tuyển dụng";

                newEvents.Add(new CandidateInterviewEvent
                {
                    UserID = tracker.UserID,
                    TrackerID = tracker.TrackerID,
                    SourceScheduleID = schedule.ScheduleID,
                    SourceType = "Recruiter",
                    Title = $"Phỏng vấn từ NTD - {jobTitle}",
                    RoundNumber = 1,
                    ScheduledAtUtc = utcTime,
                    DurationMinutes = 60,
                    TimeZoneId = "Asia/Ho_Chi_Minh",
                    LocationType = InterviewScheduleService.NormalizeLocationType(schedule.LocationType),
                    Location = schedule.Location,
                    PreparationNotes = schedule.Notes,
                    Status = utcTime < DateTime.UtcNow.AddHours(-2) ? "Completed" : "Scheduled",
                    ReminderEnabled = true,
                    ReminderMinutesBefore = 60,
                    ExternalReminderChannel = "None",
                    ExternalReminderConsent = false,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
                existingSyncedIds.Add(schedule.ScheduleID);
            }

            if (newEvents.Any())
            {
                context.CandidateInterviewEvents.AddRange(newEvents);
                await context.SaveChangesAsync();
                Console.WriteLine($"[Interview Schedule DB] Đã đồng bộ {newEvents.Count} lịch phỏng vấn từ nhà tuyển dụng.");
            }
        }
    }
}
