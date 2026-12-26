using Microsoft.EntityFrameworkCore;
using DoAnCS.Models;

namespace DoAnCS.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<User> Users { get; set; }
        public DbSet<UpgradeRequest> UpgradeRequests { get; set; }
        public DbSet<Template> Templates { get; set; }
        public DbSet<Company> Companies { get; set; }
        public DbSet<Resume> Resumes { get; set; }
        public DbSet<ResumeSection> ResumeSections { get; set; }
        public DbSet<Skill> Skills { get; set; }
        public DbSet<ResumeSkill> ResumeSkills { get; set; }
        public DbSet<Job> Jobs { get; set; }
        public DbSet<Application> Applications { get; set; }
        public DbSet<AILog> AILogs { get; set; }
        public DbSet<ResumeExport> ResumeExports { get; set; }
        public DbSet<ContactMessage> ContactMessages { get; set; }
        public DbSet<GeminiConfig> GeminiConfigs { get; set; }
        public DbSet<VueTemplate> VueTemplates { get; set; }
        public DbSet<SavedCandidate> SavedCandidates { get; set; }
        public DbSet<CVMatchResult> CVMatchResults { get; set; }
        public DbSet<CVEmbedding> CVEmbeddings { get; set; }
        public DbSet<SiteFeedback> SiteFeedbacks { get; set; }
        public DbSet<TestRun> TestRuns { get; set; }
        public DbSet<TestCaseDetail> TestCaseDetails { get; set; }
        public DbSet<TestStep> TestSteps { get; set; }
        public DbSet<InterviewSession> InterviewSessions { get; set; }
        public DbSet<InterviewMessage> InterviewMessages { get; set; }
        public DbSet<RecruiterInterviewPrep> RecruiterInterviewPreps { get; set; }
        public DbSet<Notification> Notifications { get; set; } // Bảng thông báo hệ thống
        public DbSet<InterviewSchedule> InterviewSchedules { get; set; } // Bảng lịch phỏng vấn
        public DbSet<JobOffer> JobOffers { get; set; } // Bảng thư mời nhận việc
        public DbSet<SavedJob> SavedJobs { get; set; } // Bảng lưu việc làm yêu thích
        public DbSet<CoverLetter> CoverLetters { get; set; } // Bảng quản lý thư xin việc Cover Letter
        public DbSet<CanvasTemplate> CanvasTemplates { get; set; } // Danh mục mẫu CV Canvas Studio
        public DbSet<ResumeCanvasDocument> ResumeCanvasDocuments { get; set; } // Cấu trúc trang A4 của CV Canvas (1-1)
        public DbSet<ResumeCanvasAsset> ResumeCanvasAssets { get; set; } // Tài nguyên ảnh tải lên trong Canvas Studio
        public DbSet<ApplicationTracker> ApplicationTrackers { get; set; } // Thẻ theo dõi ứng tuyển Kanban (SMARTCV-19)
        public DbSet<ApplicationStatusHistory> ApplicationStatusHistories { get; set; } // Lịch sử chuyển trạng thái Kanban
        public DbSet<UserKanbanConfig> UserKanbanConfigs { get; set; } // Cấu hình luồng chuyển trạng thái Kanban theo User
        public DbSet<CandidateInterviewEvent> CandidateInterviewEvents { get; set; } // Lịch phỏng vấn & nhắc hẹn cá nhân (SMARTCV-21)
        public DbSet<RecruitmentNote> RecruitmentNotes { get; set; } // Ghi chú tuyển dụng có cấu trúc (SMARTCV-21)
        public DbSet<CompanyJoinRequest> CompanyJoinRequests { get; set; } // Yêu cầu HR gia nhập doanh nghiệp (SEC-02)
        public DbSet<ResumeViewDailyStat> ResumeViewDailyStats { get; set; } // Thống kê lượt xem CV tổng hợp theo ngày
        public DbSet<ResumeViewDedupKey> ResumeViewDedupKeys { get; set; } // Khóa băm ẩn danh chống trùng lặp lượt xem theo ngày
        public DbSet<CompanyReview> CompanyReviews { get; set; } // Đánh giá Công ty IT ẩn danh theo 5 tiêu chí
        public DbSet<GitEvaluation> GitEvaluations { get; set; } // Cache 24h kết quả chấm điểm GitHub/GitLab (SMARTCV-77)
        public DbSet<UserProfileBlock> UserProfileBlocks { get; set; } // Kho thông tin cá nhân tái sử dụng Profile Vault (SMARTCV-72)
        public DbSet<InterviewConfig> InterviewConfigs { get; set; } // Cấu hình phòng luyện phỏng vấn động (SMARTCV-84)
        public DbSet<InterviewRun> InterviewRuns { get; set; } // Phiên luyện phỏng vấn 2 vòng (SMARTCV-83 / SMARTCV-84)
        public DbSet<QuestionBankItem> QuestionBankItems { get; set; } // Kho đề IT chuẩn hóa duyệt 2 bước (SMARTCV-82)
        public DbSet<QuestionReport> QuestionReports { get; set; } // Báo lỗi câu hỏi từ ứng viên (SMARTCV-82)
        public DbSet<StudentTrackLevel> StudentTrackLevels { get; set; } // Phân bậc năng lực thích ứng 3 cấp (SMARTCV-81)
        public DbSet<EnterpriseAssessment> EnterpriseAssessments { get; set; } // Đề PV Online Chính thức của Doanh nghiệp (PHẦN IV)
        public DbSet<EnterpriseAssessmentQuestion> EnterpriseAssessmentQuestions { get; set; } // Câu hỏi Đề PV Online Doanh nghiệp (PHẦN IV)

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Cấu hình quan hệ 1-N giữa TestRun và TestCaseDetail
            modelBuilder.Entity<TestCaseDetail>()
                .HasOne(td => td.TestRun)
                .WithMany(tr => tr.Details)
                .HasForeignKey(td => td.TestRunID)
                .OnDelete(DeleteBehavior.Cascade);

            // Cấu hình khóa chính hỗn hợp cho ResumeSkill
            modelBuilder.Entity<ResumeSkill>()
                .HasKey(rs => new { rs.ResumeID, rs.SkillID });

            // Ràng buộc 1-N giữa User và Resume
            modelBuilder.Entity<Resume>()
                .HasOne(r => r.User)
                .WithMany(u => u.Resumes)
                .HasForeignKey(r => r.UserID);

            // Gỡ ràng buộc bắt buộc cho TemplateID để hỗ trợ VueTemplate
            modelBuilder.Entity<Resume>()
                .HasOne(r => r.Template)
                .WithMany()
                .HasForeignKey(r => r.TemplateID)
                .IsRequired(false);

            // SMARTCV-7: Cấu hình quan hệ tự tham chiếu cho Resume (CV gốc và các phiên bản con)
            modelBuilder.Entity<Resume>()
                .HasOne(r => r.ParentResume)
                .WithMany(r => r.ChildVersions)
                .HasForeignKey(r => r.ParentResumeID)
                .OnDelete(DeleteBehavior.ClientSetNull);

            // SMARTCV-7: Cấu hình quan hệ Resume -> TargetJob
            modelBuilder.Entity<Resume>()
                .HasOne(r => r.TargetJob)
                .WithMany()
                .HasForeignKey(r => r.TargetJobID)
                .OnDelete(DeleteBehavior.SetNull);

            // Cấu hình quan hệ không cascade delete để tránh Multiple Cascade Paths lỗi SQL Server
            modelBuilder.Entity<InterviewSession>()
                .HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<InterviewSession>()
                .HasOne(s => s.Job)
                .WithMany()
                .HasForeignKey(s => s.JobID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<InterviewSession>()
                .HasOne(s => s.Resume)
                .WithMany()
                .HasForeignKey(s => s.ResumeID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<InterviewSession>()
                .HasOne(s => s.Recruiter)
                .WithMany()
                .HasForeignKey(s => s.AssignedByRecruiterID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<InterviewMessage>()
                .HasOne(m => m.Session)
                .WithMany(s => s.Messages)
                .HasForeignKey(m => m.SessionID)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RecruiterInterviewPrep>()
                .HasOne(p => p.Recruiter)
                .WithMany()
                .HasForeignKey(p => p.RecruiterID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RecruiterInterviewPrep>()
                .HasOne(p => p.Resume)
                .WithMany()
                .HasForeignKey(p => p.ResumeID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RecruiterInterviewPrep>()
                .HasOne(p => p.Job)
                .WithMany()
                .HasForeignKey(p => p.JobID)
                .OnDelete(DeleteBehavior.Restrict);

            // Cấu hình quan hệ Notification -> User (cascade delete khi xóa User)
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserID)
                .OnDelete(DeleteBehavior.Cascade);

            // SMARTCV-82: Chỉ mục duy nhất cho ExternalKey và quan hệ 1-N QuestionBankItem -> QuestionReports
            modelBuilder.Entity<QuestionBankItem>()
                .HasIndex(q => q.ExternalKey)
                .IsUnique();

            modelBuilder.Entity<QuestionReport>()
                .HasOne(r => r.QuestionItem)
                .WithMany(q => q.Reports)
                .HasForeignKey(r => r.QuestionItemId)
                .OnDelete(DeleteBehavior.Cascade);

            // SMARTCV-81: Chỉ mục duy nhất (UserID, TrackKey) cho phân bậc năng lực thích ứng 3 cấp
            modelBuilder.Entity<StudentTrackLevel>()
                .HasIndex(s => new { s.UserID, s.TrackKey })
                .IsUnique();

            modelBuilder.Entity<StudentTrackLevel>()
                .HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserID)
                .OnDelete(DeleteBehavior.Cascade);

            // PHẦN IV: Đề PV Online Chính thức Doanh nghiệp — khóa ngoại NO ACTION chống Multiple Cascade Paths
            modelBuilder.Entity<EnterpriseAssessment>()
                .HasOne(a => a.Company)
                .WithMany()
                .HasForeignKey(a => a.CompanyID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EnterpriseAssessment>()
                .HasOne(a => a.RecruiterUser)
                .WithMany()
                .HasForeignKey(a => a.RecruiterUserID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EnterpriseAssessment>()
                .HasOne(a => a.CandidateUser)
                .WithMany()
                .HasForeignKey(a => a.CandidateUserID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EnterpriseAssessment>()
                .HasOne(a => a.Application)
                .WithMany()
                .HasForeignKey(a => a.ApplicationID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EnterpriseAssessment>()
                .HasOne(a => a.Job)
                .WithMany()
                .HasForeignKey(a => a.JobID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EnterpriseAssessment>()
                .HasIndex(a => new { a.CompanyID, a.ApplicationID, a.Id });

            modelBuilder.Entity<EnterpriseAssessment>()
                .HasIndex(a => new { a.CandidateUserID, a.Status, a.Id });

            modelBuilder.Entity<EnterpriseAssessmentQuestion>()
                .HasOne(q => q.Assessment)
                .WithMany(a => a.Questions)
                .HasForeignKey(q => q.AssessmentId)
                .OnDelete(DeleteBehavior.Cascade);

            // Seed mặc định cho bảng cấu hình Gemini
            modelBuilder.Entity<GeminiConfig>().HasData(new GeminiConfig
            {
                Id = 1,
                ApiKey = "",
                ModelName = "gemini-2.5-flash",
                Temperature = 0.7,
                MaxOutputTokens = 2048,
                SystemInstruction = "Bạn là trợ lý ảo hỗ trợ đánh giá CV.",
                UserRateLimit = 10,
                TotalTokensUsed = 0
            });
            // Cấu hình quan hệ 1-1 cho InterviewSchedule (Xóa đơn ứng tuyển thì tự động xóa lịch phỏng vấn liên quan)
            modelBuilder.Entity<InterviewSchedule>()
                .HasOne(s => s.Application)
                .WithOne(a => a.InterviewSchedule)
                .HasForeignKey<InterviewSchedule>(s => s.ApplicationID)
                .OnDelete(DeleteBehavior.Cascade);

            // Cấu hình quan hệ 1-1 cho JobOffer (Xóa đơn ứng tuyển thì tự động xóa Offer nhận việc liên quan)
            modelBuilder.Entity<JobOffer>()
                .HasOne(o => o.Application)
                .WithOne(a => a.JobOffer)
                .HasForeignKey<JobOffer>(o => o.ApplicationID)
                .OnDelete(DeleteBehavior.Cascade);

            // Cấu hình các cột string trong Job thành nullable ở mức database để tránh lỗi SqlNullValueException với dữ liệu cũ
            modelBuilder.Entity<Job>(entity =>
            {
                entity.Property(j => j.Location).IsRequired(false);
                entity.Property(j => j.Description).IsRequired(false);
                entity.Property(j => j.Requirements).IsRequired(false);
                entity.Property(j => j.Salary).IsRequired(false);
            });

            // Cấu hình Unique Index và quan hệ cho SavedJob (Tránh lưu trùng lặp)
            modelBuilder.Entity<SavedJob>()
                .HasIndex(s => new { s.UserId, s.JobId })
                .IsUnique();

            // Cấu hình quan hệ và chỉ mục cho CoverLetter
            modelBuilder.Entity<CoverLetter>(entity =>
            {
                entity.HasOne(cl => cl.User)
                      .WithMany()
                      .HasForeignKey(cl => cl.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(cl => cl.Resume)
                      .WithMany()
                      .HasForeignKey(cl => cl.ResumeId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(cl => cl.Job)
                      .WithMany()
                      .HasForeignKey(cl => cl.JobId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasIndex(cl => cl.UserId);
            });

            // Cấu hình kiến trúc CSDL cho SmartCV Canvas Studio
            modelBuilder.Entity<CanvasTemplate>(entity =>
            {
                entity.HasIndex(ct => ct.TemplateKey).IsUnique();
            });

            modelBuilder.Entity<Resume>(entity =>
            {
                entity.Property(r => r.EditorType)
                      .HasMaxLength(20)
                      .HasDefaultValue("vue");

                entity.HasIndex(r => r.EditorType);

                entity.HasOne(r => r.CanvasTemplate)
                      .WithMany()
                      .HasForeignKey(r => r.CanvasTemplateId)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<ResumeCanvasDocument>(entity =>
            {
                entity.HasKey(d => d.ResumeID);

                entity.HasOne(d => d.Resume)
                      .WithOne(r => r.CanvasDocument)
                      .HasForeignKey<ResumeCanvasDocument>(d => d.ResumeID)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ResumeCanvasAsset>(entity =>
            {
                entity.HasOne(a => a.Resume)
                      .WithMany(r => r.CanvasAssets)
                      .HasForeignKey(a => a.ResumeID)
                      .OnDelete(DeleteBehavior.Cascade);

                // Dùng Restrict trên UserID để tránh lỗi Multiple Cascade Paths trên SQL Server (Users -> Resumes -> ResumeCanvasAssets)
                entity.HasOne(a => a.User)
                      .WithMany()
                      .HasForeignKey(a => a.UserID)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(a => a.ResumeID);
            });

            // Cấu hình CSDL cho Bảng Kanban theo dõi ứng tuyển (SMARTCV-19)
            modelBuilder.Entity<ApplicationTracker>(entity =>
            {
                entity.HasIndex(t => new { t.UserID, t.JobID }).IsUnique();
                entity.HasIndex(t => new { t.UserID, t.KanbanStatus });
                entity.HasIndex(t => t.ApplicationID);

                entity.HasOne(t => t.User)
                      .WithMany()
                      .HasForeignKey(t => t.UserID)
                      .OnDelete(DeleteBehavior.Cascade);

                // Dùng NoAction để tránh Multiple Cascade Paths trên SQL Server
                entity.HasOne(t => t.Job)
                      .WithMany()
                      .HasForeignKey(t => t.JobID)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(t => t.Resume)
                      .WithMany()
                      .HasForeignKey(t => t.ResumeID)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(t => t.Application)
                      .WithMany()
                      .HasForeignKey(t => t.ApplicationID)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<ApplicationStatusHistory>(entity =>
            {
                entity.HasIndex(h => new { h.TrackerID, h.ChangedAt });

                entity.HasOne(h => h.Tracker)
                      .WithMany(t => t.StatusHistories)
                      .HasForeignKey(h => h.TrackerID)
                      .OnDelete(DeleteBehavior.Cascade);

                // Dùng NoAction trên UserID để tránh Multiple Cascade Paths (Users -> ApplicationTrackers -> ApplicationStatusHistories)
                entity.HasOne(h => h.User)
                      .WithMany()
                      .HasForeignKey(h => h.UserID)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<UserKanbanConfig>(entity =>
            {
                entity.HasIndex(c => c.UserID).IsUnique();

                entity.HasOne(c => c.User)
                      .WithMany()
                      .HasForeignKey(c => c.UserID)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Cấu hình CSDL cho Lịch phỏng vấn & Ghi chú tuyển dụng (SMARTCV-21)
            modelBuilder.Entity<CandidateInterviewEvent>(entity =>
            {
                entity.HasIndex(e => new { e.UserID, e.ScheduledAtUtc });
                entity.HasIndex(e => e.TrackerID);
                entity.HasIndex(e => new { e.Status, e.ReminderEnabled, e.ScheduledAtUtc });
                entity.HasIndex(e => new { e.UserID, e.SourceScheduleID })
                      .HasFilter("[SourceScheduleID] IS NOT NULL")
                      .IsUnique();

                entity.HasOne(e => e.Tracker)
                      .WithMany()
                      .HasForeignKey(e => e.TrackerID)
                      .OnDelete(DeleteBehavior.Cascade);

                // Dùng NoAction để tránh Multiple Cascade Paths trên SQL Server
                entity.HasOne(e => e.User)
                      .WithMany()
                      .HasForeignKey(e => e.UserID)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(e => e.SourceSchedule)
                      .WithMany()
                      .HasForeignKey(e => e.SourceScheduleID)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<RecruitmentNote>(entity =>
            {
                entity.HasIndex(n => new { n.UserID, n.TrackerID, n.IsPinned, n.UpdatedAt });

                entity.HasOne(n => n.Tracker)
                      .WithMany()
                      .HasForeignKey(n => n.TrackerID)
                      .OnDelete(DeleteBehavior.Cascade);

                // Dùng NoAction để tránh Multiple Cascade Paths trên SQL Server
                entity.HasOne(n => n.User)
                      .WithMany()
                      .HasForeignKey(n => n.UserID)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(n => n.InterviewEvent)
                      .WithMany(e => e.LinkedNotes)
                      .HasForeignKey(n => n.EventID)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            // Cấu hình CSDL cho Bảo mật Doanh nghiệp (SEC-02) & Đối soát PayOS (SEC-01)
            modelBuilder.Entity<Company>(entity =>
            {
                entity.HasIndex(c => c.OwnerUserID);

                entity.HasOne(c => c.OwnerUser)
                      .WithMany()
                      .HasForeignKey(c => c.OwnerUserID)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<CompanyJoinRequest>(entity =>
            {
                entity.HasIndex(r => new { r.CompanyID, r.Status });
                entity.HasIndex(r => new { r.UserID, r.Status });

                entity.HasOne(r => r.User)
                      .WithMany()
                      .HasForeignKey(r => r.UserID)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(r => r.Company)
                      .WithMany(c => c.JoinRequests)
                      .HasForeignKey(r => r.CompanyID)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(r => r.ReviewedByUser)
                      .WithMany()
                      .HasForeignKey(r => r.ReviewedByUserID)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<UpgradeRequest>(entity =>
            {
                entity.HasIndex(u => u.OrderCode);
            });

            // Filtered Unique Index cho Slug chia sẻ công khai (tránh trùng và cho phép nhiều NULL)
            modelBuilder.Entity<Resume>()
                .HasIndex(r => r.Slug)
                .IsUnique()
                .HasFilter("[Slug] IS NOT NULL")
                .HasDatabaseName("UX_Resumes_Slug");

            // Cấu hình Analytics lượt xem CV (Privacy-by-Design)
            modelBuilder.Entity<ResumeViewDailyStat>(entity =>
            {
                entity.Property(s => s.ViewDateUtc).HasColumnType("date");

                entity.HasIndex(s => new
                {
                    s.ResumeID,
                    s.ViewDateUtc,
                    s.SourceChannel,
                    s.ReferrerGroup,
                    s.ViewerType,
                    s.RegionBucket
                })
                .IsUnique()
                .HasDatabaseName("UX_ResumeViewDailyStats_Key");

                entity.HasIndex(s => s.ViewDateUtc)
                      .HasDatabaseName("IX_ResumeViewDailyStats_Date");

                entity.HasOne(s => s.Resume)
                      .WithMany(r => r.ViewDailyStats)
                      .HasForeignKey(s => s.ResumeID)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ResumeViewDedupKey>(entity =>
            {
                entity.Property(k => k.ViewDateUtc).HasColumnType("date");
                entity.Property(k => k.VisitorHash).HasColumnType("CHAR(64)");

                entity.HasIndex(k => new { k.ResumeID, k.ViewDateUtc, k.VisitorHash })
                      .IsUnique()
                      .HasDatabaseName("UX_ResumeViewDedupKeys_Resume_Date_Hash");

                entity.HasIndex(k => k.ViewDateUtc)
                      .HasDatabaseName("IX_ResumeViewDedupKeys_Date");

                entity.HasOne(k => k.Resume)
                      .WithMany(r => r.ViewDedupKeys)
                      .HasForeignKey(k => k.ResumeID)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Cấu hình bảng Đánh giá Công ty IT 5 tiêu chí (mỗi User tối đa 1 đánh giá / công ty)
            modelBuilder.Entity<CompanyReview>(entity =>
            {
                entity.HasIndex(r => new { r.CompanyID, r.UserID })
                      .IsUnique()
                      .HasDatabaseName("UX_CompanyReviews_Company_User");

                entity.HasIndex(r => r.CompanyID)
                      .HasDatabaseName("IX_CompanyReviews_CompanyID");

                entity.HasOne(r => r.Company)
                      .WithMany(c => c.Reviews)
                      .HasForeignKey(r => r.CompanyID)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(r => r.User)
                      .WithMany()
                      .HasForeignKey(r => r.UserID)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // Cấu hình bảng Cache Đánh giá GitHub / GitLab (SMARTCV-77 & SMARTCV-78)
            modelBuilder.Entity<GitEvaluation>(entity =>
            {
                entity.HasIndex(g => new { g.NormalizedTarget, g.EvalMode })
                      .HasDatabaseName("IX_GitEvaluations_Target_Mode");

                entity.HasIndex(g => g.ApplicationId)
                      .HasDatabaseName("IX_GitEvaluations_ApplicationId");

                entity.HasIndex(g => g.ResumeId)
                      .HasDatabaseName("IX_GitEvaluations_ResumeId");

                entity.HasOne(g => g.User)
                      .WithMany()
                      .HasForeignKey(g => g.UserId)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            // Cấu hình bảng Kho cá nhân Profile Vault (SMARTCV-72)
            modelBuilder.Entity<UserProfileBlock>(entity =>
            {
                entity.HasIndex(b => new { b.UserID, b.Category, b.DisplayOrder })
                      .HasDatabaseName("IX_UserProfileBlocks_User_Category_Order");

                entity.HasOne(b => b.User)
                      .WithMany()
                      .HasForeignKey(b => b.UserID)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Cấu hình telemetry token & chi phí trên AILogs (SMARTCV-84)
            modelBuilder.Entity<AILog>(entity =>
            {
                entity.Property(a => a.EstimatedCostUsd).HasPrecision(10, 6);
                entity.HasIndex(a => new { a.CreatedAt, a.ApiProvider })
                      .HasDatabaseName("IX_AILogs_CreatedAt_ApiProvider");
            });

            // Cấu hình precision cho bảng InterviewConfigs (SMARTCV-84)
            modelBuilder.Entity<InterviewConfig>(entity =>
            {
                entity.Property(c => c.QuizMinutesPerQuestion).HasPrecision(4, 1);
                entity.Property(c => c.CodeMinutesPerQuestion).HasPrecision(4, 1);
                entity.Property(c => c.CaseMinutesPerQuestion).HasPrecision(4, 1);
                entity.Property(c => c.StarMinutesPerQuestion).HasPrecision(4, 1);
            });

            // Cấu hình bảng Phiên phỏng vấn 2 vòng InterviewRuns (SMARTCV-83 / SMARTCV-84)
            modelBuilder.Entity<InterviewRun>(entity =>
            {
                entity.HasIndex(r => new { r.UserID, r.StartedAt })
                      .HasDatabaseName("IX_InterviewRuns_User_StartedAt");

                entity.HasOne(r => r.User)
                      .WithMany()
                      .HasForeignKey(r => r.UserID)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<InterviewSession>()
                .HasIndex(s => s.RunId)
                .HasDatabaseName("IX_InterviewSessions_RunId");
        }
    }
}