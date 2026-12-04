-- ============================================================================
-- SCRIPT MIGRATION: SMARTCV-21 - LỊCH PHỎNG VẤN & GHI CHÚ TUYỂN DỤNG
-- Ngày cập nhật: 2026-11-24
-- Tác vụ: Tạo 2 bảng CandidateInterviewEvents và RecruitmentNotes (Idempotent)
-- Đảm bảo tránh lỗi Multiple Cascade Paths trên SQL Server
-- ============================================================================

USE DoAnWebCS;
GO

SET QUOTED_IDENTIFIER ON;
GO

-- 1. Bảng Lịch phỏng vấn & nhắc hẹn cá nhân của ứng viên (CandidateInterviewEvents)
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
    PRINT 'Đã tạo bảng CandidateInterviewEvents và các chỉ mục.';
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
GO

-- 2. Bảng Ghi chú tuyển dụng có cấu trúc & riêng tư (RecruitmentNotes)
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
    PRINT 'Đã tạo bảng RecruitmentNotes và chỉ mục.';
END
GO

PRINT 'Hoàn tất migration SMARTCV-21 thành công!';
GO
