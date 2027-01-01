using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Models.ViewModels;
using DoAnCS.Services;
using PayOS;
using PayOS.Models.V2.PaymentRequests;
using PayOS.Models.Webhooks;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.RateLimiting;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.SignalR;
using DoAnCS.Hubs;

namespace DoAnCS.Controllers
{
    public class AccountController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly IEmailService _emailService;
        private readonly PayOSClient _payOS;
        private readonly IConfiguration _config;
        private readonly IMemoryCache _cache;
        private readonly IHubContext<UserSessionHub> _hubContext;
        private readonly IBackgroundEmailQueue _emailQueue;

        public AccountController(IWebHostEnvironment webHostEnvironment, AppDbContext context, IEmailService emailService, PayOSClient payOS, IConfiguration config, IMemoryCache cache, IHubContext<UserSessionHub> hubContext, IBackgroundEmailQueue emailQueue) {
            _webHostEnvironment = webHostEnvironment;
            _context = context;
            _emailService = emailService;
            _payOS = payOS;
            _config = config;
            _cache = cache;
            _hubContext = hubContext;
            _emailQueue = emailQueue;
        }
        // ==========================================
        // ĐĂNG KÝ (REGISTER)
        // ==========================================

        [HttpGet]
        public IActionResult Register()
        {
            ViewBag.Companies = _context.Companies.ToList();
            return View("Login", new AuthVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken] // Bảo vệ chống tấn công CSRF
        public async Task<IActionResult> Register(AuthVM model)
        {
            ModelState.Remove("Login.Email");
            ModelState.Remove("Login.Password");
            if (ModelState.IsValid)
            {
                // 1. Kiểm tra xem Email đã tồn tại chưa
                var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Email == model.Register.Email);
                if (existingUser != null)
                {
                    ModelState.AddModelError("Register.Email", "Email này đã được đăng ký.");
                    return View("Login", model);
                }

                // KIỂM TRA BẢO MẬT: Chống leo thang đặc quyền (Mass Assignment). Chỉ cho phép đăng ký User hoặc Recruiter.
                string requestedRole = !string.IsNullOrEmpty(model.Register.Role) ? model.Register.Role : "User";
                if (requestedRole != "Recruiter") 
                {
                    requestedRole = "User";
                }
                model.Register.Role = requestedRole;

                // Sinh mã OTP 6 số bằng Cryptographic RNG (không thể dự đoán, an toàn hơn Random)
                string otp = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 999999).ToString();
                
                // Lưu thông tin đăng ký tạm thời vào Session dưới dạng JSON
                HttpContext.Session.SetString("RegisterEmail", model.Register.Email);
                HttpContext.Session.SetString("RegisterOTP", otp);
                HttpContext.Session.SetString("RegisterOTPExpires", DateTime.Now.AddMinutes(3).ToString("o")); // Định dạng ISO 8601
                HttpContext.Session.SetString("PendingRegister", System.Text.Json.JsonSerializer.Serialize(model.Register));

                // PERF-04: Đẩy email OTP vào BackgroundEmailQueue thay cho _ = Task.Run() trên Scoped service
                string otpSubject = "[CVBuilder Pro] Mã xác thực đăng ký tài khoản";
                string otpBody = $@"
                    <div style='font-family: &quot;Segoe UI&quot;, Tahoma, Geneva, Verdana, sans-serif; max-width: 600px; margin: 0 auto; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05);'>
                        <div style='background: linear-gradient(135deg, #0d6efd, #6610f2); padding: 30px 20px; text-align: center; color: white;'>
                            <h2 style='margin: 0; font-size: 24px; font-weight: 700;'>Xác thực đăng ký tài khoản 🎉</h2>
                            <p style='margin: 8px 0 0 0; opacity: 0.9; font-size: 15px;'>Cảm ơn bạn đã lựa chọn CVBuilder Pro</p>
                        </div>
                        <div style='padding: 24px; color: #334155; line-height: 1.6; font-size: 15px;'>
                            <p>Xin chào <strong>{WebUtility.HtmlEncode(model.Register.FullName)}</strong>,</p>
                            <p>Bạn đang thực hiện đăng ký tài khoản trên hệ thống <strong>CVBuilder Pro</strong>. Vui lòng sử dụng mã OTP dưới đây để xác thực địa chỉ email:</p>
                            
                            <div style='text-align: center; margin: 30px 0;'>
                                <span style='font-size: 32px; font-weight: bold; letter-spacing: 8px; color: #0d6efd; background: #f8fafc; padding: 15px 30px; border-radius: 8px; border: 1px dashed #0d6efd; display: inline-block;'>{otp}</span>
                            </div>
                            
                            <p style='color: #ef4444; font-size: 14px; font-weight: 600;'>Lưu ý: Mã OTP này chỉ có hiệu lực trong vòng 3 phút.</p>
                            <p>Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email này.</p>
                        </div>
                        <div style='background: #f1f5f9; padding: 20px; text-align: center; color: #64748b; font-size: 12.5px; border-top: 1px solid #e2e8f0;'>
                            <p style='margin: 0;'>Đây là email tự động từ hệ thống CVBuilder Pro. Vui lòng không trả lời email này.</p>
                            <p style='margin: 4px 0 0 0;'>&copy; {DateTime.Now.Year} CVBuilder Pro. All rights reserved.</p>
                        </div>
                    </div>";
                _emailQueue.EnqueueEmail(model.Register.Email, otpSubject, otpBody);

                return RedirectToAction("VerifyRegisterOTP");
            }
            return View("Login", model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult VerifyRegisterOTP()
        {
            var email = HttpContext.Session.GetString("RegisterEmail");
            if (string.IsNullOrEmpty(email)) return RedirectToAction("Register");
            
            ViewBag.Email = email;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyRegisterOTP(string otp)
        {
            var email = HttpContext.Session.GetString("RegisterEmail");
            var sessionOtp = HttpContext.Session.GetString("RegisterOTP");
            var expiresStr = HttpContext.Session.GetString("RegisterOTPExpires");
            var pendingJson = HttpContext.Session.GetString("PendingRegister");

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(sessionOtp) || string.IsNullOrEmpty(expiresStr) || string.IsNullOrEmpty(pendingJson))
            {
                return RedirectToAction("Register");
            }

            ViewBag.Email = email;

            if (!DateTime.TryParse(expiresStr, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime expires) || expires < DateTime.Now)
            {
                ViewBag.Error = "Mã OTP đã hết hạn. Vui lòng quay lại trang đăng ký để nhận mã mới.";
                return View();
            }

            bool isDevE2eBypass = _webHostEnvironment.IsDevelopment() && email != null && email.StartsWith("test_e2e_") && otp == "123456";
            if (sessionOtp != otp && !isDevE2eBypass)
            {
                ViewBag.Error = "Mã OTP không chính xác. Vui lòng kiểm tra lại.";
                return View();
            }

            // OTP đúng, tiến hành tạo tài khoản chính thức vào Database
            try
            {
                var registerModel = System.Text.Json.JsonSerializer.Deserialize<RegisterVM>(pendingJson);
                if (registerModel == null)
                {
                    ViewBag.Error = "Lỗi xử lý dữ liệu đăng ký. Vui lòng đăng ký lại.";
                    return View();
                }

                // Check trùng email lần cuối
                var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Email == registerModel.Email);
                if (existingUser != null)
                {
                    ViewBag.Error = "Email này đã được đăng ký bởi người dùng khác.";
                    return View();
                }

                Company? matchedExistingCompany = null;
                Company? createdNewCompany = null;
                string desiredRole = registerModel.Role == "Recruiter" ? "Recruiter" : "User";

                if (desiredRole == "Recruiter")
                {
                    if (string.IsNullOrWhiteSpace(registerModel.CompanyName) || string.IsNullOrWhiteSpace(registerModel.TaxCode))
                    {
                        ViewBag.Error = "Thông tin công ty hoặc mã số thuế không hợp lệ.";
                        return View();
                    }

                    string inputCompanyName = registerModel.CompanyName.Trim();
                    string inputTaxCode = registerModel.TaxCode.Trim();
                    matchedExistingCompany = await _context.Companies
                        .FirstOrDefaultAsync(c =>
                            c.Name.ToLower() == inputCompanyName.ToLower() ||
                            (!string.IsNullOrEmpty(c.TaxCode) && c.TaxCode.ToLower() == inputTaxCode.ToLower()));

                    if (matchedExistingCompany == null)
                    {
                        createdNewCompany = new Company
                        {
                            Name = inputCompanyName,
                            TaxCode = inputTaxCode,
                            CreatedAt = DateTime.Now
                        };
                        _context.Companies.Add(createdNewCompany);
                        await _context.SaveChangesAsync();
                    }
                }

                // SEC-02: Nếu trùng doanh nghiệp đã tồn tại, tạm cấp Role = "User" (chưa gán CompanyID) và tạo yêu cầu chờ duyệt
                var user = new User
                {
                    FullName = registerModel.FullName,
                    Email = registerModel.Email,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(registerModel.Password),
                    Role = (desiredRole == "Recruiter" && matchedExistingCompany == null) ? "Recruiter" : "User",
                    CompanyID = createdNewCompany?.CompanyID,
                    CreatedAt = DateTime.Now
                };

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                if (createdNewCompany != null)
                {
                    // Gán tài khoản tạo doanh nghiệp làm chủ sở hữu ban đầu (OwnerUserID)
                    createdNewCompany.OwnerUserID = user.UserID;
                    await _context.SaveChangesAsync();
                }
                else if (matchedExistingCompany != null)
                {
                    var joinReq = new CompanyJoinRequest
                    {
                        UserID = user.UserID,
                        CompanyID = matchedExistingCompany.CompanyID,
                        Status = 0,
                        Note = $"Đăng ký mới với MST: {registerModel.TaxCode?.Trim()}",
                        CreatedAt = DateTime.Now
                    };
                    _context.CompanyJoinRequests.Add(joinReq);
                    await _context.SaveChangesAsync();
                    await NotifyCompanyJoinRequestAsync(matchedExistingCompany, user);
                }

                // PERF-04: Đẩy thư chào mừng vào BackgroundEmailQueue (IServiceScopeFactory)
                var scheme = Request.Scheme;
                var host = Request.Host;
                string roleName = user.Role == "Recruiter" ? "Nhà tuyển dụng" : "Ứng viên";
                string welcomeSubject = "[CVBuilder Pro] Chúc mừng đăng ký tài khoản thành công!";
                string welcomeBody = $@"
                    <div style='font-family: &quot;Segoe UI&quot;, Tahoma, Geneva, Verdana, sans-serif; max-width: 600px; margin: 0 auto; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05);'>
                        <div style='background: linear-gradient(135deg, #0d6efd, #6610f2); padding: 30px 20px; text-align: center; color: white;'>
                            <h2 style='margin: 0; font-size: 24px; font-weight: 700;'>Chào mừng gia nhập CVBuilder Pro! 🎉</h2>
                            <p style='margin: 8px 0 0 0; opacity: 0.9; font-size: 15px;'>Tài khoản của bạn đã được kích hoạt thành công</p>
                        </div>
                        <div style='padding: 24px; color: #334155; line-height: 1.6; font-size: 15px;'>
                            <p>Xin chào <strong>{WebUtility.HtmlEncode(user.FullName)}</strong>,</p>
                            <p>Cảm ơn bạn đã xác thực và lựa chọn hệ thống <strong>CVBuilder Pro</strong>. Tài khoản của bạn đã được đăng ký thành công với các thông tin chi tiết sau:</p>
                            
                            <div style='background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 16px; margin: 18px 0;'>
                                <div style='margin-bottom: 8px;'><strong>Email đăng nhập:</strong> <span style='color: #0d6efd;'>{WebUtility.HtmlEncode(user.Email)}</span></div>
                                <div><strong>Vai trò tài khoản:</strong> <span style='color: #0d6efd; font-weight: bold;'>{roleName}</span></div>
                            </div>
                            
                            <div style='background: #f0fdf4; border-left: 4px solid #16a34a; padding: 14px 16px; margin: 20px 0; border-radius: 4px;'>
                                <h4 style='margin: 0 0 8px 0; color: #14532d; font-size: 15px;'>💡 Hướng dẫn bắt đầu nhanh:</h4>
                                <span style='font-size: 14.5px; color: #166534;'>
                                    {(user.Role == "Recruiter" 
                                        ? "• Truy cập mục quản lý công ty để cập nhật hồ sơ doanh nghiệp.<br/>• Tạo và đăng tin bài tuyển dụng miễn phí để tiếp cận ứng viên.<br/>• Sử dụng công cụ Talent Search/Smart Match (AI) để tìm và khớp hồ sơ nhân tài."
                                        : "• Truy cập thư viện mẫu CV để lựa chọn hơn 30+ thiết kế miễn phí.<br/>• Sử dụng công cụ kéo thả để cá nhân hóa CV của bạn.<br/>• Nộp hồ sơ trực tuyến tới hàng trăm vị trí tuyển dụng trên hệ thống.")}
                                </span>
                            </div>
                            
                            <div style='text-align: center; margin-top: 30px; margin-bottom: 10px;'>
                                <a href='{scheme}://{host}/Account/Login' style='background: #0d6efd; color: white; padding: 12px 30px; text-decoration: none; border-radius: 30px; font-weight: bold; display: inline-block; box-shadow: 0 4px 10px rgba(13, 110, 253, 0.25); transition: 0.2s;'>Đăng nhập hệ thống ngay</a>
                            </div>
                        </div>
                        <div style='background: #f1f5f9; padding: 20px; text-align: center; color: #64748b; font-size: 12.5px; border-top: 1px solid #e2e8f0;'>
                            <p style='margin: 0;'>Đây là email tự động từ hệ thống CVBuilder Pro. Vui lòng không trả lời email này.</p>
                            <p style='margin: 4px 0 0 0;'>&copy; {DateTime.Now.Year} CVBuilder Pro. All rights reserved.</p>
                        </div>
                    </div>";
                _emailQueue.EnqueueEmail(user.Email, welcomeSubject, welcomeBody);

                // Xóa sạch session đăng ký tạm thời
                HttpContext.Session.Remove("RegisterEmail");
                HttpContext.Session.Remove("RegisterOTP");
                HttpContext.Session.Remove("RegisterOTPExpires");
                HttpContext.Session.Remove("PendingRegister");

                // Thêm thông báo thành công cho màn hình đăng nhập
                TempData["SuccessMessage"] = matchedExistingCompany != null
                    ? $"Đăng ký tài khoản thành công! Do doanh nghiệp \"{matchedExistingCompany.Name}\" đã tồn tại, yêu cầu gia nhập vai trò Nhà tuyển dụng của bạn đã được gửi tới Chủ doanh nghiệp/Quản trị viên để duyệt."
                    : "Đăng ký tài khoản và xác thực email thành công! Vui lòng đăng nhập.";
                return RedirectToAction("Login");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi VerifyRegisterOTP: " + ex.Message);
                ViewBag.Error = "Có lỗi xảy ra khi tạo tài khoản. Vui lòng thử lại.";
                return View();
            }
        }

        // ==========================================
        // ĐĂNG NHẬP (LOGIN)
        // ==========================================
        [HttpGet]
        public IActionResult Login()
        {
            ViewBag.Companies = _context.Companies.ToList();
            return View(new AuthVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(AuthVM model)
        {
            ModelState.Remove("Register.FullName");
            ModelState.Remove("Register.Email");
            ModelState.Remove("Register.Password");
            ModelState.Remove("Register.ConfirmPassword");

            if (ModelState.IsValid)
            {
                var email = model.Login?.Email?.Trim().ToLower();
                if (string.IsNullOrEmpty(email))
                {
                    ViewBag.Error = "Vui lòng nhập Email";
                    return View(model);
                }

                string cacheKey = $"LoginFail_{email}";

                // 1. Kiểm tra trạng thái khóa Brute Force
                if (_cache.TryGetValue(cacheKey, out LoginAttempt? attempt) && attempt != null && attempt.IsLocked)
                {
                    var timeRemaining = attempt.LockoutEnd!.Value - DateTime.UtcNow;
                    ViewBag.Error = $"Tài khoản bị tạm khóa do nhập sai mật khẩu quá nhiều lần. Vui lòng thử lại sau {Math.Ceiling(timeRemaining.TotalMinutes)} phút.";
                    return View(model);
                }

                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == model.Login!.Email);

                if (user != null && BCrypt.Net.BCrypt.Verify(model.Login!.Password, user.PasswordHash))
                {
                    if (user.IsLocked)
                    {
                        ViewBag.Error = "Tài khoản của bạn đã bị khóa bởi Quản trị viên. Vui lòng liên hệ bộ phận hỗ trợ.";
                        return View(model);
                    }

                    // Đăng nhập thành công -> Reset bộ đếm cache khóa
                    _cache.Remove(cacheKey);

                    long currentLoginTime = DateTime.UtcNow.Ticks;
                    var claims = new List<Claim>
                    {
                        new Claim(ClaimTypes.Name, user.FullName),
                        new Claim(ClaimTypes.Email, user.Email),
                        new Claim(ClaimTypes.Role, user.Role ?? "User"),
                        new Claim("UserID", user.UserID.ToString()),
                        new Claim("IsPro", user.IsPro.ToString()),
                        new Claim("CompanyID", user.CompanyID.ToString()?? ""),
                        new Claim("SessionId", Guid.NewGuid().ToString()),
                        new Claim("LoginTime", currentLoginTime.ToString())
                    };

                    var claimsIdentity = new ClaimsIdentity(
                        claims, CookieAuthenticationDefaults.AuthenticationScheme);

                    var authProperties = new AuthenticationProperties
                    {
                        IsPersistent = true
                    };

                    await HttpContext.SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        new ClaimsPrincipal(claimsIdentity),
                        authProperties);

                    // Lấy thông tin IP và thiết bị hiện tại (PERF-05: không gọi API ip-api.com đồng bộ trong luồng đăng nhập)
                    string currentIP = GetClientIPAddress();
                    string currentDevice = ParseUserAgent(Request.Headers["User-Agent"].ToString());
                    string quickLocation = (string.IsNullOrWhiteSpace(currentIP) || currentIP == "::1" || currentIP == "127.0.0.1" || currentIP.StartsWith("192.168.") || currentIP.StartsWith("10."))
                        ? "Mạng cục bộ (Localhost)"
                        : $"IP {currentIP}";

                    // Kiểm tra xem đây có phải là thiết bị hoặc địa chỉ IP mới hay không
                    bool isNewDeviceOrIP = string.IsNullOrEmpty(user.LastLoginIP) || 
                                           string.IsNullOrEmpty(user.LastLoginDevice) || 
                                           user.LastLoginIP != currentIP || 
                                           user.LastLoginDevice != currentDevice;

                    if (isNewDeviceOrIP)
                    {
                        // GỬI EMAIL CẢNH BÁO BẢO MẬT NẾU PHÁT HIỆN CÓ PHIÊN ĐĂNG NHẬP CŨ ĐANG HOẠT ĐỘNG (BỎ QUA TÀI KHOẢN ADMIN)
                        if (user.LastLoginTime.HasValue && user.LastLoginTime.Value > 0 && !string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase))
                        {
                            var prevLoginTime = new DateTime(user.LastLoginTime.Value, DateTimeKind.Utc).ToLocalTime();
                            string subject = "Cảnh báo bảo mật: Phát hiện thiết bị đăng nhập mới trên CVBuilder";
                            string bodyTemplate = $@"
                                <h3>Phát hiện đăng nhập mới từ thiết bị hoặc địa chỉ IP lạ</h3>
                                <p>Chào <b>{WebUtility.HtmlEncode(user.FullName)}</b>,</p>
                                <p>Tài khoản của bạn vừa được đăng nhập thành công từ một thiết bị hoặc địa điểm mới:</p>
                                <div style='background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 15px; margin: 15px 0;'>
                                    <p style='margin: 4px 0;'><b>Địa chỉ IP:</b> {WebUtility.HtmlEncode(currentIP)}</p>
                                    <p style='margin: 4px 0;'><b>Thiết bị/Trình duyệt:</b> {WebUtility.HtmlEncode(currentDevice)}</p>
                                    <p style='margin: 4px 0;'><b>Vị trí tương đối:</b> {{{{LOCATION}}}}</p>
                                    <p style='margin: 4px 0;'><b>Thời gian đăng nhập:</b> {DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss")}</p>
                                </div>
                                <p>Phiên đăng nhập cũ trước đó (khởi tạo lúc {prevLoginTime.ToString("dd/MM/yyyy HH:mm:ss")}) trên thiết bị khác sẽ bị đăng xuất tự động.</p>
                                <p style='color: red;'><b>Nếu không phải bạn thực hiện:</b> Vui lòng đổi mật khẩu ngay lập tức tại trang cá nhân để bảo vệ tài khoản.</p>
                                <br/>
                                <p>Trân trọng,<br/>CVBuilder Team</p>";

                            // PERF-04 & PERF-05: Tra cứu vị trí IP + gửi email hoàn toàn chạy nền qua BackgroundEmailQueue
                            _emailQueue.EnqueueLoginAlertEmail(user.Email, subject, bodyTemplate, currentIP);
                        }

                        // Tạo thông báo hệ thống về việc đăng nhập thiết bị mới
                        await NotificationController.CreateNotification(
                            _context, _hubContext, user.UserID, "Login",
                            "Phát hiện đăng nhập mới",
                            $"Tài khoản được đăng nhập từ IP {currentIP} ({currentDevice}) lúc {DateTime.Now:HH:mm dd/MM/yyyy}.",
                            "/Account/Profile");

                        // Cập nhật thông tin IP, thiết bị và vị trí mới
                        user.LastLoginIP = currentIP;
                        user.LastLoginDevice = currentDevice;
                        user.LastLoginLocation = quickLocation;
                    }

                    // ĐĂNG KÝ PHIÊN ĐĂNG NHẬP MỚI NHẤT VÀO HỆ THỐNG (kèm cache IsPro)
                    user.LastLoginTime = currentLoginTime;
                    await _context.SaveChangesAsync();
                    DoAnCS.Services.SessionTracker.UpdateSession(user.UserID, currentLoginTime, user.IsPro);

                    return RedirectToAction("Index", "Home");
                }

                // Đăng nhập thất bại -> Ghi nhận và tăng số lần sai
                if (attempt == null)
                {
                    attempt = new LoginAttempt { FailedCount = 0 };
                }

                attempt.FailedCount++;
                if (attempt.FailedCount >= 5)
                {
                    attempt.LockoutEnd = DateTime.UtcNow.AddMinutes(15);
                    ViewBag.Error = "Tài khoản của bạn đã bị khóa tạm thời 15 phút do nhập sai mật khẩu quá 5 lần.";
                }
                else
                {
                    ViewBag.Error = $"Email hoặc mật khẩu không chính xác. Bạn còn {5 - attempt.FailedCount} lần thử.";
                }

                // Lưu vào cache thời gian hết hạn 30 phút để dọn dẹp RAM
                _cache.Set(cacheKey, attempt, TimeSpan.FromMinutes(30));
            }
            return View(model);
        }

        // ==========================================
        // ĐĂNG XUẤT (LOGOUT)
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        // ==========================================
        // ĐĂNG NHẬP MẠNG XÃ HỘI (EXTERNAL LOGIN)
        // ==========================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult ExternalLogin(string provider, string? returnUrl = null)
        {
            // Yêu cầu chuyển hướng đến trang đăng nhập của bên thứ 3 (Google, Facebook...)
            var redirectUrl = Url.Action("ExternalLoginCallback", "Account", new { returnUrl });
            var properties = new AuthenticationProperties { RedirectUri = redirectUrl };
            return Challenge(properties, provider);
        }

        [AllowAnonymous]
        public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
        {
            returnUrl = returnUrl ?? Url.Content("~/");

            // LƯU Ý: Khi dùng External Login, ta dùng Scheme "External" (hoặc Identity.External)
            // để lấy thông tin tạm thời từ Google/GitHub trước khi chuyển sang Cookie chính thức
            var result = await HttpContext.AuthenticateAsync("ExternalCookies"); 
            
            if (!result.Succeeded) return RedirectToAction("Login");

            var claims = result.Principal.Identities.FirstOrDefault()?.Claims;
            var email = claims?.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
            var name = claims?.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value;

            if (string.IsNullOrEmpty(email)) return RedirectToAction("Login");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user == null)
            {
                // Tự động tạo tài khoản nếu chưa có
                user = new User
                {
                    FullName = name ?? "Social User",
                    Email = email,
                    PasswordHash = "EXTERNAL_LOGIN_" + Guid.NewGuid().ToString(),
                    Role = "User", // Mặc định tài khoản MXH là Candidate
                    CreatedAt = DateTime.Now
                };
                _context.Users.Add(user);
                await _context.SaveChangesAsync();
            }
            else if (user.IsLocked)
            {
                await HttpContext.SignOutAsync("ExternalCookies");
                TempData["ErrorMessage"] = "Tài khoản của bạn đã bị khóa bởi Quản trị viên. Vui lòng liên hệ bộ phận hỗ trợ.";
                return RedirectToAction("Login");
            }

            // THIẾT LẬP COOKIE CHÍNH THỨC CỦA HỆ THỐNG
            long currentLoginTime = DateTime.UtcNow.Ticks;
            var userClaims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role ?? "User"), // Quan trọng: Gán quyền từ DB
                new Claim("UserID", user.UserID.ToString()),
                new Claim("IsPro", user.IsPro.ToString()),
                new Claim("CompanyID", user.CompanyID?.ToString() ?? ""),
                new Claim("SessionId", Guid.NewGuid().ToString()),
                new Claim("LoginTime", currentLoginTime.ToString())
            };

            var claimsIdentity = new ClaimsIdentity(userClaims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(claimsIdentity));

            // Xóa cookie tạm thời sau khi đã đăng nhập thành công
            await HttpContext.SignOutAsync("ExternalCookies");

            // Lấy thông tin IP và thiết bị hiện tại (PERF-05: không chặn đăng nhập bằng API tra cứu IP ngoài)
            string currentIP = GetClientIPAddress();
            string currentDevice = ParseUserAgent(Request.Headers["User-Agent"].ToString());
            string quickLocation = (string.IsNullOrWhiteSpace(currentIP) || currentIP == "::1" || currentIP == "127.0.0.1" || currentIP.StartsWith("192.168.") || currentIP.StartsWith("10."))
                ? "Mạng cục bộ (Localhost)"
                : $"IP {currentIP}";

            // Kiểm tra xem đây có phải là thiết bị hoặc địa chỉ IP mới hay không
            bool isNewDeviceOrIP = string.IsNullOrEmpty(user.LastLoginIP) || 
                                   string.IsNullOrEmpty(user.LastLoginDevice) || 
                                   user.LastLoginIP != currentIP || 
                                   user.LastLoginDevice != currentDevice;

            if (isNewDeviceOrIP)
            {
                // Tạo thông báo hệ thống về việc đăng nhập mạng xã hội trên thiết bị mới
                await NotificationController.CreateNotification(
                    _context, _hubContext, user.UserID, "Login",
                    "Phát hiện đăng nhập mới",
                    $"Tài khoản được đăng nhập bằng mạng xã hội từ IP {currentIP} ({currentDevice}) lúc {DateTime.Now:HH:mm dd/MM/yyyy}.",
                    "/Account/Profile");

                // Cập nhật thông tin IP, thiết bị và vị trí mới
                user.LastLoginIP = currentIP;
                user.LastLoginDevice = currentDevice;
                user.LastLoginLocation = quickLocation;
            }

            // ĐĂNG KÝ PHIÊN ĐĂNG NHẬP MỚI NHẤT VÀO HỆ THỐNG (kèm cache IsPro)
            user.LastLoginTime = currentLoginTime;
            await _context.SaveChangesAsync();
            DoAnCS.Services.SessionTracker.UpdateSession(user.UserID, currentLoginTime, user.IsPro);

            return LocalRedirect(returnUrl);
        }

        // ==========================================
        // HỒ SƠ CÁ NHÂN (PROFILE)
        // ==========================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Profile()
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)) return RedirectToAction("Login");

            var user = await _context.Users
                             .Include(u => u.Company)
                             .Include(u => u.Resumes)
                             .FirstOrDefaultAsync(u => u.UserID == userId);
            if (user == null) return NotFound();

            // Nếu là nhà tuyển dụng, lấy thêm số lượng tin tuyển dụng & quyền chủ công ty
            if (user.Role == "Recruiter" && user.CompanyID != null)
            {
                ViewBag.JobCount = await _context.Jobs.CountAsync(j => j.CompanyID == user.CompanyID);
                bool isOwner = user.Company != null && user.Company.OwnerUserID == user.UserID;
                ViewBag.IsCompanyOwner = isOwner;
                if (isOwner)
                {
                    ViewBag.PendingCompanyJoinRequests = await _context.CompanyJoinRequests
                        .Include(r => r.User)
                        .Where(r => r.CompanyID == user.CompanyID && r.Status == 0)
                        .OrderByDescending(r => r.CreatedAt)
                        .ToListAsync();
                }
            }
            // Nếu là admin, lấy tổng số lượng người dùng trong hệ thống
            else if (user.Role == "Admin")
            {
                ViewBag.TotalUsers = await _context.Users.CountAsync();
                ViewBag.IsCompanyOwner = true;
            }
            else
            {
                ViewBag.IsCompanyOwner = false;
                ViewBag.MyPendingCompanyJoinRequest = await _context.CompanyJoinRequests
                    .Include(r => r.Company)
                    .Where(r => r.UserID == user.UserID && r.Status == 0)
                    .OrderByDescending(r => r.CreatedAt)
                    .FirstOrDefaultAsync();
            }

            // Đồng bộ 2 chiều SMARTCV-72: nếu Kho cá nhân (contact_links) có liên kết IT mới hơn, phản ánh vào hiển thị Profile
            var effectiveLinks = await ProfileContactLinksHelper.LoadEffectiveLinksAsync(
                _context, user.UserID, user.PortfolioLinks, user.Address);
            if (!string.IsNullOrEmpty(effectiveLinks.Github) ||
                !string.IsNullOrEmpty(effectiveLinks.Portfolio) ||
                !string.IsNullOrEmpty(effectiveLinks.Linkedin))
            {
                user.PortfolioLinks = ProfileContactLinksHelper.BuildMergedPortfolioLinks(user.PortfolioLinks, effectiveLinks);
            }
            if (string.IsNullOrWhiteSpace(user.Address) && !string.IsNullOrEmpty(effectiveLinks.Address))
            {
                user.Address = effectiveLinks.Address;
            }

            return View(user);
        }

        [HttpGet]
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> Applications()
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)) return RedirectToAction("Login");

            var applications = await _context.Applications
                .Include(a => a.Job)
                    .ThenInclude(j => j.Company)
                .Include(a => a.Resume)
                .Include(a => a.InterviewSchedule)
                .Include(a => a.JobOffer)
                .Where(a => a.Resume.UserID == userId)
                .OrderByDescending(a => a.AppliedAt)
                .ToListAsync();

            return View(applications);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile([Bind("FullName,Phone,Summary,ProfessionalTitle,PortfolioLinks,YearsOfExperience,Skills,Address,ExpectedLocation,ExpectedSalary")] User model, IFormFile? avatarFile, bool isDeleteAvatar = false, string? companyName = null, string? companyAddress = null, string? taxCode = null, string? companyWebsite = null, string? companyIndustry = null)
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)) return RedirectToAction("Login");

            var user = await _context.Users.Include(u => u.Company).FirstOrDefaultAsync(u => u.UserID == userId);
            if (user != null)
            {
                // --- XỬ LÝ UPLOAD ẢNH ĐẠI DIỆN ---
                // TRƯỜNG HỢP 1: NGƯỜI DÙNG NHẤN XÓA ẢNH
                if (isDeleteAvatar)
                {
                    if (!string.IsNullOrEmpty(user.AvatarUrl))
                    {
                        var uploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _webHostEnvironment.ContentRootPath);
                        var avtDir = Path.Combine(uploadsFolder, "avt");
                        var oldFileName = Path.GetFileName(user.AvatarUrl);
                        if (FileSecurityHelper.TryResolveSafePath(avtDir, oldFileName, out var oldFilePath) && System.IO.File.Exists(oldFilePath))
                        {
                            System.IO.File.Delete(oldFilePath);
                        }
                        user.AvatarUrl = null; // Reset về null
                    }
                    if (user.Role == "Recruiter" && user.Company != null && user.Company.OwnerUserID == user.UserID)
                    {
                        user.Company.LogoUrl = null;
                    }
                }
                // TRƯỜNG HỢP 2: NGƯỜI DÙNG TẢI ẢNH MỚI (SEC-04: whitelist + magic bytes + giới hạn 2MB)
                else if (avatarFile != null && avatarFile.Length > 0)
                {
                    var imgCheck = FileSecurityHelper.ValidateImage(avatarFile, 2 * 1024 * 1024);
                    if (!imgCheck.IsValid)
                    {
                        TempData["ErrorMessage"] = imgCheck.ErrorMessage;
                        return RedirectToAction("Profile", new { t = "info" });
                    }

                    string folder = "avt/";
                    string fileName = Guid.NewGuid().ToString("N") + imgCheck.SafeExtension;
                    var uploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _webHostEnvironment.ContentRootPath);
                    string serverFolder = Path.Combine(uploadsFolder, folder);

                    if (!Directory.Exists(serverFolder)) Directory.CreateDirectory(serverFolder);

                    // Xóa ảnh cũ an toàn trong thư mục /avt
                    if (!string.IsNullOrEmpty(user.AvatarUrl))
                    {
                        var oldFileName = Path.GetFileName(user.AvatarUrl);
                        if (FileSecurityHelper.TryResolveSafePath(serverFolder, oldFileName, out var oldPath) && System.IO.File.Exists(oldPath))
                        {
                            System.IO.File.Delete(oldPath);
                        }
                    }

                    string filePath = Path.Combine(serverFolder, fileName);
                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await avatarFile.CopyToAsync(fileStream);
                    }
                    user.AvatarUrl = "/" + folder + fileName;
                }

                // Cập nhật các thông tin khác
                user.FullName = model.FullName;
                user.Phone = model.Phone;
                if (user.Role != "Admin")
                {
                    user.Summary = model.Summary;
                    user.ProfessionalTitle = model.ProfessionalTitle;
                    user.PortfolioLinks = model.PortfolioLinks;
                    user.YearsOfExperience = model.YearsOfExperience;
                    user.Skills = model.Skills;
                    user.Address = model.Address;
                    user.ExpectedLocation = model.ExpectedLocation;
                    user.ExpectedSalary = model.ExpectedSalary;
                }

                // --- XỬ LÝ THÔNG TIN CÔNG TY CHO NHÀ TUYỂN DỤNG (SEC-02: chỉ Chủ công ty hoặc Admin được sửa thông tin gốc) ---
                if (user.Role == "Recruiter")
                {
                    if (user.Company != null)
                    {
                        bool canEditCompany = user.Company.OwnerUserID == user.UserID || User.IsInRole("Admin");
                        if (canEditCompany)
                        {
                            string? trimmedName = string.IsNullOrWhiteSpace(companyName) ? null : companyName.Trim();
                            string? trimmedTax = string.IsNullOrWhiteSpace(taxCode) ? null : taxCode.Trim();

                            // Kiểm tra không cho đổi Tên/MST trùng với công ty khác
                            bool isDuplicateOther = await _context.Companies.AnyAsync(c =>
                                c.CompanyID != user.Company.CompanyID &&
                                ((trimmedName != null && c.Name.ToLower() == trimmedName.ToLower()) ||
                                 (trimmedTax != null && !string.IsNullOrEmpty(c.TaxCode) && c.TaxCode.ToLower() == trimmedTax.ToLower())));

                            if (isDuplicateOther)
                            {
                                TempData["ErrorMessage"] = "Tên doanh nghiệp hoặc mã số thuế trùng với một doanh nghiệp khác trên hệ thống.";
                                return RedirectToAction("Profile", new { t = "info" });
                            }

                            if (trimmedName != null) user.Company.Name = trimmedName;
                            if (companyAddress != null) user.Company.Address = companyAddress;
                            if (taxCode != null) user.Company.TaxCode = trimmedTax;
                            if (companyWebsite != null) user.Company.Website = companyWebsite;
                            if (companyIndustry != null) user.Company.Industry = companyIndustry;

                            user.Company.LogoUrl = user.AvatarUrl;
                            user.Company.Description = user.Summary;
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(companyName))
                    {
                        string inputCompName = companyName.Trim();
                        string? inputTax = string.IsNullOrWhiteSpace(taxCode) ? null : taxCode.Trim();
                        var existingComp = await _context.Companies.FirstOrDefaultAsync(c =>
                            c.Name.ToLower() == inputCompName.ToLower() ||
                            (inputTax != null && !string.IsNullOrEmpty(c.TaxCode) && c.TaxCode.ToLower() == inputTax.ToLower()));

                        if (existingComp != null)
                        {
                            // Không cho tự gắn/ghi đè công ty có sẵn -> tạo yêu cầu gia nhập chờ duyệt
                            bool hasPending = await _context.CompanyJoinRequests.AnyAsync(r =>
                                r.UserID == user.UserID && r.CompanyID == existingComp.CompanyID && r.Status == 0);
                            if (!hasPending)
                            {
                                _context.CompanyJoinRequests.Add(new CompanyJoinRequest
                                {
                                    UserID = user.UserID,
                                    CompanyID = existingComp.CompanyID,
                                    Status = 0,
                                    Note = $"Yêu cầu gia nhập từ hồ sơ (MST: {inputTax ?? "N/A"})",
                                    CreatedAt = DateTime.Now
                                });
                                await _context.SaveChangesAsync();
                                await NotifyCompanyJoinRequestAsync(existingComp, user);
                            }
                            TempData["WarningMessage"] = $"Doanh nghiệp \"{existingComp.Name}\" đã tồn tại. Yêu cầu gia nhập của bạn đã được gửi tới Chủ doanh nghiệp/Quản trị viên để duyệt.";
                        }
                        else
                        {
                            // Tạo mới công ty và gán user làm chủ sở hữu
                            var newCompany = new Company
                            {
                                Name = inputCompName,
                                Address = companyAddress,
                                TaxCode = inputTax,
                                Website = companyWebsite,
                                Industry = companyIndustry,
                                LogoUrl = user.AvatarUrl,
                                Description = user.Summary,
                                OwnerUserID = user.UserID,
                                CreatedAt = DateTime.Now
                            };
                            _context.Companies.Add(newCompany);
                            await _context.SaveChangesAsync();
                            user.CompanyID = newCompany.CompanyID;
                        }
                    }
                }

                await _context.SaveChangesAsync();

                // Đồng bộ 2 chiều SMARTCV-72: cập nhật 4 liên kết IT, Địa chỉ, Kỹ năng & Ảnh đại diện sang Kho cá nhân (UserProfileBlocks)
                if (user.Role != "Admin")
                {
                    string uploadsRoot = AppRuntimeHelper.GetUploadsFolder(_config, _webHostEnvironment.ContentRootPath);
                    await ProfileContactLinksHelper.SyncFromUserProfileToVaultAsync(_context, user, default, uploadsRoot);
                }

                // Cập nhật lại Claims để Header/Sidebar hiện tên mới ngay lập tức
                var existingSessionId = User.FindFirst("SessionId")?.Value ?? Guid.NewGuid().ToString();
                var existingLoginTime = User.FindFirst("LoginTime")?.Value ?? DateTime.UtcNow.Ticks.ToString();

                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, user.FullName),
                    new Claim(ClaimTypes.Email, user.Email),
                    new Claim("UserID", user.UserID.ToString()),
                    new Claim("AvatarUrl", user.AvatarUrl ?? "/images/default-avatar.png"), // Thêm cả Claim ảnh cho xịn
                    new Claim("IsPro", user.IsPro.ToString()),
                    new Claim(ClaimTypes.Role, user.Role ?? "User"),
                    new Claim("CompanyID", user.CompanyID?.ToString() ?? ""),
                    new Claim("SessionId", existingSessionId),
                    new Claim("LoginTime", existingLoginTime)
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(claimsIdentity),
                    new AuthenticationProperties { IsPersistent = true });

                TempData["SuccessMessage"] = "Cập nhật hồ sơ thành công!";
                return RedirectToAction("Profile");
            }

            return View(model);
        }

        // ==========================================
        // BẬT / TẮT TRẠNG THÁI TÌM VIỆC (#OpenToWork)
        // ==========================================
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleOpenToWork(bool? isOpenToWork = null)
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                return Json(new { success = false, message = "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại." });
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin tài khoản người dùng." });
            }

            // Cập nhật trạng thái tìm việc: dùng giá trị client truyền lên nếu có, hoặc đảo ngược trạng thái hiện tại
            user.IsOpenToWork = isOpenToWork.HasValue ? isOpenToWork.Value : !user.IsOpenToWork;
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                isOpenToWork = user.IsOpenToWork,
                message = user.IsOpenToWork
                    ? "Đã bật trạng thái Đang tìm việc (#OpenToWork). Hồ sơ của bạn đã sẵn sàng tiếp cận các nhà tuyển dụng!"
                    : "Đã tắt trạng thái Đang tìm việc."
            });
        }

        // ==========================================
        // ĐỔI MẬT KHẨU (CHANGE PASSWORD)
        // ==========================================
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)) 
                return RedirectToAction("Login");

            if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword) || string.IsNullOrEmpty(confirmPassword))
            {
                TempData["PasswordErrorMessage"] = "Vui lòng điền đầy đủ các trường.";
                return RedirectToAction("Profile", new { t = "password" });
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(newPassword, @"^(?=.*[a-zA-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).{8,}$"))
            {
                TempData["PasswordErrorMessage"] = "Mật khẩu mới phải từ 8 ký tự trở lên, chứa ít nhất 1 chữ cái, 1 chữ số và 1 ký tự đặc biệt.";
                return RedirectToAction("Profile", new { t = "password" });
            }

            if (newPassword != confirmPassword)
            {
                TempData["PasswordErrorMessage"] = "Mật khẩu mới và xác nhận mật khẩu không khớp.";
                return RedirectToAction("Profile", new { t = "password" });
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
            if (user == null) return NotFound();

            // Ignore external login users or users without password set like this
            if (string.IsNullOrEmpty(user.PasswordHash) || user.PasswordHash.StartsWith("EXTERNAL_LOGIN_"))
            {
                TempData["PasswordErrorMessage"] = "Tài khoản đăng nhập bằng mạng xã hội không thể đổi mật khẩu.";
                return RedirectToAction("Profile", new { t = "password" });
            }

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, user.PasswordHash))
            {
                TempData["PasswordErrorMessage"] = "Mật khẩu hiện tại không chính xác.";
                return RedirectToAction("Profile", new { t = "password" });
            }

            // --- THAY ĐỔI LOGIC: Không đổi ngay mà gửi Email xác nhận ---
            
            // 1. Tạo Token và lưu thông tin tạm thời
            string token = Guid.NewGuid().ToString();
            user.PasswordChangeToken = token;
            user.PasswordChangeTokenExpires = DateTime.Now.AddMinutes(15);
            user.PendingPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);

            await _context.SaveChangesAsync();

            // 2. Tạo link xác nhận
            var callbackUrl = Url.Action("ConfirmPasswordChange", "Account", 
                new { token = token }, protocol: Request.Scheme);

            // 3. Gửi Email
            string subject = "Xác nhận thay đổi mật khẩu - CVBuilder";
            string message = $@"
                <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; border: 1px solid #e0e0e0; border-radius: 10px;'>
                    <h2 style='color: #007bff; text-align: center;'>Xác nhận đổi mật khẩu</h2>
                    <p>Chào <strong>{user.FullName}</strong>,</p>
                    <p>Chúng tôi nhận được yêu cầu thay đổi mật khẩu cho tài khoản của bạn. Vui lòng nhấn vào nút bên dưới để xác nhận thay đổi này:</p>
                    <div style='text-align: center; margin: 30px 0;'>
                        <a href='{callbackUrl}' style='background-color: #007bff; color: white; padding: 12px 25px; text-decoration: none; border-radius: 5px; font-weight: bold;'>Xác nhận đổi mật khẩu</a>
                    </div>
                    <p style='color: #ff0000; font-size: 0.9em;'>Lưu ý: Liên kết này sẽ hết hạn trong vòng 15 phút.</p>
                    <p>Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email này hoặc liên hệ với bộ phận hỗ trợ để bảo mật tài khoản.</p>
                    <hr style='border: 0; border-top: 1px solid #eeeeee;'>
                    <p style='font-size: 0.8em; color: #777;'>Đây là email tự động, vui lòng không phản hồi.</p>
                </div>";

            try
            {
                await _emailService.SendEmailAsync(user.Email, subject, message);
                TempData["PasswordSuccessMessage"] = "Một liên kết xác nhận đã được gửi đến email của bạn. Vui lòng kiểm tra hộp thư.";
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi SendEmail Password: " + ex.Message);
                TempData["PasswordErrorMessage"] = "Lỗi hệ thống, hãy liên hệ admin để giải quyết";
            }

            return RedirectToAction("Profile", new { t = "password" });
        }

        // ==========================================
        // XÁC NHẬN ĐỔI MẬT KHẨU (CONFIRM CHANGE PASSWORD)
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> ConfirmPasswordChange(string token)
        {
            if (string.IsNullOrEmpty(token)) return RedirectToAction("Index", "Home");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.PasswordChangeToken == token);

            if (user == null || user.PasswordChangeTokenExpires < DateTime.Now || string.IsNullOrEmpty(user.PendingPasswordHash))
            {
                ViewBag.Error = "Liên kết xác nhận không hợp lệ hoặc đã hết hạn.";
                return View();
            }

            // Thực hiện đổi mật khẩu chính thức & thu hồi mọi phiên đăng nhập cũ (SEC-05)
            user.PasswordHash = user.PendingPasswordHash;
            user.LastLoginTime = DateTime.UtcNow.Ticks;
            
            // Xóa thông tin tạm
            user.PasswordChangeToken = null;
            user.PasswordChangeTokenExpires = null;
            user.PendingPasswordHash = null;

            await _context.SaveChangesAsync();
            DoAnCS.Services.SessionTracker.UpdateSession(user.UserID, user.LastLoginTime.Value);

            // GỬI EMAIL THÔNG BÁO THÀNH CÔNG
            string subject = "Thông báo: Thay đổi mật khẩu thành công";
            string message = $@"
                <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; border: 1px solid #e0e0e0; border-radius: 10px;'>
                    <h2 style='color: #28a745; text-align: center;'>Mật khẩu đã được thay đổi</h2>
                    <p>Chào <strong>{WebUtility.HtmlEncode(user.FullName)}</strong>,</p>
                    <p>Mật khẩu tài khoản của bạn đã được thay đổi thành công vào lúc {DateTime.Now.ToString("HH:mm dd/MM/yyyy")}.</p>
                    <p>Nếu bạn không thực hiện thay đổi này, hãy liên hệ ngay với chúng tôi để bảo mật tài khoản.</p>
                    <hr style='border: 0; border-top: 1px solid #eeeeee;'>
                    <p style='font-size: 0.8em; color: #777;'>Hệ thống CVBuilder chân trọng thông báo.</p>
                </div>";
            
            await _emailService.SendEmailAsync(user.Email, subject, message);

            ViewBag.Success = "Đổi mật khẩu thành công! Bây giờ bạn có thể đăng nhập bằng mật khẩu mới.";
            return View();
        }

        // ==========================================
        // NÂNG CẤP LÊN NHÀ TUYỂN DỤNG (UPGRADE TO EMPLOYER)
        // ==========================================
        [HttpPost]
        [Authorize(Roles = "User")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpgradeToEmployer(string companyName, string companyAddress, string taxCode)
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)) 
                return RedirectToAction("Login");

            if (string.IsNullOrEmpty(companyName))
            {
                TempData["EmployerErrorMessage"] = "Vui lòng nhập tên công ty.";
                return RedirectToAction("Profile", new { t = "employer" });
            }
            if (string.IsNullOrEmpty(taxCode))
            {
                TempData["EmployerErrorMessage"] = "Vui lòng nhập mã số thuế công ty.";
                return RedirectToAction("Profile", new { t = "employer" });
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
            if (user == null) return NotFound();

            if (user.Role == "Recruiter" || user.Role == "Admin")
            {
                return RedirectToAction("Profile");
            }

            // SEC-02: Kiểm tra trùng công ty theo Tên hoặc MST
            string inputCompName = companyName.Trim();
            string inputTaxCode = taxCode.Trim();
            var existingComp = await _context.Companies.FirstOrDefaultAsync(c =>
                c.Name.ToLower() == inputCompName.ToLower() ||
                (!string.IsNullOrEmpty(c.TaxCode) && c.TaxCode.ToLower() == inputTaxCode.ToLower()));

            if (existingComp != null)
            {
                // Không tự gán CompanyID -> tạo yêu cầu gia nhập chờ Chủ công ty / Admin duyệt
                bool hasPending = await _context.CompanyJoinRequests.AnyAsync(r =>
                    r.UserID == user.UserID && r.CompanyID == existingComp.CompanyID && r.Status == 0);
                if (!hasPending)
                {
                    _context.CompanyJoinRequests.Add(new CompanyJoinRequest
                    {
                        UserID = user.UserID,
                        CompanyID = existingComp.CompanyID,
                        Status = 0,
                        Note = $"Yêu cầu nâng cấp Nhà tuyển dụng (MST: {inputTaxCode}, Địa chỉ: {companyAddress?.Trim()})",
                        CreatedAt = DateTime.Now
                    });
                    await _context.SaveChangesAsync();
                    await NotifyCompanyJoinRequestAsync(existingComp, user);
                }

                TempData["SuccessMessage"] = $"Doanh nghiệp \"{existingComp.Name}\" đã tồn tại trên hệ thống. Yêu cầu gia nhập của bạn đã được gửi tới Chủ doanh nghiệp và Quản trị viên để xét duyệt!";
                return RedirectToAction("Profile", new { t = "employer" });
            }

            // Tạo mới công ty và gán user làm chủ sở hữu (OwnerUserID)
            var newCompany = new Company
            {
                Name = inputCompName,
                Address = string.IsNullOrWhiteSpace(companyAddress) ? null : companyAddress.Trim(),
                TaxCode = inputTaxCode,
                OwnerUserID = user.UserID,
                CreatedAt = DateTime.Now
            };

            _context.Companies.Add(newCompany);
            await _context.SaveChangesAsync();

            // Cập nhật User
            user.Role = "Recruiter";
            user.CompanyID = newCompany.CompanyID;
            // Hủy trạng thái Candidate Pro khi nâng cấp lên Recruiter
            user.IsPro = false;
            user.ProExpirationDate = null;

            await _context.SaveChangesAsync();

            // SEC-07: Cấp lại Cookie giữ nguyên cơ chế Single-Session (LoginTime + SessionId)
            await ReissueAuthCookiePreservingSessionAsync(user);

            TempData["SuccessMessage"] = "Chúc mừng! Bạn đã trở thành Nhà Tuyển Dụng (Chủ doanh nghiệp). Hãy bắt đầu đăng tin tuyển dụng nhé.";
            return RedirectToAction("Profile", new { t = "info" });
        }

        // ==========================================
        // DUYỆT / TỪ CHỐI / HỦY YÊU CẦU GIA NHẬP CÔNG TY (SEC-02)
        // ==========================================
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveCompanyJoinRequest(int requestId, string? returnUrl = null)
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (!int.TryParse(userIdClaim, out int reviewerId)) return RedirectToAction("Login");

            var joinReq = await _context.CompanyJoinRequests
                .Include(r => r.Company)
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.RequestID == requestId && r.Status == 0);

            if (joinReq == null || joinReq.Company == null || joinReq.User == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy yêu cầu gia nhập hợp lệ hoặc đã được xử lý.";
                return RedirectAfterJoinDecision(returnUrl);
            }

            bool isAdmin = User.IsInRole("Admin");
            bool isCompanyOwner = joinReq.Company.OwnerUserID == reviewerId;
            if (!isAdmin && !isCompanyOwner)
            {
                return Forbid();
            }

            joinReq.Status = 1; // Approved
            joinReq.ReviewedByUserID = reviewerId;
            joinReq.ReviewedAt = DateTime.Now;
            joinReq.DecisionNote = isAdmin ? "Được duyệt bởi Quản trị viên" : "Được duyệt bởi Chủ doanh nghiệp";

            // Gán tài khoản thành HR thành viên của doanh nghiệp (không đổi OwnerUserID)
            joinReq.User.Role = "Recruiter";
            joinReq.User.CompanyID = joinReq.CompanyID;
            joinReq.User.IsPro = false;
            joinReq.User.ProExpirationDate = null;

            await _context.SaveChangesAsync();

            await NotificationController.CreateNotification(
                _context, _hubContext, joinReq.UserID, "System",
                "Yêu cầu gia nhập doanh nghiệp đã được duyệt",
                $"Bạn đã được chấp thuận trở thành Nhà tuyển dụng thuộc {joinReq.Company.Name}. Vui lòng đăng nhập lại để cập nhật quyền.",
                "/Account/Profile");

            TempData["SuccessMessage"] = $"Đã duyệt {joinReq.User.FullName} gia nhập {joinReq.Company.Name}.";
            return RedirectAfterJoinDecision(returnUrl);
        }

        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectCompanyJoinRequest(int requestId, string? reason = null, string? returnUrl = null)
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (!int.TryParse(userIdClaim, out int reviewerId)) return RedirectToAction("Login");

            var joinReq = await _context.CompanyJoinRequests
                .Include(r => r.Company)
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.RequestID == requestId && r.Status == 0);

            if (joinReq == null || joinReq.Company == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy yêu cầu gia nhập hợp lệ.";
                return RedirectAfterJoinDecision(returnUrl);
            }

            bool isAdmin = User.IsInRole("Admin");
            bool isCompanyOwner = joinReq.Company.OwnerUserID == reviewerId;
            if (!isAdmin && !isCompanyOwner)
            {
                return Forbid();
            }

            joinReq.Status = 2; // Rejected
            joinReq.ReviewedByUserID = reviewerId;
            joinReq.ReviewedAt = DateTime.Now;
            joinReq.DecisionNote = string.IsNullOrWhiteSpace(reason) ? "Không được chấp thuận" : reason.Trim();

            await _context.SaveChangesAsync();

            await NotificationController.CreateNotification(
                _context, _hubContext, joinReq.UserID, "System",
                "Yêu cầu gia nhập doanh nghiệp bị từ chối",
                $"Yêu cầu gia nhập {joinReq.Company.Name} chưa được chấp thuận. Lý do: {joinReq.DecisionNote}",
                "/Account/Profile?t=employer");

            TempData["SuccessMessage"] = "Đã từ chối yêu cầu gia nhập doanh nghiệp.";
            return RedirectAfterJoinDecision(returnUrl);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelCompanyJoinRequest(int requestId)
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (!int.TryParse(userIdClaim, out int userId)) return RedirectToAction("Login");

            var joinReq = await _context.CompanyJoinRequests
                .FirstOrDefaultAsync(r => r.RequestID == requestId && r.UserID == userId && r.Status == 0);
            if (joinReq != null)
            {
                joinReq.Status = 3; // Cancelled
                joinReq.ReviewedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã hủy yêu cầu gia nhập doanh nghiệp.";
            }
            return RedirectToAction("Profile", new { t = "employer" });
        }

        private IActionResult RedirectAfterJoinDecision(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);
            if (User.IsInRole("Admin"))
                return RedirectToAction("Companies", "Admin");
            return RedirectToAction("Profile", new { t = "info" });
        }

        private async Task NotifyCompanyJoinRequestAsync(Company company, User requester)
        {
            try
            {
                if (company.OwnerUserID.HasValue)
                {
                    await NotificationController.CreateNotification(
                        _context, _hubContext, company.OwnerUserID.Value, "System",
                        "Có HR mới xin gia nhập doanh nghiệp",
                        $"{requester.FullName} ({requester.Email}) vừa gửi yêu cầu gia nhập {company.Name}.",
                        "/Account/Profile?t=info");
                }

                var adminIds = await _context.Users
                    .Where(u => u.Role == "Admin")
                    .Select(u => u.UserID)
                    .ToListAsync();
                foreach (var adminId in adminIds)
                {
                    if (company.OwnerUserID.HasValue && adminId == company.OwnerUserID.Value) continue;
                    await NotificationController.CreateNotification(
                        _context, _hubContext, adminId, "System",
                        "Yêu cầu HR gia nhập doanh nghiệp",
                        $"{requester.FullName} ({requester.Email}) xin gia nhập {company.Name}.",
                        "/Admin/Companies");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[NotifyCompanyJoinRequest] " + ex.Message);
            }
        }

        private async Task ReissueAuthCookiePreservingSessionAsync(User user)
        {
            var existingLoginTime = User.FindFirst("LoginTime")?.Value;
            long loginTimeTicks = long.TryParse(existingLoginTime, out var parsed)
                ? parsed
                : (user.LastLoginTime ?? DateTime.UtcNow.Ticks);

            if (!user.LastLoginTime.HasValue || user.LastLoginTime.Value == 0)
            {
                user.LastLoginTime = loginTimeTicks;
                await _context.SaveChangesAsync();
            }
            DoAnCS.Services.SessionTracker.RefreshCache(user.UserID, loginTimeTicks);

            var sessionId = User.FindFirst("SessionId")?.Value ?? Guid.NewGuid().ToString();
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim("UserID", user.UserID.ToString()),
                new Claim("AvatarUrl", user.AvatarUrl ?? "/images/default-avatar.png"),
                new Claim("IsPro", user.IsPro.ToString()),
                new Claim(ClaimTypes.Role, user.Role ?? "User"),
                new Claim("CompanyID", user.CompanyID?.ToString() ?? ""),
                new Claim("SessionId", sessionId),
                new Claim("LoginTime", loginTimeTicks.ToString())
            };

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                new AuthenticationProperties { IsPersistent = true });
        }

        // ==========================================
        // HỦY TƯ CÁCH NHÀ TUYỂN DỤNG (CANCEL EMPLOYER ROLE)
        // ==========================================
        [HttpPost]
        [Authorize(Roles = "Recruiter")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelEmployerRole()
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)) 
                return RedirectToAction("Login");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
            if (user == null) return NotFound();

            if (user.Role != "Recruiter")
            {
                return RedirectToAction("Profile");
            }

            // Gỡ thông tin công ty khỏi người dùng
            user.Role = "User";
            user.CompanyID = null;
            
            await _context.SaveChangesAsync();

            // SEC-07: Giữ nguyên LoginTime & SessionId để Single-Session tiếp tục hoạt động
            await ReissueAuthCookiePreservingSessionAsync(user);

            TempData["SuccessMessage"] = "Bạn đã hủy tư cách Nhà tuyển dụng và trở về vai trò Ứng viên thành công.";
            return RedirectToAction("Profile", new { t = "info" });
        }

        // ==========================================
        // NÂNG CẤP TÀI KHOẢN (UPGRADE)
        // ==========================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Upgrade()
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)) return RedirectToAction("Login");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
            if (user == null) return NotFound();

            // Nếu đã là Pro thì chuyển về Profile kèm thông báo
            if (user.IsPro)
            {
                TempData["InfoMessage"] = "Bạn hiện đang là thành viên Pro!";
                return RedirectToAction("Profile");
            }

            // Kiểm tra xem đã có yêu cầu nào đang chờ duyệt không
            var existingRequest = await _context.UpgradeRequests
                .OrderByDescending(r => r.RequestDate)
                .FirstOrDefaultAsync(r => r.UserID == userId && r.Status == 0);
            
            ViewBag.PendingRequest = existingRequest;

            return View();
        }

        private static (string PackageType, int ExpectedAmount) ResolvePayOSPackage(string? requestedPackage, string userRole)
        {
            // SEC-01: Khóa cứng giá gói theo đúng Role của tài khoản, chống thao túng packageType từ Client
            if (string.Equals(userRole, "Recruiter", StringComparison.OrdinalIgnoreCase))
            {
                return ("RecruiterPro", 100000);
            }
            return ("CandidatePro", 20000);
        }

        private static int ResolveExpectedAmountFromRequest(UpgradeRequest req)
        {
            if (req.ExpectedAmount.HasValue && req.ExpectedAmount.Value > 0)
                return req.ExpectedAmount.Value;
            if (!string.IsNullOrEmpty(req.PackageType))
                return string.Equals(req.PackageType, "RecruiterPro", StringComparison.OrdinalIgnoreCase) ? 100000 : 20000;
            if (!string.IsNullOrEmpty(req.Notes) && req.Notes.Contains("RecruiterPro", StringComparison.OrdinalIgnoreCase))
                return 100000;
            return 20000;
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePayOSPayment(string packageType = "CandidatePro")
        {
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)) return RedirectToAction("Login");

            var currentUser = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
            if (currentUser == null) return RedirectToAction("Login");

            var (resolvedPackage, expectedAmount) = ResolvePayOSPackage(packageType, currentUser.Role ?? "User");

            var existingRequest = await _context.UpgradeRequests.FirstOrDefaultAsync(r => r.UserID == userId && r.Status == 0);
            if (existingRequest != null)
            {
                _context.UpgradeRequests.Remove(existingRequest); // Xóa yêu cầu cũ đang treo
            }

            // Tạo yêu cầu mới (Status = 0: Đang chờ thanh toán)
            var request = new UpgradeRequest
            {
                UserID = userId,
                RequestDate = DateTime.Now,
                Status = 0,
                PackageType = resolvedPackage,
                ExpectedAmount = expectedAmount,
                Notes = $"Thanh toán PayOS - {resolvedPackage}"
            };

            _context.UpgradeRequests.Add(request);
            await _context.SaveChangesAsync();

            // Tạo OrderCode bằng số (kiểu long) < 9007199254740991
            long orderCode = long.Parse(DateTime.Now.ToString("yyMMddHHmmss") + (request.Id % 100).ToString("D2"));

            // Lưu chuẩn hóa vào cột OrderCode + giữ Notes tương thích ngược
            request.OrderCode = orderCode;
            request.Notes = $"Thanh toán PayOS - {resolvedPackage} - OrderCode: {orderCode}";
            await _context.SaveChangesAsync();

            try
            {
                string description = resolvedPackage == "RecruiterPro" ? $"Recruiter Pro {userId}" : $"CVBuilder Pro {userId}";

                string baseUrl = $"{Request.Scheme}://{Request.Host}";
                string returnUrl = $"{baseUrl}/Account/PaymentCallback";
                string cancelUrl = $"{baseUrl}/Account/PaymentCallback?cancel=true";

                var requestData = new CreatePaymentLinkRequest
                {
                    OrderCode = orderCode,
                    Amount = expectedAmount,
                    Description = description,
                    CancelUrl = cancelUrl,
                    ReturnUrl = returnUrl
                };

                CreatePaymentLinkResponse createPayment = await _payOS.PaymentRequests.CreateAsync(requestData);

                return Json(new { success = true, checkoutUrl = createPayment.CheckoutUrl, orderCode = orderCode });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi CreatePayOSPayment: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống khi tạo thanh toán, hãy thử lại." });
            }
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> PaymentCallback(string code, string status, bool cancel, long orderCode)
        {
            if (cancel || orderCode <= 0)
            {
                ViewBag.ErrorMessage = "Thanh toán đã bị hủy hoặc mã đơn hàng không hợp lệ.";
                return View("PaymentResult");
            }

            try
            {
                // SEC-01: Bắt buộc xác minh trực tiếp trạng thái giao dịch & số tiền từ máy chủ PayOS
                var paymentInfo = await _payOS.PaymentRequests.GetAsync(orderCode);
                if (paymentInfo == null || paymentInfo.Status != PaymentLinkStatus.Paid)
                {
                    ViewBag.ErrorMessage = "Giao dịch chưa được xác nhận thanh toán thành công trên hệ thống PayOS.";
                    return View("PaymentResult");
                }

                var upgradeRequest = await _context.UpgradeRequests
                    .FirstOrDefaultAsync(u => u.OrderCode == orderCode ||
                                              (u.OrderCode == null && u.Notes != null && u.Notes.Contains($"OrderCode: {orderCode}")));

                if (upgradeRequest == null)
                {
                    ViewBag.ErrorMessage = "Không tìm thấy yêu cầu nâng cấp khớp với mã đơn hàng.";
                    return View("PaymentResult");
                }

                int expectedAmount = ResolveExpectedAmountFromRequest(upgradeRequest);
                if (paymentInfo.AmountPaid < expectedAmount)
                {
                    ViewBag.ErrorMessage = "Số tiền thanh toán thực tế không khớp với giá trị gói dịch vụ.";
                    return View("PaymentResult");
                }

                if (upgradeRequest.Status == 0)
                {
                    upgradeRequest.Status = 1; // Đã thanh toán
                    upgradeRequest.DecisionDate = DateTime.Now;
                    upgradeRequest.TransactionId = paymentInfo.Id;

                    var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == upgradeRequest.UserID);
                    if (user != null)
                    {
                        user.IsPro = true;
                        user.ProExpirationDate = DateTime.Now.AddMonths(1);
                        await _context.SaveChangesAsync();
                        SessionTracker.UpdateProStatus(user.UserID, true);

                        // Cập nhật lại Cookie ngay lập tức nếu chính user đang đăng nhập (giữ nguyên Single-Session)
                        if (User.Identity != null && User.Identity.IsAuthenticated && User.FindFirst("UserID")?.Value == user.UserID.ToString())
                        {
                            await ReissueAuthCookiePreservingSessionAsync(user);
                        }
                    }
                    else
                    {
                        await _context.SaveChangesAsync();
                    }
                }

                ViewBag.SuccessMessage = "Thanh toán thành công! Gói Pro của bạn đã được kích hoạt ngay lập tức.";
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi xác minh PaymentCallback với PayOS: " + ex.Message);
                ViewBag.ErrorMessage = "Không thể xác minh giao dịch thanh toán với PayOS. Nếu bạn đã chuyển khoản, hệ thống sẽ tự kích hoạt qua Webhook hoặc hãy liên hệ hỗ trợ.";
            }

            return View("PaymentResult");
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> PayOSWebhook([FromBody] Webhook request)
        {
            try
            {
                WebhookData webhookData = await _payOS.Webhooks.VerifyAsync(request);

                if (webhookData.Code == "00") // Thanh toán thành công
                {
                    long orderCode = webhookData.OrderCode;

                    var upgradeRequest = await _context.UpgradeRequests
                        .FirstOrDefaultAsync(u => (u.OrderCode == orderCode ||
                                                   (u.OrderCode == null && u.Notes != null && u.Notes.Contains($"OrderCode: {orderCode}")))
                                                  && u.Status == 0);

                    if (upgradeRequest != null)
                    {
                        int expectedAmount = ResolveExpectedAmountFromRequest(upgradeRequest);
                        if (webhookData.Amount < expectedAmount)
                        {
                            Console.WriteLine($"[PayOSWebhook Warning] OrderCode={orderCode} số tiền không khớp: nhận {webhookData.Amount}, cần {expectedAmount}");
                            return BadRequest("Amount mismatch");
                        }

                        upgradeRequest.Status = 1; // Đã thanh toán
                        upgradeRequest.DecisionDate = DateTime.Now;
                        upgradeRequest.TransactionId = webhookData.TransactionDateTime;

                        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == upgradeRequest.UserID);
                        if (user != null)
                        {
                            user.IsPro = true;
                            user.ProExpirationDate = DateTime.Now.AddMonths(1);
                        }

                        await _context.SaveChangesAsync();
                        if (user != null)
                        {
                            SessionTracker.UpdateProStatus(user.UserID, true);
                        }
                    }
                }

                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi PayOS Webhook: " + ex.Message);
                return BadRequest("Invalid webhook data");
            }
        }



        // ==========================================
        // QUÊN MẬT KHẨU (FORGOT PASSWORD)
        // ==========================================
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("ForgotPasswordLimiter")]
        public async Task<IActionResult> ForgotPassword(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                ViewBag.Error = "Vui lòng nhập Email.";
                return View();
            }

            string normalizedEmail = email.Trim();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);

            // SEC-05: Luôn lưu Session & chuyển sang VerifyOTP với thông báo trung lập chuẩn OWASP (chống User Enumeration)
            HttpContext.Session.SetString("ResetEmail", normalizedEmail);
            TempData["InfoMessage"] = "Nếu địa chỉ email tồn tại trong hệ thống, mã OTP xác thực đã được gửi tới hộp thư của bạn.";

            if (user == null)
            {
                return RedirectToAction("VerifyOTP");
            }

            // Sinh mã OTP 6 số bằng Cryptographic RNG
            string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            user.PasswordResetOTP = otp;
            user.OTPExpires = DateTime.Now.AddMinutes(3); // Hiệu lực 3 phút
            user.OTPFailCount = 0; // Reset số lần sai

            await _context.SaveChangesAsync();

            // Gửi Email
            string subject = "Mã xác thực khôi phục mật khẩu - CVBuilder";
            string message = $@"
                <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; border: 1px solid #e0e0e0; border-radius: 10px;'>
                    <h2 style='color: #007bff; text-align: center;'>Mã xác thực OTP</h2>
                    <p>Chào <strong>{WebUtility.HtmlEncode(user.FullName)}</strong>,</p>
                    <p>Bạn đã yêu cầu khôi phục mật khẩu. Vui lòng sử dụng mã OTP dưới đây để xác thực:</p>
                    <div style='text-align: center; margin: 30px 0;'>
                        <span style='font-size: 32px; font-weight: bold; letter-spacing: 10px; color: #007bff; background: #f8f9fa; padding: 15px 30px; border-radius: 5px; border: 1px dashed #007bff;'>{otp}</span>
                    </div>
                    <p style='color: #ff0000; font-size: 0.9em;'>Lưu ý: Mã này sẽ hết hạn trong vòng 3 phút.</p>
                    <p>Nếu bạn không thực hiện yêu cầu này, vui lòng bảo mật tài khoản của mình.</p>
                    <hr style='border: 0; border-top: 1px solid #eeeeee;'>
                    <p style='font-size: 0.8em; color: #777;'>Hệ thống CVBuilder chân trọng thông báo.</p>
                </div>";

            try
            {
                await _emailService.SendEmailAsync(user.Email, subject, message);
                // Lưu email vào session để dùng ở bước tiếp theo
                HttpContext.Session.SetString("ResetEmail", email);
                return RedirectToAction("VerifyOTP");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi ForgotPassword SendEmail: " + ex.Message);
                ViewBag.Error = "Lỗi hệ thống, hãy liên hệ admin để giải quyết";
                return View();
            }
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult VerifyOTP()
        {
            var email = HttpContext.Session.GetString("ResetEmail");
            if (string.IsNullOrEmpty(email)) return RedirectToAction("ForgotPassword");
            
            ViewBag.Email = email;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyOTP(string otp)
        {
            var email = HttpContext.Session.GetString("ResetEmail");
            if (string.IsNullOrEmpty(email)) return RedirectToAction("ForgotPassword");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null)
            {
                ViewBag.Email = email;
                ViewBag.Error = "Mã OTP không chính xác hoặc đã hết hạn.";
                return View();
            }

            if ((user.OTPFailCount ?? 0) >= 5)
            {
                ViewBag.Error = "Bạn đã nhập sai quá 5 lần. Vui lòng yêu cầu mã mới.";
                return View();
            }

            if (user.OTPExpires < DateTime.Now)
            {
                ViewBag.Error = "Mã OTP đã hết hạn. Vui lòng yêu cầu mã mới.";
                return View();
            }

            if (user.PasswordResetOTP != otp)
            {
                user.OTPFailCount = (user.OTPFailCount ?? 0) + 1;
                await _context.SaveChangesAsync();
                ViewBag.Error = $"Mã OTP không chính xác. Bạn còn {5 - user.OTPFailCount} lần thử.";
                return View();
            }

            // Nếu đúng, đánh dấu là đã xác thực xong
            HttpContext.Session.SetString("OTPVerified", "true");
            return RedirectToAction("ResetPassword");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword()
        {
            var verified = HttpContext.Session.GetString("OTPVerified");
            if (verified != "true") return RedirectToAction("ForgotPassword");

            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(string newPassword, string confirmPassword)
        {
            var verified = HttpContext.Session.GetString("OTPVerified");
            var email = HttpContext.Session.GetString("ResetEmail");

            if (verified != "true" || string.IsNullOrEmpty(email)) return RedirectToAction("ForgotPassword");

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 8 ||
                !newPassword.Any(char.IsLetter) || !newPassword.Any(char.IsDigit))
            {
                ViewBag.Error = "Mật khẩu mới phải có tối thiểu 8 ký tự, bao gồm cả chữ cái và chữ số.";
                return View();
            }

            if (newPassword != confirmPassword)
            {
                ViewBag.Error = "Mật khẩu xác nhận không khớp.";
                return View();
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user != null)
            {
                // Chỉ gọi BCrypt.Verify với mật khẩu hash chuẩn BCrypt ($2...) để tránh crash SaltParseException ở tài khoản OAuth
                bool isBcryptHash = !string.IsNullOrEmpty(user.PasswordHash) && user.PasswordHash.StartsWith("$2", StringComparison.Ordinal);
                if (isBcryptHash && BCrypt.Net.BCrypt.Verify(newPassword, user.PasswordHash))
                {
                    ViewBag.Error = "Mật khẩu mới không được trùng với mật khẩu cũ.";
                    return View();
                }

                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
                // Thu hồi toàn bộ phiên đăng nhập cũ (SEC-05)
                user.LastLoginTime = DateTime.UtcNow.Ticks;

                // Xóa OTP
                user.PasswordResetOTP = null;
                user.OTPExpires = null;
                user.OTPFailCount = 0;

                await _context.SaveChangesAsync();
                DoAnCS.Services.SessionTracker.UpdateSession(user.UserID, user.LastLoginTime.Value);

                // Xóa session
                HttpContext.Session.Remove("ResetEmail");
                HttpContext.Session.Remove("OTPVerified");

                TempData["SuccessMessage"] = "Đặt lại mật khẩu thành công! Hãy đăng nhập lại.";
                return RedirectToAction("Login");
            }

            return RedirectToAction("ForgotPassword");
        }

        // ==========================================
        // TRANG BÁO LỖI QUYỀN TRUY CẬP (ACCESS DENIED)
        // ==========================================
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private string GetClientIPAddress()
        {
            // SEC-06: Tin cậy IP đã qua ForwardedHeadersMiddleware (không đọc thô header X-Forwarded-For dễ bị giả mạo)
            string? ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            if (ip == "::1")
            {
                ip = "127.0.0.1";
            }
            return string.IsNullOrEmpty(ip) ? "Không xác định" : ip;
        }

        private string ParseUserAgent(string userAgent)
        {
            if (string.IsNullOrEmpty(userAgent)) return "Thiết bị không xác định";

            string ua = userAgent.ToLower();
            string os = "HĐH khác";
            if (ua.Contains("windows")) os = "Windows";
            else if (ua.Contains("android")) os = "Android";
            else if (ua.Contains("iphone") || ua.Contains("ipad")) os = "iOS";
            else if (ua.Contains("macintosh") || ua.Contains("mac os")) os = "macOS";
            else if (ua.Contains("linux")) os = "Linux";

            string browser = "Trình duyệt khác";
            if (ua.Contains("edg/")) browser = "Edge";
            else if (ua.Contains("chrome") && !ua.Contains("edg") && !ua.Contains("opr")) browser = "Chrome";
            else if (ua.Contains("safari") && !ua.Contains("chrome")) browser = "Safari";
            else if (ua.Contains("firefox")) browser = "Firefox";
            else if (ua.Contains("opr/") || ua.Contains("opera")) browser = "Opera";

            return $"{browser} trên {os}";
        }

        private async Task<string> GetLocationFromIPAsync(string ip)
        {
            try
            {
                using (var client = new System.Net.Http.HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(2); // Timeout 2s để không treo luồng chính
                    
                    // Nếu là IP local/loopback, gọi API không truyền IP để lấy vị trí của chính đường truyền internet hiện tại
                    string url = $"http://ip-api.com/json/{ip}?lang=vi";
                    if (string.IsNullOrEmpty(ip) || ip == "127.0.0.1" || ip == "::1" || ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
                    {
                        url = "http://ip-api.com/json/?lang=vi";
                    }

                    var response = await System.Net.Http.Json.HttpClientJsonExtensions.GetFromJsonAsync<IpApiResponse>(client, url);
                    if (response != null && response.status == "success")
                    {
                        var parts = new List<string>();
                        if (!string.IsNullOrEmpty(response.city)) parts.Add(response.city);
                        if (!string.IsNullOrEmpty(response.regionName) && response.regionName != response.city) parts.Add(response.regionName);
                        if (!string.IsNullOrEmpty(response.country)) parts.Add(response.country);
                        
                        string location = string.Join(", ", parts);
                        
                        // Chú thích thêm để người dùng biết vị trí được giải quyết qua mạng của host khi test ở local
                        if (string.IsNullOrEmpty(ip) || ip == "127.0.0.1" || ip == "::1" || ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
                        {
                            location += " (Mạng nội bộ)";
                        }
                        return location;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[IP Geolocation] Lỗi định vị IP {ip}: {ex.Message}");
            }
            return "Không xác định";
        }

        private class IpApiResponse
        {
            public string status { get; set; } = string.Empty;
            public string country { get; set; } = string.Empty;
            public string regionName { get; set; } = string.Empty;
            public string city { get; set; } = string.Empty;
        }

        private class LoginAttempt
        {
            public int FailedCount { get; set; }
            public DateTime? LockoutEnd { get; set; }
            public bool IsLocked => LockoutEnd.HasValue && DateTime.UtcNow < LockoutEnd.Value;
        }
    }
}
