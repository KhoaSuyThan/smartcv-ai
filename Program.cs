using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Services;
using Microsoft.AspNetCore.HttpOverrides;
using PayOS;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning) // Bỏ bớt log hệ thống thừa
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", Serilog.Events.LogEventLevel.Information) // Hiển thị thông tin cổng lắng nghe (Now listening on / Application started)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/app-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
// OPS-01: Khởi tạo thông tin môi trường & ContentRootPath tập trung (không dùng Directory.GetCurrentDirectory)
AppRuntimeHelper.Initialize(builder.Environment);

var onlineConnectionString = builder.Configuration.GetConnectionString("OnlineConnection");
var localConnectionString = builder.Configuration.GetConnectionString("LocalConnection");

string activeConnectionString = !string.IsNullOrEmpty(onlineConnectionString) ? onlineConnectionString : (localConnectionString ?? string.Empty);
// OPS-01: Không in Connection String ra console/log để tránh lộ thông tin xác thực CSDL
Log.Information("Database connection target: {Target}", !string.IsNullOrEmpty(onlineConnectionString) ? "OnlineConnection" : "LocalConnection");
// --- 1. ĐĂNG KÝ SERVICES ---
builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");
builder.Services.AddSignalR();
builder.Services.AddScoped<JobApiService>();
builder.Services.AddHttpClient();
builder.Services.AddHttpClient("VoiceTtsClient", client =>
{
    var ttsTimeout = builder.Configuration.GetValue<int>("VoiceTts:TimeoutSeconds", 20);
    client.Timeout = TimeSpan.FromSeconds(ttsTimeout);
});
builder.Services.AddHttpClient("github", client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("SmartCV-GitEvaluator/2.0");
});
builder.Services.AddSingleton<IOllamaConcurrencyGate, OllamaConcurrencyGate>(); // Giới hạn luồng đồng thời chống nghẽn Ollama Local
builder.Services.AddScoped<IAIService, GeminiService>();
builder.Services.AddScoped<IAiQuotaService, AiQuotaService>(); 
builder.Services.AddScoped<IOllamaService, OllamaService>(); // Đăng ký dịch vụ Local AI Ollama
builder.Services.AddSingleton<IAtsGroundingService, AtsGroundingService>(); // Hậu kiểm Grounding chống ảo giác cho QLoRA ATS
builder.Services.AddSingleton<IPdfExportSyncService, PdfExportSyncService>(); // Xuất PDF HTML -> A4 hỗ trợ VI/EN/JP/KR/CN qua Playwright
builder.Services.AddSingleton<IAiBenchmarkSnapshotService, AiBenchmarkSnapshotService>(); // Đọc số liệu benchmark RQ1–RQ4 cho trang AI Showcase
builder.Services.AddScoped<ICvParsingService, CvParsingService>(); // Dịch vụ bóc tách CV PDF và chuẩn hóa sang Vue Schema
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddSingleton<IBackgroundEmailQueue, BackgroundEmailQueue>();
builder.Services.AddHostedService<BackgroundEmailWorker>();
builder.Services.AddScoped<IAutomationTestRunner, AutomationTestRunner>();
builder.Services.AddScoped<IResumeDataExtractor, ResumeDataExtractor>(); // Trích xuất dữ liệu CV sạch cho Semantic Matching
builder.Services.AddScoped<IJobMatchingAiService, JobMatchingAiService>(); // Dịch vụ AI so khớp ngữ nghĩa Job Matching
builder.Services.AddSingleton<IJobVectorIndexService, JobVectorIndexService>(); // Chỉ mục vector toàn bộ việc làm (< 50ms)
builder.Services.AddHostedService<JobVectorIndexWarmupService>(); // Warm-up nền chỉ mục vector tin tuyển dụng lúc khởi động
builder.Services.AddScoped<IApplicationKanbanService, ApplicationKanbanService>(); // Bảng Kanban theo dõi ứng tuyển (SMARTCV-19)
builder.Services.AddScoped<IInterviewScheduleService, InterviewScheduleService>(); // Lịch phỏng vấn & ghi chú tuyển dụng (SMARTCV-21)
builder.Services.AddSingleton<IFillerWordAnalysisService, FillerWordAnalysisService>(); // Phân tích từ ngập ngừng transcript (SMARTCV-25)
builder.Services.Configure<DoAnCS.Models.Dtos.VoiceWpmOptions>(builder.Configuration.GetSection("VoiceWpm"));
builder.Services.AddSingleton<ISpeechWpmService, SpeechWpmService>(); // Đo tốc độ nói WPM & thời lượng nói thực (SMARTCV-24)
builder.Services.AddSingleton<IEmotionDeliveryService, EmotionDeliveryService>(); // Phân tích phong thái đa phương thức FACS 52 chiều (SMARTCV-83)
builder.Services.AddSingleton<IInterviewEmotionConfigService, InterviewEmotionConfigService>(); // Công tắc Admin bật/tắt Emotion Tracking (SMARTCV-83)
builder.Services.AddScoped<IInterviewConfigService, InterviewConfigService>(); // Cấu hình phòng phỏng vấn động (SMARTCV-84)
builder.Services.AddScoped<ISystemTelemetryService, SystemTelemetryService>(); // Giám sát AI & tài nguyên hệ thống (SMARTCV-84)
builder.Services.AddSingleton<IInterviewQuestionBankService, InterviewQuestionBankService>(); // Ngân hàng đề luyện tập 680+ bài chuẩn hóa duyệt 2 bước (SMARTCV-82)
builder.Services.AddScoped<IAdaptiveLevelService, AdaptiveLevelService>(); // Phân bậc năng lực thích ứng 3 cấp theo chuyên ngành IT (SMARTCV-81)
builder.Services.AddSingleton<InterviewAiBackgroundService>(); // Hàng đợi tuần tự chấm STAR & sinh câu hỏi Vòng 2 chạy ngầm (SMARTCV-79)
builder.Services.AddHostedService(sp => sp.GetRequiredService<InterviewAiBackgroundService>());
builder.Services.AddSingleton<IEncryptionService, EncryptionService>(); // Đăng ký dịch vụ mã hóa API Key
builder.Services.AddDataProtection();
builder.Services.AddScoped<IPublicShareAccessService, PublicShareAccessService>(); // Bảo mật chia sẻ Portfolio/CV công khai
builder.Services.AddScoped<ICvViewAnalyticsService, CvViewAnalyticsService>(); // Analytics lượt xem CV (Privacy-by-Design)
builder.Services.AddScoped<ICareerInsightsService, CareerInsightsService>(); // Thống kê lương IT (Hybrid) & Trắc nghiệm định hướng 6 trục
builder.Services.AddScoped<IGitEvaluationService, GitEvaluationService>(); // Engine chấm GitHub/GitLab 4 trụ cột · 12 tiêu chí (SMARTCV-77)
builder.Services.AddScoped<IEnterpriseAssessmentService, EnterpriseAssessmentService>(); // Phỏng vấn Online Chính thức Doanh nghiệp 2 vòng + Proctoring 7 lớp (PHẦN IV)
builder.Services.AddHostedService<ProExpirationService>();
builder.Services.AddHostedService<InterviewReminderBackgroundService>(); // Quét và gửi nhắc hẹn phỏng vấn (SMARTCV-21)
builder.Services.AddHostedService<CvViewAnalyticsRetentionService>(); // Dọn dữ liệu Analytics hết hạn (48h / 90 ngày)

// Đăng ký dịch vụ Health Checks kiểm tra DB và FastAPI Python AI
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("Database")
    .AddCheck<PythonAiHealthCheck>("Python_AI");

// Cấu hình PayOS
var clientId = builder.Configuration["PayOS:ClientId"] ?? throw new Exception("Không tìm thấy PayOS:ClientId");
var apiKey = builder.Configuration["PayOS:ApiKey"] ?? throw new Exception("Không tìm thấy PayOS:ApiKey");
var checksumKey = builder.Configuration["PayOS:ChecksumKey"] ?? throw new Exception("Không tìm thấy PayOS:ChecksumKey");
builder.Services.AddSingleton(new PayOSClient(clientId, apiKey, checksumKey));

// Database Connection
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(activeConnectionString)
           .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning))
);

// --- 2. CẤU HÌNH AUTHENTICATION (CHỈ GỘP VÀO 1 CHỖ NÀY) ---
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultSignInScheme = "ExternalCookies";
})

.AddCookie(options => 
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(24);
    options.Cookie.Name = "CVBuilder_Auth"; // Đặt tên riêng cho Cookie
    // SEC-07: Cấu hình tường minh thuộc tính bảo mật cho Cookie Auth
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    
    // BẢO MẬT: Bắt buộc xác thực một thiết bị mỗi lần Request (Server-side)
    options.Events = new CookieAuthenticationEvents
    {
        OnValidatePrincipal = async context =>
        {
            var userIdClaim = context.Principal?.FindFirst("UserID")?.Value;
            var loginTimeClaim = context.Principal?.FindFirst("LoginTime")?.Value;

            if (int.TryParse(userIdClaim, out int userId) && long.TryParse(loginTimeClaim, out long loginTime))
            {
                // === BƯỚC 1: Kiểm tra Session, IsPro & IsLocked từ RAM Cache (PERF-01: 0 DB query khi cache HIT) ===
                bool? resolvedIsPro = null;
                if (DoAnCS.Services.SessionTracker.TryGetCachedState(userId, out long cachedLoginTime, out bool? cachedIsPro, out bool cachedIsLocked))
                {
                    if (cachedIsLocked || loginTime < cachedLoginTime)
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        return;
                    }
                    resolvedIsPro = cachedIsPro;
                }

                // === BƯỚC 2: Chỉ truy vấn DB 1 lần duy nhất khi cache hết hạn hoặc chưa có trạng thái IsPro ===
                if (!resolvedIsPro.HasValue)
                {
                    var dbContext = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                    var userState = await dbContext.Users
                        .AsNoTracking()
                        .Where(u => u.UserID == userId)
                        .Select(u => new { u.LastLoginTime, u.IsPro, u.IsLocked })
                        .FirstOrDefaultAsync();

                    if (userState != null)
                    {
                        long effectiveLoginTime = userState.LastLoginTime ?? loginTime;
                        DoAnCS.Services.SessionTracker.RefreshCache(userId, effectiveLoginTime, userState.IsPro, userState.IsLocked);

                        if (userState.IsLocked || (userState.LastLoginTime.HasValue && loginTime < userState.LastLoginTime.Value))
                        {
                            context.RejectPrincipal();
                            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                            return;
                        }
                        resolvedIsPro = userState.IsPro;
                    }
                }

                // === BƯỚC 3: Đồng bộ claim IsPro từ trạng thái đã cache (không gọi Users.FindAsync mỗi request) ===
                if (resolvedIsPro.HasValue && context.Principal != null)
                {
                    var isProClaim = context.Principal.HasClaim("IsPro", "True");
                    if (resolvedIsPro.Value != isProClaim)
                    {
                        var identity = context.Principal.Identity as System.Security.Claims.ClaimsIdentity;
                        if (identity != null)
                        {
                            var oldClaim = identity.FindFirst("IsPro");
                            if (oldClaim != null) identity.RemoveClaim(oldClaim);

                            if (resolvedIsPro.Value)
                                identity.AddClaim(new System.Security.Claims.Claim("IsPro", "True"));

                            context.ReplacePrincipal(context.Principal);
                            context.ShouldRenew = true;
                        }
                    }
                }
            }
        }
    };
})

.AddCookie("ExternalCookies", options => 
{
    options.Cookie.Name = "CVBuilder_ExternalAuth";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(15); // Chỉ cần tồn tại trong thời gian ngắn
})

.AddGoogle(options =>
{
    options.ClientId = builder.Configuration["Authentication:Google:ClientId"] ?? "";
    options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"] ?? "";
    options.SignInScheme = "ExternalCookies";
})
.AddFacebook(options =>
{
    options.AppId = builder.Configuration["Authentication:Facebook:AppId"] ?? "";
    options.AppSecret = builder.Configuration["Authentication:Facebook:AppSecret"] ?? "";
    options.SignInScheme = "ExternalCookies";
})
.AddGitHub(options =>
{
    options.ClientId = builder.Configuration["Authentication:GitHub:ClientId"] ?? "";
    options.ClientSecret = builder.Configuration["Authentication:GitHub:ClientSecret"] ?? "";
    options.SignInScheme = "ExternalCookies";
    options.Scope.Add("user:email");
})
.AddLinkedIn(options =>
{
    options.ClientId = builder.Configuration["Authentication:LinkedIn:ClientId"] ?? "";
    options.ClientSecret = builder.Configuration["Authentication:LinkedIn:ClientSecret"] ?? "";
    options.SignInScheme = "ExternalCookies";
});

// --- 3. CẤU HÌNH AUTHORIZATION (PHÂN QUYỀN) ---
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
    options.AddPolicy("RecruiterOnly", policy => policy.RequireRole("Recruiter"));
    options.AddPolicy("CandidateOnly", policy => policy.RequireRole("User"));
});

// Session
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Cấu hình Rate Limiting (Chống Spam API/Form và AI API Endpoints)
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("ContactLimiter", opt =>
    {
        opt.Window = TimeSpan.FromHours(1);
        opt.PermitLimit = 3; // Tối đa 3 tin nhắn
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0;
    });

    // SEC-05: Giới hạn tần suất yêu cầu OTP quên mật khẩu theo IP (chống spam mail/dò tài khoản)
    options.AddPolicy("ForgotPasswordLimiter", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(15),
            PermitLimit = 5,
            QueueLimit = 0
        });
    });
    
    // Thêm Policy cho các API Trí Tuệ Nhân Tạo (AI Endpoints) để giới hạn theo địa chỉ IP
    options.AddPolicy("AiApiPolicy", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 15, // Tối đa 15 request/phút trên mỗi địa chỉ IP
            QueueLimit = 0
        });
    });
    
    // Tùy chỉnh thông báo lỗi khi vượt giới hạn (429 Too Many Requests)
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = 429;
        var path = context.HttpContext.Request.Path.Value ?? "";
        
        // Nếu là yêu cầu API/AI/AJAX, trả về định dạng JSON thống nhất thay vì trang HTML
        bool isAjax = string.Equals(context.HttpContext.Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        if (isAjax ||
            path.Contains("/api/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/AI/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/SmartMatch/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/CoverLetter/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/Interview/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/Resume/ParseCvPdf", StringComparison.OrdinalIgnoreCase))
        {
            context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
            const string limitMsg = "Hệ thống phát hiện tần suất yêu cầu AI quá cao từ IP của bạn. Vui lòng thử lại sau 1 phút!";
            await context.HttpContext.Response.WriteAsync($"{{\"success\": false, \"message\": \"{limitMsg}\", \"reply\": \"{limitMsg}\", \"data\": \"{limitMsg}\"}}", cancellationToken: token);
        }
        else
        {
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync(@"
                <html>
                <head><title>Quá nhiều yêu cầu</title></head>
                <body style='text-align:center; padding: 50px; font-family: sans-serif;'>
                    <h2 style='color:#dc3545;'>Bạn đã gửi quá nhiều yêu cầu!</h2>
                    <p>Vui lòng đợi một khoảng thời gian trước khi gửi thêm tin nhắn mới.</p>
                    <button onclick='window.history.back()' style='padding:10px 20px; border:none; background:#0d6efd; color:white; border-radius:5px; cursor:pointer;'>Quay lại</button>
                </body>
                </html>
            ", cancellationToken: token);
        }
    };
});

// Cấu hình dịch vụ nén phản hồi (Response Compression) dùng Brotli & Gzip với MimeTypes mở rộng
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
    options.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "image/svg+xml",
        "font/woff2",
        "font/woff",
        "application/json",
        "text/css",
        "application/javascript"
    });
});

builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(options =>
{
    options.Level = System.IO.Compression.CompressionLevel.Fastest;
});

builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProviderOptions>(options =>
{
    options.Level = System.IO.Compression.CompressionLevel.Fastest;
});

var app = builder.Build();

// --- TỰ ĐỘNG CHẠY MIGRATION & ĐỒNG BỘ CANVAS STUDIO KHI STARTUP ---
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        context.Database.Migrate();
        Log.Information("EF Core Database Migration: OK");
    }
    catch (Exception migrateEx)
    {
        Log.Warning(migrateEx, "EF Core Migration gặp lỗi");
    }

    try
    {
        await CanvasDatabaseInitializer.EnsureSchemaAndSeedAsync(context, app.Environment);
        Log.Information("[Canvas Studio DB] Schema & JSON Templates đã đồng bộ thành công.");
    }
    catch (Exception canvasDbEx)
    {
        Log.Warning(canvasDbEx, "[Canvas Studio DB Warning] Lỗi đồng bộ CSDL Canvas Studio");
    }

    try
    {
        await KanbanDatabaseInitializer.EnsureSchemaAndSeedAsync(context);
        Log.Information("[Kanban Tracker DB] Schema & dữ liệu Kanban đã đồng bộ thành công.");
    }
    catch (Exception kanbanDbEx)
    {
        Log.Warning(kanbanDbEx, "[Kanban Tracker DB Warning] Lỗi đồng bộ CSDL Kanban");
    }

    try
    {
        await InterviewScheduleDatabaseInitializer.EnsureSchemaAndSeedAsync(context);
        Log.Information("[Interview Schedule DB] Schema & lịch phỏng vấn SMARTCV-21 đã đồng bộ thành công.");
    }
    catch (Exception interviewDbEx)
    {
        Log.Warning(interviewDbEx, "[Interview Schedule DB Warning] Lỗi đồng bộ CSDL Lịch phỏng vấn");
    }

    try
    {
        await AiConfigDatabaseInitializer.EnsureSchemaAndSeedAsync(context);
        Log.Information("[Multi-Provider AI DB] Schema GeminiConfigs đã đồng bộ thành công.");
    }
    catch (Exception aiDbEx)
    {
        Log.Warning(aiDbEx, "[Multi-Provider AI DB Warning] Lỗi đồng bộ CSDL AI Config");
    }

    try
    {
        await VoiceMetricsDatabaseInitializer.EnsureSchemaAsync(context);
        Log.Information("[Voice Metrics DB] Schema SpeechMetricsJson SMARTCV-24 đã đồng bộ thành công.");
    }
    catch (Exception voiceDbEx)
    {
        Log.Warning(voiceDbEx, "[Voice Metrics DB Warning] Lỗi đồng bộ CSDL SpeechMetricsJson");
    }

    try
    {
        await SecuritySchemaDatabaseInitializer.EnsureSchemaAndSeedAsync(context);
        Log.Information("[Security DB] Schema CompanyJoinRequests, Companies.OwnerUserID & UpgradeRequests đã đồng bộ thành công.");
    }
    catch (Exception secDbEx)
    {
        Log.Warning(secDbEx, "[Security DB Warning] Lỗi đồng bộ CSDL Bảo mật");
    }

    try
    {
        await PublicShareDatabaseInitializer.EnsureSchemaAsync(context);
        Log.Information("[Public Share DB] Schema SharePasscodeHash, ShareTokenVersion, AllowSearchIndexing & UX_Resumes_Slug đã đồng bộ thành công.");
    }
    catch (Exception shareDbEx)
    {
        Log.Warning(shareDbEx, "[Public Share DB Warning] Lỗi đồng bộ CSDL Chia sẻ công khai");
    }

    try
    {
        await CvViewAnalyticsDatabaseInitializer.EnsureSchemaAsync(context);
        Log.Information("[CV View Analytics DB] Schema ResumeViewDailyStats, ResumeViewDedupKeys & Resumes analytics columns đã đồng bộ thành công.");
    }
    catch (Exception analyticsDbEx)
    {
        Log.Warning(analyticsDbEx, "[CV View Analytics DB Warning] Lỗi đồng bộ CSDL Analytics lượt xem CV");
    }

    try
    {
        await ItPlatformDatabaseInitializer.EnsureSchemaAndSeedAsync(context);
        Log.Information("[IT Platform DB] Schema CompanyReviews & Screening Questions đã đồng bộ thành công.");
    }
    catch (Exception itPlatformEx)
    {
        Log.Warning(itPlatformEx, "[IT Platform DB Warning] Lỗi đồng bộ CSDL IT-First Platform");
    }

    try
    {
        await GitEvaluationDatabaseInitializer.EnsureSchemaAsync(context);
        Log.Information("[Git Evaluation DB] Schema GitEvaluations (SMARTCV-77) đã đồng bộ thành công.");
    }
    catch (Exception gitDbEx)
    {
        Log.Warning(gitDbEx, "[Git Evaluation DB Warning] Lỗi đồng bộ CSDL GitEvaluations");
    }

    try
    {
        await ProfileBlocksDatabaseInitializer.EnsureSchemaAsync(context);
        Log.Information("[Profile Vault DB] Schema UserProfileBlocks (SMARTCV-72) đã đồng bộ thành công.");
    }
    catch (Exception vaultDbEx)
    {
        Log.Warning(vaultDbEx, "[Profile Vault DB Warning] Lỗi đồng bộ CSDL UserProfileBlocks");
    }

    try
    {
        var bankSvc = scope.ServiceProvider.GetRequiredService<IInterviewQuestionBankService>();
        var qbLogger = scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("QuestionBankInit");
        await QuestionBankDatabaseInitializer.EnsureSchemaAndSeedAsync(
            context,
            app.Environment.ContentRootPath,
            bankSvc,
            qbLogger);
        Log.Information("[QuestionBank & Adaptive DB] Đã đồng bộ bảng QuestionBankItems/QuestionReports/StudentTrackLevels và nạp {Total} câu hỏi APPROVED.", bankSvc.TotalPoolCount);
    }
    catch (Exception qbDbEx)
    {
        Log.Warning(qbDbEx, "[QuestionBank DB Warning] Lỗi đồng bộ CSDL Ngân hàng đề & Phân bậc thích ứng");
    }

    try
    {
        await EnterpriseAssessmentDatabaseInitializer.EnsureSchemaAsync(context);
        Log.Information("[EnterpriseAssessment DB] Đã đồng bộ schema bảng EnterpriseAssessments/EnterpriseAssessmentQuestions và quy chế Proctoring tập trung.");
    }
    catch (Exception eaDbEx)
    {
        Log.Warning(eaDbEx, "[EnterpriseAssessment DB Warning] Lỗi đồng bộ CSDL Phỏng vấn Online Doanh nghiệp");
    }

    try
    {
        await TestingDatabaseInitializer.EnsureDefaultScenariosAsync(context);
        Log.Information("[TestingDashboard DB] Đã đồng bộ 6 kịch bản Playwright E2E chuẩn.");
    }
    catch (Exception testDbEx)
    {
        Log.Warning(testDbEx, "[TestingDashboard DB Warning] Lỗi đồng bộ kịch bản TestSteps");
    }
}

// SEC-06: Chỉ tin cậy Forwarded Headers từ Reverse Proxy được khai báo (mặc định loopback)
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    ForwardLimit = 2
};
var knownProxies = builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>();
if (knownProxies != null && knownProxies.Length > 0)
{
    foreach (var proxyIp in knownProxies)
    {
        if (System.Net.IPAddress.TryParse(proxyIp?.Trim(), out var parsedIp))
        {
            forwardedHeadersOptions.KnownProxies.Add(parsedIp);
        }
    }
}
app.UseForwardedHeaders(forwardedHeadersOptions);
// --- 4. CẤU HÌNH PIPELINE (MIDDLEWARE) ---
app.UseSerilogRequestLogging();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Đoạn lệnh tạo bảng bằng raw SQL đã được loại bỏ để sử dụng chuẩn Entity Framework Migrations

app.UseResponseCompression();
app.UseHttpsRedirection();

// Cấu hình Header Cache-Control (365 ngày) cho các tệp tĩnh giúp tăng tối đa điểm Bộ nhớ đệm (Browser Caching) trên Google PageSpeed Insights
Action<Microsoft.AspNetCore.StaticFiles.StaticFileResponseContext> setStaticCacheHeaders = ctx =>
{
    const int durationInSeconds = 31536000; // 1 năm (365 ngày)
    ctx.Context.Response.Headers[Microsoft.Net.Http.Headers.HeaderNames.CacheControl] = 
        "public, max-age=" + durationInSeconds + ", immutable";
};

// Đăng ký thêm MIME type cho mô hình MediaPipe Face Landmarker chạy 100% offline (.wasm, .task, .mjs)
var staticContentTypes = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
staticContentTypes.Mappings[".wasm"] = "application/wasm";
staticContentTypes.Mappings[".task"] = "application/octet-stream";
staticContentTypes.Mappings[".mjs"] = "application/javascript";

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = staticContentTypes,
    OnPrepareResponse = setStaticCacheHeaders
});

// --- BẮT ĐẦU: CẤU HÌNH THƯ MỤC LƯU TRỮ NGOÀI CHO FILE UPLOAD (OPS-01 & OPS-03) ---
var uploadsFolder = AppRuntimeHelper.GetUploadsFolder(builder.Configuration, builder.Environment.ContentRootPath);

if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);

// OPS-03: Không áp Cache-Control immutable 1 năm cho /avt để ảnh đại diện đổi xong hiển thị ngay
Action<Microsoft.AspNetCore.StaticFiles.StaticFileResponseContext> setAvatarCacheHeaders = ctx =>
{
    ctx.Context.Response.Headers[Microsoft.Net.Http.Headers.HeaderNames.CacheControl] =
        "public, max-age=3600, must-revalidate";
};

// Map /avt
var avtFolder = Path.Combine(uploadsFolder, "avt");
if (!Directory.Exists(avtFolder)) Directory.CreateDirectory(avtFolder);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(avtFolder),
    RequestPath = "/avt",
    OnPrepareResponse = setAvatarCacheHeaders
});

// Cấu hình thư mục uploads chứa file mật (sẽ được kiểm soát qua FileController)
var generalUploadsFolder = Path.Combine(uploadsFolder, "uploads");
if (!Directory.Exists(generalUploadsFolder)) Directory.CreateDirectory(generalUploadsFolder);
// ĐÃ XÓA USE STATIC FILES CHO /uploads ĐỂ BẢO MẬT DỮ LIỆU CÁ NHÂN

// Map /images/templates
var imagesTemplatesFolder = Path.Combine(uploadsFolder, "images", "templates");
if (!Directory.Exists(imagesTemplatesFolder)) Directory.CreateDirectory(imagesTemplatesFolder);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(imagesTemplatesFolder),
    RequestPath = "/images/templates",
    OnPrepareResponse = setStaticCacheHeaders
});
// --- KẾT THÚC: CẤU HÌNH THƯ MỤC LƯU TRỮ NGOÀI ---

app.UseRouting();

app.UseRateLimiter(); // Phải nằm giữa UseRouting và UseAuthentication

app.UseSession(); // Session phải nằm trước Authentication

app.UseAuthentication();
app.UseAuthorization();

// Đăng ký API Controllers (attribute routing - dùng cho [ApiController] + [Route(...)])
app.MapControllers();

// OPS-01: Bảo vệ /health 2 tầng — Production chỉ trả status tối giản cho client ngoài, giữ chi tiết cho Dev / Admin / Loopback
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var remoteIp = context.Connection.RemoteIpAddress;
        bool isLoopback = remoteIp != null && System.Net.IPAddress.IsLoopback(remoteIp);
        bool showDetails = app.Environment.IsDevelopment()
            || (context.User?.IsInRole("Admin") == true)
            || isLoopback;

        if (!showDetails)
        {
            await context.Response.WriteAsJsonAsync(new { status = report.Status.ToString() });
            return;
        }

        var responseObj = new
        {
            status = report.Status.ToString(),
            results = report.Entries.Select(e => new
            {
                key = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description
            })
        };
        await context.Response.WriteAsJsonAsync(responseObj);
    }
});

app.MapHub<DoAnCS.Hubs.UserSessionHub>("/userSessionHub");

// Đăng ký MVC Controllers (conventional routing - dùng cho Views)
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// OPS-02: Chỉ tải trước trình duyệt Playwright Chromium trong môi trường Development
if (app.Environment.IsDevelopment())
{
    _ = Task.Run(() =>
    {
        try
        {
            Log.Information("[Playwright Startup] Đang tải/kiểm tra trình duyệt Chromium trong nền...");
            var exitCode = Microsoft.Playwright.Program.Main(new[] { "install", "chromium" });
            Log.Information("[Playwright Startup] Hoàn tất kiểm tra Chromium với mã thoát: {ExitCode}", exitCode);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Playwright Startup] Lỗi tải Chromium trong nền");
        }
    });
}

// --- SEEDING DỮ LIỆU THỰC TẾ 325 VIỆC LÀM & ĐỐI TÁC DOANH NGHIỆP (SMARTCV) ---
// Chế độ: Người dùng tự kích hoạt khi khởi chạy với đối số '--seed-jobs' (Mặc định: không tự chạy)
bool enableAutoSeedJobs = args.Contains("--seed-jobs");
if (enableAutoSeedJobs)
{
    using (var seedScope = app.Services.CreateScope())
    {
        try
        {
            var dbContext = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
            string seedSqlPath = Path.Combine(app.Environment.ContentRootPath, "DtbDoAnCS", "Seed_325_Real_Jobs_Companies.sql");
            if (File.Exists(seedSqlPath))
            {
                Log.Information("[Database Seeding] Bắt đầu nạp 325 việc làm và đối tác doanh nghiệp thực tế từ SQL...");
                var sqlContent = File.ReadAllText(seedSqlPath);
                // Phân tách từng batch ngăn cách bởi GO để EF Core ExecuteSqlRaw thực thi an toàn
                var commands = System.Text.RegularExpressions.Regex.Split(sqlContent, @"^\s*GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                foreach (var cmd in commands)
                {
                    if (!string.IsNullOrWhiteSpace(cmd))
                    {
                        dbContext.Database.ExecuteSqlRaw(cmd);
                    }
                }
                Log.Information("[Database Seeding] Hoàn tất nạp 325 việc làm thực tế thành công!");
            }
            else
            {
                Log.Warning("[Database Seeding Warning] Không tìm thấy file script SQL tại {SeedSqlPath}", seedSqlPath);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Database Seeding Error] Lỗi thực thi nạp dữ liệu");
        }
    }
}

app.Run();