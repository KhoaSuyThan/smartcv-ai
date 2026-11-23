-- ============================================================================
-- SCRIPT MIGRATION: SMARTCV-19 - BẢNG KANBAN THEO DÕI ỨNG TUYỂN
-- Ngày cập nhật: 2026-11-22
-- Tác vụ: Tạo 3 bảng ApplicationTrackers, ApplicationStatusHistories, UserKanbanConfigs
-- Đảm bảo idempotent và tránh lỗi Multiple Cascade Paths trên SQL Server
-- ============================================================================

USE DoAnWebCS;
GO

-- 1. Bảng thẻ theo dõi ứng tuyển trên Kanban (ApplicationTrackers)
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
    PRINT 'Đã tạo bảng ApplicationTrackers và các chỉ mục.';
END
GO

-- 2. Bảng lịch sử chuyển trạng thái & hoàn tác (ApplicationStatusHistories)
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
    PRINT 'Đã tạo bảng ApplicationStatusHistories và chỉ mục.';
END
GO

-- 3. Bảng cấu hình luồng chuyển trạng thái Kanban theo User (UserKanbanConfigs)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'UserKanbanConfigs')
BEGIN
    CREATE TABLE UserKanbanConfigs (
        ConfigID INT PRIMARY KEY IDENTITY(1,1),
        UserID INT NOT NULL,
        TransitionMode NVARCHAR(30) NOT NULL CONSTRAINT DF_UserKanbanConfigs_TransitionMode DEFAULT 'Flexible',
        AllowedTransitionsJson NVARCHAR(MAX) NOT NULL CONSTRAINT DF_UserKanbanConfigs_AllowedTransitionsJson DEFAULT '{}',
        RequireConfirmOnClosed BIT NOT NULL CONSTRAINT DF_UserKanbanConfigs_RequireConfirm DEFAULT 1,
        UpdatedAt DATETIME NOT NULL CONSTRAINT DF_UserKanbanConfigs_UpdatedAt DEFAULT GETDATE(),
        CONSTRAINT FK_UserKanbanConfigs_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
        CONSTRAINT UQ_UserKanbanConfigs_UserID UNIQUE (UserID)
    );
    PRINT 'Đã tạo bảng UserKanbanConfigs.';
END
GO

PRINT 'Hoàn tất migration SMARTCV-19 thành công!';
GO
