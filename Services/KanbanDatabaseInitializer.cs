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
    /// Khởi tạo Schema CSDL idempotent và đồng bộ dữ liệu ban đầu từ Applications & SavedJobs
    /// sang hệ thống Bảng Kanban theo dõi ứng tuyển (SMARTCV-19).
    /// </summary>
    public static class KanbanDatabaseInitializer
    {
        public static async Task EnsureSchemaAndSeedAsync(AppDbContext context)
        {
            // 1. Tạo 3 bảng, khóa ngoại và chỉ mục an toàn (Idempotent DDL)
            await context.Database.ExecuteSqlRawAsync(@"
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ApplicationTrackers')
                BEGIN
                    CREATE TABLE ApplicationTrackers (
                        TrackerID INT PRIMARY KEY IDENTITY(1,1),
                        UserID INT NOT NULL,
                        JobID INT NOT NULL,
                        ResumeID INT NULL,
                        ApplicationID INT NULL,
                        KanbanStatus NVARCHAR(30) NOT NULL CONSTRAINT DF_ApplicationTrackers_KanbanStatus DEFAULT 'Interested',
                        LastSyncedOfficialStatus NVARCHAR(50) NULL,
                        SortOrder INT NOT NULL CONSTRAINT DF_ApplicationTrackers_SortOrder DEFAULT 0,
                        Notes NVARCHAR(MAX) NULL,
                        CreatedAt DATETIME NOT NULL CONSTRAINT DF_ApplicationTrackers_CreatedAt DEFAULT GETDATE(),
                        UpdatedAt DATETIME NOT NULL CONSTRAINT DF_ApplicationTrackers_UpdatedAt DEFAULT GETDATE(),
                        CONSTRAINT FK_ApplicationTrackers_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
                        CONSTRAINT FK_ApplicationTrackers_Jobs FOREIGN KEY (JobID) REFERENCES Jobs(JobID) ON DELETE NO ACTION,
                        CONSTRAINT FK_ApplicationTrackers_Resumes FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE NO ACTION,
                        CONSTRAINT FK_ApplicationTrackers_Applications FOREIGN KEY (ApplicationID) REFERENCES Applications(ApplicationID) ON DELETE NO ACTION,
                        CONSTRAINT UQ_ApplicationTrackers_User_Job UNIQUE (UserID, JobID)
                    );
                    CREATE INDEX IX_ApplicationTrackers_User_Status ON ApplicationTrackers(UserID, KanbanStatus);
                    CREATE INDEX IX_ApplicationTrackers_ApplicationID ON ApplicationTrackers(ApplicationID);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ApplicationStatusHistories')
                BEGIN
                    CREATE TABLE ApplicationStatusHistories (
                        HistoryID INT PRIMARY KEY IDENTITY(1,1),
                        TrackerID INT NOT NULL,
                        UserID INT NOT NULL,
                        FromStatus NVARCHAR(30) NULL,
                        ToStatus NVARCHAR(30) NOT NULL,
                        ChangeSource NVARCHAR(30) NOT NULL CONSTRAINT DF_ApplicationStatusHistories_ChangeSource DEFAULT 'KanbanDrag',
                        Note NVARCHAR(500) NULL,
                        ChangedAt DATETIME NOT NULL CONSTRAINT DF_ApplicationStatusHistories_ChangedAt DEFAULT GETDATE(),
                        CONSTRAINT FK_ApplicationStatusHistories_Trackers FOREIGN KEY (TrackerID) REFERENCES ApplicationTrackers(TrackerID) ON DELETE CASCADE,
                        CONSTRAINT FK_ApplicationStatusHistories_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION
                    );
                    CREATE INDEX IX_ApplicationStatusHistories_Tracker_ChangedAt ON ApplicationStatusHistories(TrackerID, ChangedAt DESC);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'UserKanbanConfigs')
                BEGIN
                    CREATE TABLE UserKanbanConfigs (
                        ConfigID INT PRIMARY KEY IDENTITY(1,1),
                        UserID INT NOT NULL,
                        TransitionMode NVARCHAR(30) NOT NULL CONSTRAINT DF_UserKanbanConfigs_TransitionMode DEFAULT 'Flexible',
                        AllowedTransitionsJson NVARCHAR(MAX) NOT NULL CONSTRAINT DF_UserKanbanConfigs_AllowedTransitionsJson DEFAULT (CHAR(123) + CHAR(125)),
                        RequireConfirmOnClosed BIT NOT NULL CONSTRAINT DF_UserKanbanConfigs_RequireConfirm DEFAULT 1,
                        UpdatedAt DATETIME NOT NULL CONSTRAINT DF_UserKanbanConfigs_UpdatedAt DEFAULT GETDATE(),
                        CONSTRAINT FK_UserKanbanConfigs_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
                        CONSTRAINT UQ_UserKanbanConfigs_UserID UNIQUE (UserID)
                    );
                END
            ");

            // 2. Đồng bộ tự động các đơn ứng tuyển & việc làm đã lưu hiện có cho tất cả người dùng (Idempotent)
            var existingPairs = (await context.ApplicationTrackers
                .AsNoTracking()
                .Select(t => new { t.UserID, t.JobID })
                .ToListAsync())
                .Select(x => (x.UserID, x.JobID))
                .ToHashSet();

            var apps = await context.Applications
                .AsNoTracking()
                .OrderByDescending(a => a.AppliedAt)
                .ThenByDescending(a => a.ApplicationID)
                .Select(a => new
                {
                    a.ApplicationID,
                    a.JobID,
                    a.ResumeID,
                    a.Status,
                    a.AppliedAt,
                    UserID = a.Resume.UserID
                })
                .ToListAsync();

            var newTrackers = new List<ApplicationTracker>();

            foreach (var group in apps.GroupBy(a => new { a.UserID, a.JobID }))
            {
                var key = (group.Key.UserID, group.Key.JobID);
                if (existingPairs.Contains(key)) continue;

                var latestApp = group.First();
                string initialStatus = ApplicationKanbanService.MapOfficialStatusToKanban(latestApp.Status);

                var tracker = new ApplicationTracker
                {
                    UserID = key.UserID,
                    JobID = key.JobID,
                    ResumeID = latestApp.ResumeID,
                    ApplicationID = latestApp.ApplicationID,
                    KanbanStatus = initialStatus,
                    LastSyncedOfficialStatus = latestApp.Status,
                    SortOrder = 0,
                    CreatedAt = latestApp.AppliedAt,
                    UpdatedAt = latestApp.AppliedAt
                };
                tracker.StatusHistories.Add(new ApplicationStatusHistory
                {
                    UserID = key.UserID,
                    FromStatus = null,
                    ToStatus = initialStatus,
                    ChangeSource = "SystemSync",
                    Note = "Khởi tạo đồng bộ từ hồ sơ đã ứng tuyển",
                    ChangedAt = latestApp.AppliedAt
                });

                newTrackers.Add(tracker);
                existingPairs.Add(key);
            }

            var hasSavedJobsTable = await context.Database
                .SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('SavedJobs', 'U') IS NOT NULL THEN 1 ELSE 0 END AS Value")
                .FirstOrDefaultAsync() == 1;

            if (hasSavedJobsTable)
            {
                var savedJobs = await context.SavedJobs
                    .AsNoTracking()
                    .OrderByDescending(s => s.SavedAt)
                    .ToListAsync();

                foreach (var saved in savedJobs)
                {
                    var key = (saved.UserId, saved.JobId);
                    if (existingPairs.Contains(key)) continue;

                    var tracker = new ApplicationTracker
                    {
                        UserID = key.UserId,
                        JobID = key.JobId,
                        KanbanStatus = "Interested",
                        SortOrder = 0,
                        CreatedAt = saved.SavedAt,
                        UpdatedAt = saved.SavedAt
                    };
                    tracker.StatusHistories.Add(new ApplicationStatusHistory
                    {
                        UserID = key.UserId,
                        FromStatus = null,
                        ToStatus = "Interested",
                        ChangeSource = "SystemSync",
                        Note = "Khởi tạo đồng bộ từ danh sách việc làm đã lưu",
                        ChangedAt = saved.SavedAt
                    });

                    newTrackers.Add(tracker);
                    existingPairs.Add(key);
                }
            }

            if (newTrackers.Any())
            {
                context.ApplicationTrackers.AddRange(newTrackers);
                await context.SaveChangesAsync();
                Console.WriteLine($"[Kanban DB] Đã khởi tạo đồng bộ {newTrackers.Count} thẻ theo dõi ứng tuyển ban đầu.");
            }
        }
    }
}
