USE master;
GO

-- 1. XÓA VÀ TẠO MỚI DATABASE (Đảm bảo môi trường sạch)
IF EXISTS (SELECT * FROM sys.databases WHERE name = 'DoAnWebCS')
BEGIN
    ALTER DATABASE DoAnWebCS SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE DoAnWebCS;
END
GO

CREATE DATABASE DoAnWebCS;
GO

USE DoAnWebCS;
GO

-- 1. Thông tin công ty
CREATE TABLE Companies (
    CompanyID INT PRIMARY KEY IDENTITY(1,1),
    Name NVARCHAR(255) NOT NULL,
    LogoUrl NVARCHAR(500),
    Website NVARCHAR(255),
    Description NVARCHAR(MAX),
    Address NVARCHAR(500),
    Industry NVARCHAR(100), -- Ngành nghề (IT, Marketing,...)
    TaxCode NVARCHAR(MAX),
    CreatedAt DATETIME DEFAULT GETDATE()
);

-- 2. BẢNG MẪU CV (Lưu trữ cấu trúc giao diện)
CREATE TABLE Templates (
    TemplateID INT PRIMARY KEY IDENTITY(1,1),
    Name NVARCHAR(50) NOT NULL,
    HtmlContent NVARCHAR(MAX),
    CssContent NVARCHAR(MAX),
    PreviewImageUrl NVARCHAR(500),
	IsProOnly BIT NOT NULL DEFAULT 0,
    IsActive BIT DEFAULT 1,
	Category NVARCHAR(MAX) NULL
);

-- 3. HỆ THỐNG KỸ NĂNG VÀ VIỆC LÀM (Phục vụ Matching AI)
CREATE TABLE Skills (
    SkillID INT PRIMARY KEY IDENTITY(1,1),
    SkillName NVARCHAR(100) UNIQUE NOT NULL
);
-- 4. Tạo bảng GeminiConfigs
CREATE TABLE [GeminiConfigs] (
    [Id] int NOT NULL,
    [ApiKey] nvarchar(max) NULL,
    [GroqApiKey] nvarchar(max) NULL,
    [DeepSeekApiKey] nvarchar(max) NULL,
    [GrokApiKey] nvarchar(max) NULL,
    [ClaudeApiKey] nvarchar(max) NULL,
    [ModelName] nvarchar(max) NOT NULL DEFAULT 'gemini::gemini-3.5-flash-lite',
    [Temperature] float NOT NULL DEFAULT 0.7,
    [MaxOutputTokens] int NOT NULL DEFAULT 2048,
    [SystemInstruction] nvarchar(max) NULL,
    [ChatbotSystemInstruction] nvarchar(max) NULL,
    [SkillTemplate] nvarchar(max) NULL,
    [SummaryTemplate] nvarchar(max) NULL,
    [GrammarTemplate] nvarchar(max) NULL,
    [UserRateLimit] int NOT NULL DEFAULT 10,
    [TotalTokensUsed] bigint NOT NULL DEFAULT 0,
	ProModelName NVARCHAR(MAX) NULL,
	ProTemperature FLOAT NOT NULL DEFAULT 0.9,
	ProMaxOutputTokens INT NOT NULL DEFAULT 4096,
	ProUserRateLimit INT NOT NULL DEFAULT 50,
	ChatbotApiKey nvarchar(max) NULL,
	TopCandidatesCount INT NOT NULL DEFAULT 10, -- Số ứng viên tối đa Smart Match lọc và xếp hạng
    [EnableCloudFallback] BIT NOT NULL DEFAULT 1, -- Tự động dự phòng sang Groq API khi Local Ollama lỗi/bận
    [FallbackOrderJson] NVARCHAR(200) NULL, -- Thứ tự ưu tiên dự phòng giữa các nhà cung cấp AI (SMARTCV-84)
    CONSTRAINT [PK_GeminiConfigs] PRIMARY KEY ([Id])
);

-- 5. Liên hệ hỗ trợ
CREATE TABLE [ContactMessages] (
    [Id]            INT IDENTITY(1,1) NOT NULL,    -- ID tự tăng
    [Name]          NVARCHAR(200) NOT NULL,      -- Họ tên người gửi
    [Email]         NVARCHAR(255) NOT NULL,     -- Email liên hệ
    [Subject]       NVARCHAR(500) NULL,         -- Tiêu đề tin nhắn
    [Message]       NVARCHAR(MAX) NOT NULL,     -- Nội dung chi tiết
    [AttachmentUrl] NVARCHAR(MAX) NULL,         -- ĐƯỜNG DẪN FILE ĐÍNH KÈM (Mới thêm)
    [SentAt]        DATETIME2 DEFAULT GETDATE(),-- Thời gian gửi

    CONSTRAINT [PK_ContactMessages] PRIMARY KEY ([Id])
);

-- 6. BẢNG NGƯỜI DÙNG
CREATE TABLE Users (
    UserID INT PRIMARY KEY IDENTITY(1,1),
    FullName NVARCHAR(100) NOT NULL,
    Email NVARCHAR(255) UNIQUE NOT NULL,
    PasswordHash NVARCHAR(MAX) NOT NULL,
    Phone VARCHAR(20),
    CompanyID INT NULL,
	AvatarUrl NVARCHAR(MAX) NULL,
    Role NVARCHAR(20) CHECK (Role IN ('Admin', 'User', 'Recruiter')) DEFAULT 'User',
    CreatedAt DATETIME DEFAULT GETDATE(),
	IsPro BIT NOT NULL DEFAULT 0,
	IsLocked BIT NOT NULL DEFAULT 0,
	IsOpenToWork BIT NOT NULL DEFAULT 0,
	ProExpirationDate DATETIME NULL,
	PasswordChangeToken NVARCHAR(MAX) NULL,
	PasswordChangeTokenExpires DATETIME2 NULL,
	PendingPasswordHash NVARCHAR(MAX) NULL,
	Summary NVARCHAR(MAX) NULL,
	Skills NVARCHAR(MAX) NULL,
	PasswordResetOTP NVARCHAR(6) NULL,
    OTPExpires DATETIME NULL,
    OTPFailCount INT DEFAULT 0,
    ProfessionalTitle NVARCHAR(MAX) NULL,
    PortfolioLinks NVARCHAR(MAX) NULL,
    YearsOfExperience NVARCHAR(MAX) NULL,
    Address NVARCHAR(MAX) NULL,
    ExpectedLocation NVARCHAR(MAX) NULL,
    ExpectedSalary INT NULL,
    LastLoginTime BIGINT NULL, -- Timestamp đăng nhập mới nhất (Ticks), dùng kiểm tra phiên đa thiết bị
    LastLoginIP NVARCHAR(100) NULL, -- Địa chỉ IP của phiên đăng nhập gần nhất
    LastLoginDevice NVARCHAR(255) NULL, -- Tên thiết bị/trình duyệt của phiên đăng nhập gần nhất
    LastLoginLocation NVARCHAR(255) NULL, -- Địa điểm đăng nhập tương đối của phiên đăng nhập gần nhất
    PrimaryPortfolioResumeId INT NULL, -- CV được chọn làm Portfolio chính trên /Account/Profile
    CONSTRAINT FK_Users_Companies FOREIGN KEY (CompanyID) REFERENCES Companies(CompanyID) ON DELETE SET NULL
);

-- 7. BẢNG CV CHÍNH (Chứa thông tin cá nhân "tĩnh" - Khớp Editor)
CREATE TABLE Resumes (
    ResumeID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    TemplateID INT NULL,
    Title NVARCHAR(200) NOT NULL,    -- Tiêu đề bản CV (ví dụ: CV .NET Intern)

    -- Thông tin cá nhân (Theo mẫu Quynh My)
    FullName NVARCHAR(100),         -- Tên hiển thị to nhất
    JobTitle NVARCHAR(100),         -- Vị trí ứng tuyển
    Email VARCHAR(100),             -- Email liên hệ riêng
    Phone VARCHAR(20),              -- Số điện thoại riêng
    Address NVARCHAR(500),          -- Địa chỉ cư trú
    BirthDate DATETIME,             -- Ngày tháng năm sinh
    AvatarUrl NVARCHAR(MAX),        -- Link ảnh chân dung

    Summary NVARCHAR(MAX),          -- Mục tiêu nghề nghiệp (Summary)
    ThemeColor VARCHAR(10) DEFAULT '#0d6efd',

	IsDraft BIT DEFAULT 1,       -- 1: Bản nháp (Auto-save), 0: Bản chính thức
    Version INT DEFAULT 1,       -- Số phiên bản để sau này làm Undo/Redo

	IsPublic BIT NOT NULL DEFAULT 0,
    Slug NVARCHAR(255) NULL,
    ViewCount INT NOT NULL DEFAULT 0,
    UniqueViewCount INT NOT NULL DEFAULT 0,
    AllowViewAnalytics BIT NOT NULL DEFAULT 1,
    AllowRegionAggregation BIT NOT NULL DEFAULT 0,
    SharePasscodeHash NVARCHAR(255) NULL,
    ShareTokenVersion INT NOT NULL DEFAULT 1,
    AllowSearchIndexing BIT NOT NULL DEFAULT 0,
	FileUploadUrl NVARCHAR(MAX) NULL,
    CreatedAt DATETIME DEFAULT GETDATE(),
    UpdatedAt DATETIME DEFAULT GETDATE(),

	JsonContent NVARCHAR(MAX) NULL,

    -- SMARTCV-7: Quản lý phiên bản CV theo vị trí ứng tuyển & nhà tuyển dụng
    ParentResumeID INT NULL,
    TargetJobID INT NULL,
    TargetCompanyName NVARCHAR(255) NULL,

    -- SMARTCV CANVAS STUDIO: Phân loại trình biên tập ('vue' | 'canvas' | 'pdf') & khóa ngoại mẫu Canvas
    EditorType NVARCHAR(20) NOT NULL DEFAULT 'vue',
    CanvasTemplateId INT NULL,

    FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
    FOREIGN KEY (ParentResumeID) REFERENCES Resumes(ResumeID)
);

-- 8. BẢNG NỘI DUNG CHI TIẾT (Lưu danh sách "động" như Experience, Education dạng JSON)
CREATE TABLE ResumeSections (
    SectionID INT PRIMARY KEY IDENTITY(1,1),
    ResumeID INT NOT NULL,
    SectionType NVARCHAR(50), -- 'Experience', 'Education', 'Projects', 'Other'
    ContentJSON NVARCHAR(MAX), -- Lưu mảng đối tượng JSON để linh hoạt cao
    SortOrder INT DEFAULT 0,
    FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE
);

-- 9. LƯU LỊCH SỬ XUẤT PDF
CREATE TABLE ResumeExports (
    ExportID INT PRIMARY KEY IDENTITY(1,1),
    ResumeID INT NOT NULL,
    ExportDate DATETIME DEFAULT GETDATE(),
    FileUrl NVARCHAR(500), -- Đường dẫn file PDF trên server (nếu có)
    DownloadCount INT DEFAULT 0,
    FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE
);

-- 10. Lưu kỹ năng cho CV
CREATE TABLE ResumeSkills (
    ResumeID INT NOT NULL,
    SkillID INT NOT NULL,
    Proficiency NVARCHAR(50), -- Beginner, Intermediate, Advanced
    PRIMARY KEY (ResumeID, SkillID),
    FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE,
    FOREIGN KEY (SkillID) REFERENCES Skills(SkillID) ON DELETE CASCADE
);


-- 11. Lưu jobs
CREATE TABLE Jobs (
    JobID INT PRIMARY KEY IDENTITY(1,1),
    RecruiterID INT NOT NULL,
    Title NVARCHAR(200) NOT NULL,
    Description NVARCHAR(MAX),
    Requirements NVARCHAR(MAX),
    Salary NVARCHAR(100),
    Deadline DATETIME,
    CreatedAt DATETIME DEFAULT GETDATE(),
    CompanyID INT NOT NULL,
    Location NVARCHAR(255) NULL,
	Status INT NOT NULL DEFAULT 0,
    FOREIGN KEY (RecruiterID) REFERENCES Users(UserID),
	FOREIGN KEY (CompanyID) REFERENCES Companies(CompanyID)
);

-- SMARTCV-7: Ràng buộc khóa ngoại và chỉ mục quản lý phiên bản CV
ALTER TABLE Resumes ADD CONSTRAINT FK_Resumes_TargetJob FOREIGN KEY (TargetJobID) REFERENCES Jobs(JobID) ON DELETE SET NULL;
CREATE INDEX IX_Resumes_ParentResumeID ON Resumes(ParentResumeID);
CREATE INDEX IX_Resumes_TargetJobID ON Resumes(TargetJobID);

-- 12. THÊM KỸ NĂNG YÊU CẦU CHO CÔNG VIỆC (DÀNH CHO AI MATCHING)
CREATE TABLE JobSkills (
    JobID INT NOT NULL,
    SkillID INT NOT NULL,
    RequiredProficiency NVARCHAR(50), -- Mức độ yêu cầu (Junior, Senior,...)
    PRIMARY KEY (JobID, SkillID),
    FOREIGN KEY (JobID) REFERENCES Jobs(JobID) ON DELETE CASCADE,
    FOREIGN KEY (SkillID) REFERENCES Skills(SkillID) ON DELETE CASCADE
);


-- 13. Duyệt CV
CREATE TABLE Applications (
    ApplicationID INT PRIMARY KEY IDENTITY(1,1),
    JobID INT NOT NULL,
    ResumeID INT NOT NULL,
    AppliedAt DATETIME DEFAULT GETDATE(),
    Status NVARCHAR(50) DEFAULT 'Pending', -- Pending, Reviewing, Accepted, Rejected
    FOREIGN KEY (JobID) REFERENCES Jobs(JobID),
    FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE NO ACTION -- Tránh vòng lặp Cascade
);

-- 14. LOG HỆ THỐNG AI
CREATE TABLE AILogs (
    LogID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    RequestType NVARCHAR(50), -- 'OptimizeSummary', 'SuggestSkills'
    InputText NVARCHAR(MAX),
    OutputText NVARCHAR(MAX),
    UsedTokens INT,
    ApiProvider NVARCHAR(100) NULL,
    ModelName NVARCHAR(120) NULL,
    PromptTokens INT NULL,
    CompletionTokens INT NULL,
    LatencyMs INT NULL,
    EstimatedCostUsd DECIMAL(10, 6) NULL,
    IsSuccess BIT NOT NULL DEFAULT 1,
    ErrorMessage NVARCHAR(500) NULL,
    CreatedAt DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE
);

-- 15. Cập nhật yêu cầu
CREATE TABLE [UpgradeRequests] (
    [Id]               INT            IDENTITY (1, 1) NOT NULL,
    [UserID]           INT            NOT NULL,
    [RequestDate]      DATETIME       NOT NULL DEFAULT (GETDATE()),
    [Status]           INT            NOT NULL DEFAULT (0),
    [EvidenceImageUrl] NVARCHAR (MAX) NULL,
    [Notes]            NVARCHAR (MAX) NULL,
    [DecisionDate]     DATETIME       NULL,
	TransactionId nvarchar(255) NULL, --Lưu Momo
    PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Upgrade_User] FOREIGN KEY ([UserID]) REFERENCES [Users]([UserID])
);

-- 16. Lưu mẫu CV đã làm
CREATE TABLE SavedCandidates (
    Id INT PRIMARY KEY IDENTITY(1,1),
    RecruiterId INT NOT NULL,
    ResumeId INT NOT NULL,
    SavedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_SavedCandidates_Recruiter FOREIGN KEY (RecruiterId) REFERENCES Users(UserID),
    CONSTRAINT FK_SavedCandidates_Resume FOREIGN KEY (ResumeId) REFERENCES Resumes(ResumeID)
);

-- 17. Test templates dùng Vue
CREATE TABLE VueTemplates (
    Id INT PRIMARY KEY IDENTITY(1,1),
    TemplateName NVARCHAR(100) NOT NULL,    -- Tên hiển thị (VD: Mẫu Thanh Xuân)
    ComponentName NVARCHAR(100) NOT NULL,   -- Tên File Vue (VD: Template)
    ThumbnailUrl NVARCHAR(500),             -- Ảnh demo
    IsPremium BIT DEFAULT 0,                -- 0: Miễn phí, 1: Pro
    IsActive BIT DEFAULT 1,
	Category NVARCHAR(255) NULL,
    CreatedAt DATETIME DEFAULT GETDATE()
);

-- 18. Kết quả Smart CV Matcher (AI so khớp CV với Job Description)
CREATE TABLE CVMatchResults (
    Id INT PRIMARY KEY IDENTITY(1,1),
    JobID INT NOT NULL,
    ResumeID INT NOT NULL,
    MatchScore INT NOT NULL DEFAULT 0,
    MatchedSkills NVARCHAR(MAX) NULL,
    MissingSkills NVARCHAR(MAX) NULL,
    Suggestions NVARCHAR(MAX) NULL,
    Strengths NVARCHAR(MAX) NULL,
    Summary NVARCHAR(MAX) NULL,
    Recommendation NVARCHAR(100) NULL,
    AnalyzedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_CVMatchResults_Jobs FOREIGN KEY (JobID) REFERENCES Jobs(JobID) ON DELETE CASCADE,
    CONSTRAINT FK_CVMatchResults_Resumes FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE
);

-- 19. Lưu Vector nhúng (Text Embeddings) phục vụ RAG
CREATE TABLE CVEmbeddings (
    Id INT PRIMARY KEY IDENTITY(1,1),
    ResumeID INT NOT NULL,
    VectorJson NVARCHAR(MAX) NOT NULL DEFAULT '[]',
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_CVEmbeddings_Resumes FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE
);

-- 20. Đánh giá trang web (1-5 Sao)
CREATE TABLE SiteFeedbacks (
    Id INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    Rating FLOAT NOT NULL,
    Comment NVARCHAR(MAX) NULL,
    CreatedAt DATETIME DEFAULT GETDATE(),
    UpdatedAt DATETIME DEFAULT GETDATE(),
    CONSTRAINT FK_SiteFeedbacks_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE
);

-- 21. Chỉ mục tìm kiếm (Database Indexes) để tối ưu hóa hiệu năng
CREATE INDEX IX_Resumes_IsPublic ON Resumes(IsPublic);
CREATE INDEX IX_Resumes_UserID ON Resumes(UserID);
CREATE UNIQUE NONCLUSTERED INDEX UX_Resumes_Slug ON Resumes(Slug) WHERE Slug IS NOT NULL;
CREATE INDEX IX_Jobs_Status ON Jobs(Status);
CREATE INDEX IX_AILogs_UserID_CreatedAt ON AILogs(UserID, CreatedAt);
CREATE INDEX IX_CVEmbeddings_ResumeID ON CVEmbeddings(ResumeID);

-- 22. Quản lý lịch sử kiểm thử tự động (Automation Testing History)
CREATE TABLE TestRuns (
    TestRunID INT PRIMARY KEY IDENTITY(1,1),
    ExecutionTime DATETIME DEFAULT GETDATE(),
    SuiteName NVARCHAR(100) NOT NULL, -- 'System Health Check' hoặc 'E2E Flow Testing'
    TotalCases INT NOT NULL,
    PassedCases INT NOT NULL,
    FailedCases INT NOT NULL,
    AvgResponseTimeMs BIGINT NOT NULL
);
-- 23.
CREATE TABLE TestCaseDetails (
    TestCaseID INT PRIMARY KEY IDENTITY(1,1),
    TestRunID INT NOT NULL,
    Name NVARCHAR(255) NOT NULL,
    Method NVARCHAR(50) NOT NULL,
    Url NVARCHAR(500) NULL,
    Status NVARCHAR(50) NOT NULL, -- 'Success' hoặc 'Failed'
    ResponseTimeMs BIGINT NOT NULL,
    ExpectedResult NVARCHAR(MAX) NULL,
    ActualResult NVARCHAR(MAX) NULL,
    ErrorMessage NVARCHAR(MAX) NULL,
    CONSTRAINT FK_TestCaseDetails_TestRuns FOREIGN KEY (TestRunID) REFERENCES TestRuns(TestRunID) ON DELETE CASCADE
);

-- 24. Các bước của kịch bản kiểm thử động (Dynamic Test Steps)
CREATE TABLE TestSteps (
    StepID INT IDENTITY(1,1) PRIMARY KEY,
    ScenarioName NVARCHAR(50) NOT NULL, -- e.g. 'Auth E2E' hoặc 'Jobs E2E'
    StepOrder INT NOT NULL,              -- Thứ tự chạy của bước
    ActionType NVARCHAR(20) NOT NULL,    -- Navigate, Fill, Click, Select, AssertUrl, AssertText
    TargetSelector NVARCHAR(250) NULL,   -- CSS selector để thao tác
    Value NVARCHAR(MAX) NULL,            -- Giá trị truyền vào hoặc so khớp
    Description NVARCHAR(500) NULL       -- Mô tả bước kiểm thử
);

-- 25. Quản lý các phiên phỏng vấn (Interview Sessions)
CREATE TABLE InterviewSessions (
    SessionID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    JobID INT NULL, -- Cho phép Null nếu luyện tập tự do không theo JD cụ thể
    ResumeID INT NULL, -- Cho phép Null nếu luyện phỏng vấn theo chuyên ngành không gắn CV
    Status INT NOT NULL DEFAULT 0, -- 0: Đang diễn ra, 1: Đã hoàn thành
    OverallScore INT NULL,
    AiEvaluation NVARCHAR(MAX) NULL,
    AssignedByRecruiterID INT NULL, -- Nullable, lưu ID của Nhà tuyển dụng nếu là bài giao
    InterviewType INT NOT NULL DEFAULT 0, -- 0: Tự luận chat 1-1, 1: Trắc nghiệm, 2: Bài thi do Recruiter giao
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CompletedAt DATETIME NULL,
    CONSTRAINT FK_InterviewSessions_Users FOREIGN KEY (UserID) REFERENCES Users(UserID),
    CONSTRAINT FK_InterviewSessions_Jobs FOREIGN KEY (JobID) REFERENCES Jobs(JobID),
    CONSTRAINT FK_InterviewSessions_Resumes FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID),
    CONSTRAINT FK_InterviewSessions_Recruiters FOREIGN KEY (AssignedByRecruiterID) REFERENCES Users(UserID)
);

-- 26. Các tin nhắn trong phiên phỏng vấn (Interview Messages)
CREATE TABLE InterviewMessages (
    MessageID INT PRIMARY KEY IDENTITY(1,1),
    SessionID INT NOT NULL,
    Role NVARCHAR(50) NOT NULL, -- 'interviewer' hoặc 'candidate'
    Content NVARCHAR(MAX) NOT NULL,
    ChoicesJson NVARCHAR(MAX) NULL, -- Lưu các tùy chọn trắc nghiệm A, B, C, D dưới dạng JSON nếu là câu trắc nghiệm
    SelectedAnswer NVARCHAR(MAX) NULL, -- Lưu đáp án ứng viên chọn
    Score INT NULL, -- Điểm tổng quát của câu trả lời tự luận
    Feedback NVARCHAR(MAX) NULL, -- Nhận xét tổng quan của AI hoặc Nhà tuyển dụng
    StarSituationScore INT NULL, -- Điểm tiêu chí Situation (0-20)
    StarTaskScore INT NULL, -- Điểm tiêu chí Task (0-20)
    StarActionScore INT NULL, -- Điểm tiêu chí Action (0-40)
    StarResultScore INT NULL, -- Điểm tiêu chí Result (0-20)
    EnglishFeedback NVARCHAR(MAX) NULL, -- Nhận xét ngữ pháp và gợi ý viết lại tiếng Anh
    AiProvider VARCHAR(50) NULL DEFAULT 'local_qwen', -- 'local_qwen_3b' hoặc 'cloud_gemini'
    SpeechMetricsJson NVARCHAR(MAX) NULL, -- JSON chỉ số tốc độ nói WPM & thời lượng nói thực (SMARTCV-24)
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_InterviewMessages_Sessions FOREIGN KEY (SessionID) REFERENCES InterviewSessions(SessionID) ON DELETE CASCADE
);

-- 27. Bộ câu hỏi phỏng vấn chuẩn bị cho Nhà tuyển dụng (Recruiter Interview Preps)
CREATE TABLE RecruiterInterviewPreps (
    PrepID INT PRIMARY KEY IDENTITY(1,1),
    RecruiterID INT NOT NULL,
    ResumeID INT NOT NULL,
    JobID INT NOT NULL,
    QuestionsJson NVARCHAR(MAX) NOT NULL, -- JSON lưu danh sách các câu hỏi, đáp án gợi ý và tiêu chí
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_RecruiterInterviewPreps_Recruiters FOREIGN KEY (RecruiterID) REFERENCES Users(UserID),
    CONSTRAINT FK_RecruiterInterviewPreps_Resumes FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID),
    CONSTRAINT FK_RecruiterInterviewPreps_Jobs FOREIGN KEY (JobID) REFERENCES Jobs(JobID)
);

-- 28. Hệ thống Thông báo (Notifications)
CREATE TABLE Notifications (
    NotificationID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    Type NVARCHAR(50) NOT NULL DEFAULT 'System', -- Application, Interview, Login, System, Admin
    Title NVARCHAR(200) NOT NULL,                -- Tiêu đề ngắn gọn
    Message NVARCHAR(MAX) NOT NULL,              -- Nội dung chi tiết
    Link NVARCHAR(500) NULL,                     -- URL điều hướng khi nhấn vào
    IsRead BIT NOT NULL DEFAULT 0,               -- 0: Chưa đọc, 1: Đã đọc
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_Notifications_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE
);

CREATE INDEX IX_Notifications_UserID_IsRead ON Notifications(UserID, IsRead);

-- 29. Bảng lịch phỏng vấn (InterviewSchedules)
CREATE TABLE InterviewSchedules (
    ScheduleID INT PRIMARY KEY IDENTITY(1,1),
    ApplicationID INT NOT NULL,
    InterviewTime DATETIME NOT NULL,
    LocationType NVARCHAR(50) NOT NULL,
    Location NVARCHAR(500) NOT NULL,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_InterviewSchedules_Applications FOREIGN KEY (ApplicationID) REFERENCES Applications(ApplicationID) ON DELETE CASCADE
);

-- 30. Bảng thư mời nhận việc (JobOffers)
CREATE TABLE JobOffers (
    OfferID INT PRIMARY KEY IDENTITY(1,1),
    ApplicationID INT NOT NULL,
    Salary NVARCHAR(100) NOT NULL,
    StartDate DATETIME NOT NULL,
    Notes NVARCHAR(MAX) NULL,
    WorkLocation NVARCHAR(500) NULL,
    Status NVARCHAR(50) NOT NULL DEFAULT 'Pending',
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_JobOffers_Applications FOREIGN KEY (ApplicationID) REFERENCES Applications(ApplicationID) ON DELETE CASCADE
);

-- 31. Bảng lưu việc làm yêu thích (SavedJobs)
CREATE TABLE SavedJobs (
    Id INT PRIMARY KEY IDENTITY(1,1),
    UserId INT NOT NULL,
    JobId INT NOT NULL,
    SavedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_SavedJobs_User FOREIGN KEY (UserId) REFERENCES Users(UserID) ON DELETE CASCADE,
    CONSTRAINT FK_SavedJobs_Job FOREIGN KEY (JobId) REFERENCES Jobs(JobID) ON DELETE CASCADE,
    CONSTRAINT UQ_SavedJobs_User_Job UNIQUE (UserId, JobId)
);

CREATE INDEX IX_SavedJobs_UserId ON SavedJobs(UserId);

-- 32. Bảng quản lý thư xin việc Cover Letter (CoverLetters)
CREATE TABLE CoverLetters (
    Id INT PRIMARY KEY IDENTITY(1,1),
    UserId INT NOT NULL,
    ResumeId INT NULL,
    JobId INT NULL,
    Title NVARCHAR(200) NOT NULL,
    TargetJobTitle NVARCHAR(200) NULL,
    CompanyName NVARCHAR(200) NULL,
    JobDescription NVARCHAR(MAX) NULL,
    Tone NVARCHAR(50) NOT NULL DEFAULT 'Professional',
    Content NVARCHAR(MAX) NOT NULL,
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_CoverLetters_Users FOREIGN KEY (UserId) REFERENCES Users(UserID) ON DELETE CASCADE,
    CONSTRAINT FK_CoverLetters_Resumes FOREIGN KEY (ResumeId) REFERENCES Resumes(ResumeID) ON DELETE NO ACTION,
    CONSTRAINT FK_CoverLetters_Jobs FOREIGN KEY (JobId) REFERENCES Jobs(JobID) ON DELETE NO ACTION
);

CREATE INDEX IX_CoverLetters_UserId ON CoverLetters(UserId);

-- 33. Bảng danh mục mẫu CV Canvas Studio (CanvasTemplates)
CREATE TABLE CanvasTemplates (
    Id INT PRIMARY KEY IDENTITY(1,1),
    TemplateKey NVARCHAR(80) NOT NULL,
    TemplateName NVARCHAR(150) NOT NULL,
    IndustryCategory NVARCHAR(80) NOT NULL DEFAULT N'Đa ngành nghề',
    LayoutType NVARCHAR(40) NOT NULL DEFAULT 'single-column',
    Badge NVARCHAR(80) NOT NULL DEFAULT N'Chuẩn ATS',
    Description NVARCHAR(500) NULL,
    PrimaryFont NVARCHAR(100) NOT NULL DEFAULT 'Inter, sans-serif',
    AccentColor NVARCHAR(20) NOT NULL DEFAULT '#0f172a',
    ThumbnailSvg NVARCHAR(MAX) NULL,
    ThumbnailUrl NVARCHAR(300) NULL,
    FeaturesJson NVARCHAR(MAX) NULL,
    ThemeJson NVARCHAR(MAX) NULL,
    SampleDataJson NVARCHAR(MAX) NULL,
    BlueprintJson NVARCHAR(MAX) NULL,
    IsPremium BIT NOT NULL DEFAULT 0,
    IsActive BIT NOT NULL DEFAULT 1,
    SortOrder INT NOT NULL DEFAULT 0,
    UsageCount INT NOT NULL DEFAULT 0,
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
);

CREATE UNIQUE INDEX IX_CanvasTemplates_TemplateKey ON CanvasTemplates(TemplateKey);
CREATE INDEX IX_Resumes_EditorType ON Resumes(EditorType);

ALTER TABLE Resumes
ADD CONSTRAINT FK_Resumes_CanvasTemplates
FOREIGN KEY (CanvasTemplateId) REFERENCES CanvasTemplates(Id) ON DELETE SET NULL;

-- 34. Bảng lưu cấu trúc trang A4 của CV Canvas (ResumeCanvasDocuments - 1:1 với Resumes)
CREATE TABLE ResumeCanvasDocuments (
    ResumeID INT PRIMARY KEY,
    SchemaVersion INT NOT NULL DEFAULT 1,
    ThemeConfigJson NVARCHAR(MAX) NULL,
    PagesJson NVARCHAR(MAX) NOT NULL,
    UnplacedItemsJson NVARCHAR(MAX) NULL,
    PageCount INT NOT NULL DEFAULT 1,
    UpdatedAt DATETIME NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_ResumeCanvasDocuments_Resumes
        FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE
);

-- 35. Bảng quản lý tài nguyên ảnh tải lên trong Canvas Studio (ResumeCanvasAssets)
CREATE TABLE ResumeCanvasAssets (
    AssetId INT PRIMARY KEY IDENTITY(1,1),
    ResumeID INT NOT NULL,
    UserID INT NOT NULL,
    OriginalFileName NVARCHAR(255) NOT NULL,
    StoredFileName NVARCHAR(255) NOT NULL,
    RelativePath NVARCHAR(500) NOT NULL,
    MimeType NVARCHAR(50) NOT NULL DEFAULT 'image/png',
    FileSizeBytes BIGINT NOT NULL DEFAULT 0,
    CreatedAt DATETIME NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_ResumeCanvasAssets_Resumes
        FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE,
    CONSTRAINT FK_ResumeCanvasAssets_Users
        FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION
);

CREATE INDEX IX_ResumeCanvasAssets_ResumeID ON ResumeCanvasAssets(ResumeID);

-- 36. Bảng theo dõi ứng tuyển Kanban (SMARTCV-19)
CREATE TABLE ApplicationTrackers (
    TrackerID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    JobID INT NOT NULL,
    ResumeID INT NULL,
    ApplicationID INT NULL,
    KanbanStatus NVARCHAR(30) NOT NULL DEFAULT 'Interested',
    LastSyncedOfficialStatus NVARCHAR(50) NULL,
    SortOrder INT NOT NULL DEFAULT 0,
    Notes NVARCHAR(MAX) NULL,
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    UpdatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_ApplicationTrackers_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
    CONSTRAINT FK_ApplicationTrackers_Jobs FOREIGN KEY (JobID) REFERENCES Jobs(JobID) ON DELETE NO ACTION,
    CONSTRAINT FK_ApplicationTrackers_Resumes FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE NO ACTION,
    CONSTRAINT FK_ApplicationTrackers_Applications FOREIGN KEY (ApplicationID) REFERENCES Applications(ApplicationID) ON DELETE NO ACTION,
    CONSTRAINT UQ_ApplicationTrackers_User_Job UNIQUE (UserID, JobID)
);

CREATE INDEX IX_ApplicationTrackers_User_Status ON ApplicationTrackers(UserID, KanbanStatus);
CREATE INDEX IX_ApplicationTrackers_ApplicationID ON ApplicationTrackers(ApplicationID);

-- 37. Bảng lịch sử chuyển trạng thái Kanban (SMARTCV-19)
CREATE TABLE ApplicationStatusHistories (
    HistoryID INT PRIMARY KEY IDENTITY(1,1),
    TrackerID INT NOT NULL,
    UserID INT NOT NULL,
    FromStatus NVARCHAR(30) NULL,
    ToStatus NVARCHAR(30) NOT NULL,
    ChangeSource NVARCHAR(30) NOT NULL DEFAULT 'KanbanDrag',
    Note NVARCHAR(500) NULL,
    ChangedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_ApplicationStatusHistories_Trackers FOREIGN KEY (TrackerID) REFERENCES ApplicationTrackers(TrackerID) ON DELETE CASCADE,
    CONSTRAINT FK_ApplicationStatusHistories_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION
);

CREATE INDEX IX_ApplicationStatusHistories_Tracker_ChangedAt ON ApplicationStatusHistories(TrackerID, ChangedAt DESC);

-- 38. Bảng cấu hình luồng chuyển trạng thái Kanban của người dùng (SMARTCV-19)
CREATE TABLE UserKanbanConfigs (
    ConfigID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    TransitionMode NVARCHAR(30) NOT NULL DEFAULT 'Flexible',
    AllowedTransitionsJson NVARCHAR(MAX) NOT NULL DEFAULT '{}',
    RequireConfirmOnClosed BIT NOT NULL DEFAULT 1,
    UpdatedAt DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_UserKanbanConfigs_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
    CONSTRAINT UQ_UserKanbanConfigs_UserID UNIQUE (UserID)
);

-- 39. Bảng Lịch phỏng vấn & nhắc hẹn cá nhân của ứng viên (SMARTCV-21)
CREATE TABLE CandidateInterviewEvents (
    EventID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    TrackerID INT NULL,
    CustomJobTitle NVARCHAR(200) NULL,
    CustomCompanyName NVARCHAR(200) NULL,
    SourceScheduleID INT NULL,
    SourceType NVARCHAR(20) NOT NULL DEFAULT 'Personal',
    Title NVARCHAR(200) NOT NULL,
    RoundNumber INT NOT NULL DEFAULT 1,
    ScheduledAtUtc DATETIME2 NOT NULL,
    DurationMinutes INT NOT NULL DEFAULT 60,
    TimeZoneId NVARCHAR(100) NOT NULL DEFAULT 'Asia/Ho_Chi_Minh',
    LocationType NVARCHAR(20) NOT NULL DEFAULT 'Online',
    Location NVARCHAR(500) NULL,
    ContactPhone NVARCHAR(30) NULL,
    InterviewerName NVARCHAR(150) NULL,
    PreparationNotes NVARCHAR(MAX) NULL,
    Status NVARCHAR(20) NOT NULL DEFAULT 'Scheduled',
    ReminderEnabled BIT NOT NULL DEFAULT 1,
    ReminderMinutesBefore INT NOT NULL DEFAULT 1440,
    ReminderSentAtUtc DATETIME2 NULL,
    ExternalReminderChannel NVARCHAR(20) NOT NULL DEFAULT 'None',
    ExternalReminderConsent BIT NOT NULL DEFAULT 0,
    ExternalConsentAtUtc DATETIME2 NULL,
    ExternalReminderSentAtUtc DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_CandidateInterviewEvents_Trackers FOREIGN KEY (TrackerID) REFERENCES ApplicationTrackers(TrackerID) ON DELETE CASCADE,
    CONSTRAINT FK_CandidateInterviewEvents_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION,
    CONSTRAINT FK_CandidateInterviewEvents_InterviewSchedules FOREIGN KEY (SourceScheduleID) REFERENCES InterviewSchedules(ScheduleID) ON DELETE NO ACTION
);

CREATE INDEX IX_CandidateInterviewEvents_User_ScheduledAtUtc ON CandidateInterviewEvents(UserID, ScheduledAtUtc);
CREATE INDEX IX_CandidateInterviewEvents_TrackerID ON CandidateInterviewEvents(TrackerID);
CREATE INDEX IX_CandidateInterviewEvents_ReminderScan ON CandidateInterviewEvents(Status, ReminderEnabled, ScheduledAtUtc);
CREATE UNIQUE INDEX UX_CandidateInterviewEvents_User_SourceSchedule ON CandidateInterviewEvents(UserID, SourceScheduleID) WHERE SourceScheduleID IS NOT NULL;

-- 40. Bảng Ghi chú tuyển dụng có cấu trúc & riêng tư (SMARTCV-21)
CREATE TABLE RecruitmentNotes (
    NoteID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    TrackerID INT NOT NULL,
    EventID INT NULL,
    Category NVARCHAR(30) NOT NULL DEFAULT 'General',
    Title NVARCHAR(200) NOT NULL,
    Content NVARCHAR(MAX) NOT NULL,
    IsPinned BIT NOT NULL DEFAULT 0,
    IsPrivate BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_RecruitmentNotes_Trackers FOREIGN KEY (TrackerID) REFERENCES ApplicationTrackers(TrackerID) ON DELETE CASCADE,
    CONSTRAINT FK_RecruitmentNotes_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION,
    CONSTRAINT FK_RecruitmentNotes_Events FOREIGN KEY (EventID) REFERENCES CandidateInterviewEvents(EventID) ON DELETE NO ACTION
);

CREATE INDEX IX_RecruitmentNotes_User_Tracker ON RecruitmentNotes(UserID, TrackerID, IsPinned DESC, UpdatedAt DESC);

-- 41. Bảng Yêu cầu HR gia nhập doanh nghiệp (SEC-02) & mở rộng đối soát PayOS (SEC-01)
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Companies') AND name = 'OwnerUserID')
    ALTER TABLE Companies ADD OwnerUserID INT NULL;
IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Companies_Users_OwnerUserID')
    ALTER TABLE Companies ADD CONSTRAINT FK_Companies_Users_OwnerUserID FOREIGN KEY (OwnerUserID) REFERENCES Users(UserID) ON DELETE NO ACTION;
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Companies_OwnerUserID' AND object_id = OBJECT_ID('Companies'))
    CREATE INDEX IX_Companies_OwnerUserID ON Companies(OwnerUserID);

CREATE TABLE CompanyJoinRequests (
    RequestID INT PRIMARY KEY IDENTITY(1,1),
    UserID INT NOT NULL,
    CompanyID INT NOT NULL,
    Status INT NOT NULL DEFAULT 0, -- 0: Pending, 1: Approved, 2: Rejected, 3: Cancelled
    Note NVARCHAR(500) NULL,
    ReviewedByUserID INT NULL,
    DecisionNote NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    ReviewedAt DATETIME2 NULL,
    CONSTRAINT FK_CompanyJoinRequests_Users_UserID FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION,
    CONSTRAINT FK_CompanyJoinRequests_Companies_CompanyID FOREIGN KEY (CompanyID) REFERENCES Companies(CompanyID) ON DELETE NO ACTION,
    CONSTRAINT FK_CompanyJoinRequests_Users_ReviewedBy FOREIGN KEY (ReviewedByUserID) REFERENCES Users(UserID) ON DELETE NO ACTION
);
CREATE INDEX IX_CompanyJoinRequests_CompanyID_Status ON CompanyJoinRequests(CompanyID, Status);
CREATE INDEX IX_CompanyJoinRequests_UserID_Status ON CompanyJoinRequests(UserID, Status);

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('UpgradeRequests') AND name = 'OrderCode')
    ALTER TABLE UpgradeRequests ADD OrderCode BIGINT NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('UpgradeRequests') AND name = 'PackageType')
    ALTER TABLE UpgradeRequests ADD PackageType NVARCHAR(50) NULL;
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('UpgradeRequests') AND name = 'ExpectedAmount')
    ALTER TABLE UpgradeRequests ADD ExpectedAmount INT NULL;
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_UpgradeRequests_OrderCode' AND object_id = OBJECT_ID('UpgradeRequests'))
    CREATE INDEX IX_UpgradeRequests_OrderCode ON UpgradeRequests(OrderCode);

-- 42. Bảng Analytics lượt xem CV (Privacy-by-Design)
CREATE TABLE ResumeViewDailyStats (
    StatID INT PRIMARY KEY IDENTITY(1,1),
    ResumeID INT NOT NULL,
    ViewDateUtc DATE NOT NULL,
    SourceChannel NVARCHAR(32) NOT NULL DEFAULT N'portfolio',
    ReferrerGroup NVARCHAR(32) NOT NULL DEFAULT N'direct',
    ViewerType NVARCHAR(24) NOT NULL DEFAULT N'anonymous',
    RegionBucket NVARCHAR(32) NOT NULL DEFAULT N'disabled',
    TotalViews INT NOT NULL DEFAULT 0,
    UniqueViews INT NOT NULL DEFAULT 0,
    UpdatedAtUtc DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_ResumeViewDailyStats_Resumes FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE
);
CREATE UNIQUE INDEX UX_ResumeViewDailyStats_Key ON ResumeViewDailyStats(ResumeID, ViewDateUtc, SourceChannel, ReferrerGroup, ViewerType, RegionBucket);
CREATE INDEX IX_ResumeViewDailyStats_Date ON ResumeViewDailyStats(ViewDateUtc);

CREATE TABLE ResumeViewDedupKeys (
    DedupID BIGINT PRIMARY KEY IDENTITY(1,1),
    ResumeID INT NOT NULL,
    ViewDateUtc DATE NOT NULL,
    VisitorHash CHAR(64) NOT NULL,
    LastHitUtc DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_ResumeViewDedupKeys_Resumes FOREIGN KEY (ResumeID) REFERENCES Resumes(ResumeID) ON DELETE CASCADE
);
CREATE UNIQUE INDEX UX_ResumeViewDedupKeys_Resume_Date_Hash ON ResumeViewDedupKeys(ResumeID, ViewDateUtc, VisitorHash);
CREATE INDEX IX_ResumeViewDedupKeys_Date ON ResumeViewDedupKeys(ViewDateUtc);

-- 43. Bảng Đánh giá Công ty IT 5 tiêu chí & Câu hỏi sàng lọc khi Ứng tuyển (IT-First Platform)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CompanyReviews')
BEGIN
    CREATE TABLE CompanyReviews (
        ReviewID INT PRIMARY KEY IDENTITY(1,1),
        CompanyID INT NOT NULL,
        UserID INT NOT NULL,
        JobTitleRole NVARCHAR(120) NOT NULL DEFAULT N'Nhân sự IT',
        SalaryRating FLOAT NOT NULL DEFAULT 4.0,
        CultureRating FLOAT NOT NULL DEFAULT 4.0,
        OvertimeRating FLOAT NOT NULL DEFAULT 4.0,
        TrainingRating FLOAT NOT NULL DEFAULT 4.0,
        ManagementRating FLOAT NOT NULL DEFAULT 4.0,
        OverallRating FLOAT NOT NULL DEFAULT 4.0,
        RecommendToFriend BIT NOT NULL DEFAULT 1,
        Title NVARCHAR(200) NOT NULL,
        Pros NVARCHAR(2000) NULL,
        Cons NVARCHAR(2000) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_CompanyReviews_Companies FOREIGN KEY (CompanyID) REFERENCES Companies(CompanyID) ON DELETE CASCADE,
        CONSTRAINT FK_CompanyReviews_Users FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_CompanyReviews_Company_User ON CompanyReviews(CompanyID, UserID);
    CREATE INDEX IX_CompanyReviews_CompanyID ON CompanyReviews(CompanyID);
END;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Jobs') AND name = 'ScreeningQuestionsJson')
    ALTER TABLE Jobs ADD ScreeningQuestionsJson NVARCHAR(MAX) NULL;

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Applications') AND name = 'ScreeningAnswersJson')
    ALTER TABLE Applications ADD ScreeningAnswersJson NVARCHAR(MAX) NULL;

-- 44. Bảng Cache Đánh giá GitHub/GitLab 4 trụ cột · 12 tiêu chí & cột GitHub PAT (SMARTCV-77 & SMARTCV-78)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GitEvaluations')
BEGIN
    CREATE TABLE GitEvaluations (
        Id INT PRIMARY KEY IDENTITY(1,1),
        ApplicationId INT NULL,
        ResumeId INT NULL,
        UserId INT NULL,
        CompanyId INT NULL,
        GithubUrl NVARCHAR(500) NOT NULL,
        NormalizedTarget NVARCHAR(255) NOT NULL,
        EvalMode NVARCHAR(20) NOT NULL DEFAULT 'rule_basic',
        OverallScore TINYINT NOT NULL DEFAULT 0,
        CommitScore TINYINT NULL,
        BranchScore TINYINT NULL,
        ReadmeScore TINYINT NULL,
        HygieneScore TINYINT NULL,
        MetricsJson NVARCHAR(MAX) NULL,
        AiReviewJson NVARCHAR(MAX) NULL,
        EvaluatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_GitEvaluations_Users FOREIGN KEY (UserId) REFERENCES Users(UserID) ON DELETE SET NULL
    );
    CREATE INDEX IX_GitEvaluations_Target_Mode ON GitEvaluations(NormalizedTarget, EvalMode);
    CREATE INDEX IX_GitEvaluations_ApplicationId ON GitEvaluations(ApplicationId);
    CREATE INDEX IX_GitEvaluations_ResumeId ON GitEvaluations(ResumeId);
END;

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'GeminiConfigs')
   AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'GitHubApiKey')
    ALTER TABLE GeminiConfigs ADD GitHubApiKey NVARCHAR(MAX) NULL;

-- 45. Bảng Kho thông tin cá nhân tái sử dụng Profile Vault (SMARTCV-72)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserProfileBlocks')
BEGIN
    CREATE TABLE [UserProfileBlocks] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserID] INT NOT NULL,
        [Category] NVARCHAR(32) NOT NULL,
        [Title] NVARCHAR(180) NOT NULL CONSTRAINT [DF_UserProfileBlocks_Title] DEFAULT (N''),
        [Organization] NVARCHAR(180) NULL,
        [TimeRange] NVARCHAR(80) NULL,
        [DescriptionHtml] NVARCHAR(MAX) NULL,
        [ContentJson] NVARCHAR(MAX) NULL,
        [IsDefault] BIT NOT NULL CONSTRAINT [DF_UserProfileBlocks_IsDefault] DEFAULT (0),
        [DisplayOrder] INT NOT NULL CONSTRAINT [DF_UserProfileBlocks_DisplayOrder] DEFAULT (0),
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_UserProfileBlocks_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_UserProfileBlocks_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_UserProfileBlocks_Users] FOREIGN KEY ([UserID]) REFERENCES [Users]([UserID]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_UserProfileBlocks_User_Category_Order]
        ON [UserProfileBlocks]([UserID], [Category], [DisplayOrder]);
END;

-- 46. Mở rộng Telemetry trên AILogs, FallbackOrderJson trên GeminiConfigs & bảng InterviewConfigs (SMARTCV-84)
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'AILogs')
   AND NOT EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID('AILogs') AND name = 'IX_AILogs_CreatedAt_ApiProvider')
    CREATE INDEX [IX_AILogs_CreatedAt_ApiProvider] ON [AILogs]([CreatedAt] DESC, [ApiProvider]);

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewConfigs')
BEGIN
    CREATE TABLE [InterviewConfigs] (
        [Id] INT NOT NULL PRIMARY KEY,
        [QuizQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_QuizCount] DEFAULT (10),
        [QuizMaxQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_QuizMax] DEFAULT (30),
        [QuizMinutesPerQuestion] DECIMAL(4, 1) NOT NULL CONSTRAINT [DF_InterviewConfigs_QuizMinPerQ] DEFAULT (1.0),
        [QuizDurationMinutes] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_QuizDuration] DEFAULT (10),
        [CodeQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CodeCount] DEFAULT (3),
        [CodeMaxQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CodeMax] DEFAULT (10),
        [CodeMinutesPerQuestion] DECIMAL(4, 1) NOT NULL CONSTRAINT [DF_InterviewConfigs_CodeMinPerQ] DEFAULT (5.0),
        [CodeDurationMinutes] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CodeDuration] DEFAULT (15),
        [CaseQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CaseCount] DEFAULT (2),
        [CaseMaxQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CaseMax] DEFAULT (5),
        [CaseMinutesPerQuestion] DECIMAL(4, 1) NOT NULL CONSTRAINT [DF_InterviewConfigs_CaseMinPerQ] DEFAULT (5.0),
        [CaseDurationMinutes] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CaseDuration] DEFAULT (10),
        [StarQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_StarCount] DEFAULT (3),
        [StarMaxQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_StarMax] DEFAULT (6),
        [StarMinutesPerQuestion] DECIMAL(4, 1) NOT NULL CONSTRAINT [DF_InterviewConfigs_StarMinPerQ] DEFAULT (4.0),
        [StarDurationMinutes] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_StarDuration] DEFAULT (12),
        [PassThresholdPercent] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_PassPct] DEFAULT (70),
        [MaxRetriesPerRun] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_MaxRetries] DEFAULT (1),
        [DailySessionLimit] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_DailyLimit] DEFAULT (3),
        [LevelPromoteThreshold] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_Promote] DEFAULT (70),
        [LevelDemoteThreshold] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_Demote] DEFAULT (55),
        [LevelStreakRequired] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_Streak] DEFAULT (2),
        [RequireMultiRound] BIT NOT NULL CONSTRAINT [DF_InterviewConfigs_MultiRound] DEFAULT (0),
        [EnableEmotionTracking] BIT NOT NULL CONSTRAINT [DF_InterviewConfigs_Emotion] DEFAULT (1),
        [UpdatedBy] INT NULL,
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_InterviewConfigs_UpdatedAt] DEFAULT (GETUTCDATE())
    );
    INSERT INTO [InterviewConfigs] ([Id]) VALUES (1);
END;

-- 47. Bảng phiên phỏng vấn 2 vòng InterviewRuns & cột liên kết trên InterviewSessions (SMARTCV-83 / SMARTCV-84)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewRuns')
BEGIN
    CREATE TABLE [InterviewRuns] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserID] INT NOT NULL,
        [ResumeID] INT NULL,
        [JobID] INT NULL,
        [SourceCvLabel] NVARCHAR(200) NOT NULL CONSTRAINT [DF_InterviewRuns_SourceCvLabel] DEFAULT (N''),
        [TargetRole] NVARCHAR(200) NOT NULL CONSTRAINT [DF_InterviewRuns_TargetRole] DEFAULT (N''),
        [CurrentRound] INT NOT NULL CONSTRAINT [DF_InterviewRuns_CurrentRound] DEFAULT (1),
        [Status] NVARCHAR(25) NOT NULL CONSTRAINT [DF_InterviewRuns_Status] DEFAULT (N'in_progress'),
        [RetriesUsed] INT NOT NULL CONSTRAINT [DF_InterviewRuns_RetriesUsed] DEFAULT (0),
        [MaxRetries] INT NOT NULL CONSTRAINT [DF_InterviewRuns_MaxRetries] DEFAULT (1),
        [PassThreshold] INT NOT NULL CONSTRAINT [DF_InterviewRuns_PassThreshold] DEFAULT (70),
        [Round1Score] INT NULL,
        [Round2Score] INT NULL,
        [FinalScore] INT NULL,
        [WeakTopicsJson] NVARCHAR(MAX) NULL,
        [EmotionSummaryJson] NVARCHAR(MAX) NULL,
        [StartedAt] DATETIME2 NOT NULL CONSTRAINT [DF_InterviewRuns_StartedAt] DEFAULT (GETDATE()),
        [CompletedAt] DATETIME2 NULL,
        CONSTRAINT [FK_InterviewRuns_Users] FOREIGN KEY ([UserID]) REFERENCES [Users]([UserID]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_InterviewRuns_User_StartedAt] ON [InterviewRuns]([UserID], [StartedAt] DESC);
END;

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewSessions')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'RunId')
        ALTER TABLE [InterviewSessions] ADD [RunId] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'RoundNumber')
        ALTER TABLE [InterviewSessions] ADD [RoundNumber] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'IX_InterviewSessions_RunId')
        CREATE INDEX [IX_InterviewSessions_RunId] ON [InterviewSessions]([RunId]);
END;





-- 48. Bảng Ngân hàng Đề Uy tín (Duyệt 2 Bước) QuestionBankItems & Báo lỗi QuestionReports (SMARTCV-82)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'QuestionBankItems')
BEGIN
    CREATE TABLE [QuestionBankItems] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [ExternalKey] NVARCHAR(80) NOT NULL,
        [BankType] NVARCHAR(20) NOT NULL,
        [TrackKey] NVARCHAR(40) NOT NULL,
        [Topic] NVARCHAR(120) NOT NULL,
        [Difficulty] TINYINT NOT NULL CONSTRAINT [DF_QuestionBankItems_Difficulty] DEFAULT (2),
        [BloomLevel] NVARCHAR(20) NOT NULL CONSTRAINT [DF_QuestionBankItems_BloomLevel] DEFAULT (N'Understand'),
        [TagsJson] NVARCHAR(MAX) NULL,
        [PayloadJson] NVARCHAR(MAX) NOT NULL,
        [SourceName] NVARCHAR(160) NOT NULL,
        [SourceUrl] NVARCHAR(500) NOT NULL,
        [OriginType] NVARCHAR(30) NOT NULL CONSTRAINT [DF_QuestionBankItems_OriginType] DEFAULT (N'seed_verified'),
        [ParentSeedId] BIGINT NULL,
        [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_QuestionBankItems_Status] DEFAULT (N'approved'),
        [ReviewedBy] INT NULL,
        [ReviewedAt] DATETIME2 NULL,
        [ReviewNote] NVARCHAR(300) NULL,
        [ReportCount] INT NOT NULL CONSTRAINT [DF_QuestionBankItems_ReportCount] DEFAULT (0),
        [CreatedBy] INT NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_QuestionBankItems_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_QuestionBankItems_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [UQ_QuestionBankItems_ExternalKey] UNIQUE ([ExternalKey])
    );
    CREATE INDEX [IX_QuestionBankItems_Filter] ON [QuestionBankItems]([BankType], [Status], [Difficulty], [TrackKey]);
    CREATE INDEX [IX_QuestionBankItems_Parent] ON [QuestionBankItems]([ParentSeedId]);
    CREATE INDEX [IX_QuestionBankItems_Status_Updated] ON [QuestionBankItems]([Status], [UpdatedAt] DESC);
END;

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'QuestionReports')
BEGIN
    CREATE TABLE [QuestionReports] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [QuestionItemId] BIGINT NOT NULL,
        [SessionId] INT NULL,
        [UserID] INT NOT NULL,
        [Reason] NVARCHAR(40) NOT NULL CONSTRAINT [DF_QuestionReports_Reason] DEFAULT (N'other'),
        [Detail] NVARCHAR(500) NOT NULL,
        [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_QuestionReports_Status] DEFAULT (N'open'),
        [ResolvedBy] INT NULL,
        [ResolvedAt] DATETIME2 NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_QuestionReports_CreatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_QuestionReports_Item] FOREIGN KEY ([QuestionItemId])
            REFERENCES [QuestionBankItems]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_QuestionReports_Item_Status] ON [QuestionReports]([QuestionItemId], [Status]);
    CREATE INDEX [IX_QuestionReports_User_Created] ON [QuestionReports]([UserID], [CreatedAt] DESC);
END;

-- 49. Bảng Phân bậc Năng lực Thích ứng 3 Cấp StudentTrackLevels & Cột mở rộng InterviewRuns (SMARTCV-81)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StudentTrackLevels')
BEGIN
    CREATE TABLE [StudentTrackLevels] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserID] INT NOT NULL,
        [TrackKey] NVARCHAR(40) NOT NULL,
        [CurrentLevel] TINYINT NOT NULL CONSTRAINT [DF_StudentTrackLevels_Level] DEFAULT (1),
        [PassStreak] TINYINT NOT NULL CONSTRAINT [DF_StudentTrackLevels_PassStreak] DEFAULT (0),
        [FailStreak] TINYINT NOT NULL CONSTRAINT [DF_StudentTrackLevels_FailStreak] DEFAULT (0),
        [TotalRuns] INT NOT NULL CONSTRAINT [DF_StudentTrackLevels_TotalRuns] DEFAULT (0),
        [BestScore] INT NOT NULL CONSTRAINT [DF_StudentTrackLevels_BestScore] DEFAULT (0),
        [LastRunId] INT NULL,
        [LastLevelChange] NVARCHAR(20) NULL,
        [LastLevelChangeAt] DATETIME2 NULL,
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_StudentTrackLevels_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [UQ_StudentTrackLevels_User_Track] UNIQUE ([UserID], [TrackKey]),
        CONSTRAINT [FK_StudentTrackLevels_Users] FOREIGN KEY ([UserID])
            REFERENCES [Users]([UserID]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_StudentTrackLevels_User] ON [StudentTrackLevels]([UserID]);
END;

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewRuns')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'TargetTrackKey')
        ALTER TABLE [InterviewRuns] ADD [TargetTrackKey] NVARCHAR(40) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'DifficultyLevel')
        ALTER TABLE [InterviewRuns] ADD [DifficultyLevel] TINYINT NOT NULL CONSTRAINT [DF_InterviewRuns_DifficultyLevel] DEFAULT (1);

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'LevelOutcomeJson')
        ALTER TABLE [InterviewRuns] ADD [LevelOutcomeJson] NVARCHAR(MAX) NULL;
END;

-- 50. Bảng Hệ thống Phỏng vấn Online Chính thức Doanh nghiệp & Quy chế Proctoring tập trung (PHẦN IV - 4A)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EnterpriseAssessments')
BEGIN
    CREATE TABLE [EnterpriseAssessments] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [CompanyID] INT NOT NULL,
        [RecruiterUserID] INT NOT NULL,
        [ApplicationID] INT NULL,
        [CandidateUserID] INT NOT NULL,
        [JobID] INT NULL,
        [Title] NVARCHAR(255) NOT NULL,
        [Status] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EnterpriseAssessments_Status] DEFAULT (N'draft'),
        [TimeLimitMinutes] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_TimeLimit] DEFAULT (30),
        [MaxOutCount] TINYINT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_MaxOutCount] DEFAULT (3),
        [MaxOutSeconds] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_MaxOutSeconds] DEFAULT (30),
        [ExpiresAt] DATETIME2 NULL,
        [SentAt] DATETIME2 NULL,
        [StartedAt] DATETIME2 NULL,
        [SubmittedAt] DATETIME2 NULL,
        [SubmitReason] NVARCHAR(120) NULL,
        [Round1Score] INT NULL,
        [Round2Score] INT NULL,
        [OverallScore] INT NULL,
        [IntegrityScore] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_IntegrityScore] DEFAULT (100),
        [IntegrityVerdict] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EnterpriseAssessments_IntegrityVerdict] DEFAULT (N'clean'),
        [OutOfFocusCount] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_OutOfFocusCount] DEFAULT (0),
        [TotalOutSeconds] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_TotalOutSeconds] DEFAULT (0),
        [ProctoringLogJson] NVARCHAR(MAX) NULL,
        [ViolationSnapshotsJson] NVARCHAR(MAX) NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_EnterpriseAssessments_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_EnterpriseAssessments_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_EnterpriseAssessments_Companies] FOREIGN KEY ([CompanyID])
            REFERENCES [Companies]([CompanyID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EnterpriseAssessments_Recruiter] FOREIGN KEY ([RecruiterUserID])
            REFERENCES [Users]([UserID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EnterpriseAssessments_Candidate] FOREIGN KEY ([CandidateUserID])
            REFERENCES [Users]([UserID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EnterpriseAssessments_Applications] FOREIGN KEY ([ApplicationID])
            REFERENCES [Applications]([ApplicationID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EnterpriseAssessments_Jobs] FOREIGN KEY ([JobID])
            REFERENCES [Jobs]([JobID]) ON DELETE NO ACTION
    );
    CREATE INDEX [IX_EnterpriseAssessments_Company_App_Id]
        ON [EnterpriseAssessments]([CompanyID], [ApplicationID], [Id] DESC);
    CREATE INDEX [IX_EnterpriseAssessments_Candidate_Status_Id]
        ON [EnterpriseAssessments]([CandidateUserID], [Status], [Id] DESC);
END;

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EnterpriseAssessmentQuestions')
BEGIN
    CREATE TABLE [EnterpriseAssessmentQuestions] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [AssessmentId] INT NOT NULL,
        [SourceType] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_Source] DEFAULT (N'hr_custom'),
        [RoundType] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_RoundType] DEFAULT (N'star_qa'),
        [RoundNumber] TINYINT NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_RoundNum] DEFAULT (2),
        [SortOrder] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_SortOrder] DEFAULT (0),
        [Topic] NVARCHAR(180) NULL,
        [QuestionText] NVARCHAR(MAX) NOT NULL,
        [PayloadJson] NVARCHAR(MAX) NULL,
        [CandidateAnswerJson] NVARCHAR(MAX) NULL,
        [AiScore] INT NULL,
        [AiFeedback] NVARCHAR(MAX) NULL,
        [GradedAt] DATETIME2 NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_CreatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_EnterpriseAssessmentQuestions_Assessment] FOREIGN KEY ([AssessmentId])
            REFERENCES [EnterpriseAssessments]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_EnterpriseAssessmentQuestions_Assessment_Round]
        ON [EnterpriseAssessmentQuestions]([AssessmentId], [RoundNumber], [SortOrder]);
END;

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewConfigs')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewConfigs') AND name = 'EnterpriseMaxOutCount')
        ALTER TABLE [InterviewConfigs] ADD [EnterpriseMaxOutCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_EntMaxOutCount] DEFAULT (3);

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewConfigs') AND name = 'EnterpriseMaxOutSeconds')
        ALTER TABLE [InterviewConfigs] ADD [EnterpriseMaxOutSeconds] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_EntMaxOutSec] DEFAULT (30);
END;

-- 51. Nới lỏng InterviewSessions.ResumeID sang INT NULL phục vụ chế độ Luyện theo chuyên ngành (không bắt buộc CV)
IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID('InterviewSessions')
      AND name = 'ResumeID'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE [InterviewSessions] ALTER COLUMN [ResumeID] INT NULL;
END;
