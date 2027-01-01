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
    /// Khởi tạo và đồng bộ bộ 6 kịch bản Playwright E2E chuẩn cho Automation Testing Dashboard.
    /// Tự động nâng cấp các bước cũ lỗi thời (ví dụ GET /Account/Logout) và bổ sung các luồng mới (Canvas CV, Interview Practice).
    /// </summary>
    public static class TestingDatabaseInitializer
    {
        public static readonly string[] AllScenarioNames =
        {
            "Auth E2E",
            "Jobs E2E",
            "Auth Validation E2E",
            "Jobs Validation E2E",
            "Canvas CV E2E",
            "Interview Practice E2E"
        };

        /// <summary>
        /// Chạy idempotent khi khởi động ứng dụng:
        /// - Bổ sung kịch bản còn thiếu trong 6 kịch bản chuẩn.
        /// - Tự động nâng cấp kịch bản cũ nếu phát hiện bước GET /Account/Logout hoặc email fixture cũ chưa tự seed.
        /// </summary>
        public static async Task EnsureDefaultScenariosAsync(AppDbContext context)
        {
            var defaults = BuildDefaultSteps();
            var existingSteps = await context.TestSteps.ToListAsync();

            bool hasChanges = false;
            foreach (var scenario in AllScenarioNames)
            {
                var current = existingSteps.Where(s => s.ScenarioName == scenario).OrderBy(s => s.StepOrder).ToList();
                bool isMissing = current.Count == 0;
                bool isOutdated = current.Any(s =>
                    (s.ActionType == "Navigate" && string.Equals(s.Value, "/Account/Logout", StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals(s.Value, "existed_user_validation@smartcv.vn", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s.Value, "existed_recruiter_validation@smartcv.vn", StringComparison.OrdinalIgnoreCase));

                if (isMissing || isOutdated)
                {
                    if (current.Count > 0)
                    {
                        context.TestSteps.RemoveRange(current);
                    }

                    var targetSteps = defaults.Where(d => d.ScenarioName == scenario).OrderBy(d => d.StepOrder).ToList();
                    context.TestSteps.AddRange(targetSteps);
                    hasChanges = true;
                }
            }

            if (hasChanges)
            {
                await context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Khôi phục toàn bộ 6 kịch bản Playwright E2E về cấu hình chuẩn mặc định (gọi từ Tab 4 TestingDashboard).
        /// </summary>
        public static async Task ResetDefaultScenariosAsync(AppDbContext context, string? targetScenario = null)
        {
            var defaults = BuildDefaultSteps();
            if (!string.IsNullOrWhiteSpace(targetScenario))
            {
                var old = await context.TestSteps.Where(s => s.ScenarioName == targetScenario).ToListAsync();
                if (old.Count > 0) context.TestSteps.RemoveRange(old);

                var fresh = defaults.Where(d => d.ScenarioName == targetScenario).OrderBy(d => d.StepOrder).ToList();
                context.TestSteps.AddRange(fresh);
            }
            else
            {
                var oldAll = await context.TestSteps.Where(s => AllScenarioNames.Contains(s.ScenarioName)).ToListAsync();
                if (oldAll.Count > 0) context.TestSteps.RemoveRange(oldAll);
                context.TestSteps.AddRange(defaults);
            }

            await context.SaveChangesAsync();
        }

        public static List<TestStep> BuildDefaultSteps()
        {
            var list = new List<TestStep>();

            void Add(string scenario, string action, string selector, string val, string desc)
            {
                int nextOrder = list.Count(x => x.ScenarioName == scenario) + 1;
                list.Add(new TestStep
                {
                    ScenarioName = scenario,
                    StepOrder = nextOrder,
                    ActionType = action,
                    TargetSelector = string.IsNullOrEmpty(selector) ? null : selector,
                    Value = val,
                    Description = desc
                });
            }

            // 1. Auth E2E
            const string s1 = "Auth E2E";
            Add(s1, "Navigate", "", "/Account/Login", "Mở trang Đăng nhập / Đăng ký");
            Add(s1, "Click", ".register-btn", "600", "Chuyển sang biểu mẫu Đăng ký");
            Add(s1, "Fill", "input[name='Register.FullName']", "E2E Candidate", "Nhập họ tên ứng viên");
            Add(s1, "Fill", "input[name='Register.Email']", "test_e2e_candidate@smartcv.vn", "Nhập email ứng viên kiểm thử");
            Add(s1, "Fill", "input[name='Register.Password']", "Password123!", "Nhập mật khẩu hợp lệ");
            Add(s1, "Fill", "input[name='Register.ConfirmPassword']", "Password123!", "Xác nhận mật khẩu");
            Add(s1, "Click", ".form-box.register button[type='submit']", "", "Gửi biểu mẫu Đăng ký");
            Add(s1, "AssertUrl", "", "**/Account/VerifyRegisterOTP*", "Chuyển sang màn hình xác thực OTP");
            Add(s1, "Fill", ".otp-input", "123456", "Nhập mã OTP kiểm thử 123456");
            Add(s1, "Click", "form button[type='submit']", "", "Xác nhận mã OTP");
            Add(s1, "AssertUrl", "", "**/Account/Login*", "Quay về trang Đăng nhập sau kích hoạt");
            Add(s1, "Fill", "input[name='Login.Email']", "test_e2e_candidate@smartcv.vn", "Nhập email đăng nhập");
            Add(s1, "Fill", "input[name='Login.Password']", "Password123!", "Nhập mật khẩu đăng nhập");
            Add(s1, "Click", ".form-box.login button[type='submit']", "", "Bấm nút Đăng nhập");
            Add(s1, "AssertUrl", "", "/", "Đăng nhập thành công về Trang chủ");
            Add(s1, "PostLogout", "", "/Account/Logout", "Đăng xuất an toàn qua POST + CSRF");
            Add(s1, "AssertUrl", "", "/", "Xác nhận đã đăng xuất về Trang chủ");

            // 2. Jobs E2E
            const string s2 = "Jobs E2E";
            Add(s2, "Navigate", "", "/Account/Login", "Mở trang Đăng nhập / Đăng ký");
            Add(s2, "Click", ".register-btn", "600", "Chuyển sang biểu mẫu Đăng ký");
            Add(s2, "Fill", "input[name='Register.FullName']", "E2E Recruiter User", "Nhập họ tên Nhà tuyển dụng");
            Add(s2, "Fill", "input[name='Register.Email']", "test_e2e_recruiter@smartcv.vn", "Nhập email Nhà tuyển dụng");
            Add(s2, "Fill", "input[name='Register.Password']", "Password123!", "Nhập mật khẩu");
            Add(s2, "Fill", "input[name='Register.ConfirmPassword']", "Password123!", "Xác nhận mật khẩu");
            Add(s2, "Select", "#roleSelect", "Recruiter", "Chọn vai trò Nhà tuyển dụng");
            Add(s2, "Fill", "input[name='Register.CompanyName']", "E2E Test Company", "Nhập tên doanh nghiệp mới");
            Add(s2, "Fill", "input[name='Register.TaxCode']", "0319998877", "Nhập mã số thuế doanh nghiệp");
            Add(s2, "Click", ".form-box.register button[type='submit']", "", "Gửi biểu mẫu Đăng ký HR");
            Add(s2, "AssertUrl", "", "**/Account/VerifyRegisterOTP*", "Chuyển sang trang OTP");
            Add(s2, "Fill", ".otp-input", "123456", "Nhập mã OTP kiểm thử 123456");
            Add(s2, "Click", "form button[type='submit']", "", "Xác thực OTP");
            Add(s2, "AssertUrl", "", "**/Account/Login*", "Chuyển về trang Đăng nhập");
            Add(s2, "Fill", "input[name='Login.Email']", "test_e2e_recruiter@smartcv.vn", "Nhập email HR");
            Add(s2, "Fill", "input[name='Login.Password']", "Password123!", "Nhập mật khẩu HR");
            Add(s2, "Click", ".form-box.login button[type='submit']", "", "Đăng nhập tài khoản HR");
            Add(s2, "AssertUrl", "", "/", "Về Trang chủ sau đăng nhập");
            Add(s2, "Navigate", "", "/Jobs/Create", "Mở trang Đăng tin tuyển dụng");
            Add(s2, "Fill", "input[name='Title']", "Vị trí tuyển dụng E2E Test", "Nhập tiêu đề tin tuyển dụng");
            Add(s2, "Select", "#salaryType", "Nhập liệu", "Chọn chế độ nhập lương cụ thể");
            Add(s2, "Fill", "#customSalary", "18-25", "Nhập khoảng lương 18-25 triệu");
            Add(s2, "Fill", "input[name='Deadline']", "TOMORROW", "Đặt hạn nộp hồ sơ vào ngày mai");
            Add(s2, "Fill", "input[name='Location']", "TP. Hồ Chí Minh", "Điền địa điểm làm việc");
            Add(s2, "Fill", "textarea[name='Description']", "Phát triển hệ thống Web .NET Core và tích hợp AI.", "Nhập mô tả công việc");
            Add(s2, "Fill", "textarea[name='Requirements']", "Thành thạo C#, ASP.NET Core, SQL Server.", "Nhập yêu cầu ứng viên");
            Add(s2, "Click", "form button[type='submit']", "", "Gửi biểu mẫu Đăng tin");
            Add(s2, "AssertUrl", "", "**/Jobs/Manage*", "Chuyển hướng về Quản lý tin tuyển dụng");
            Add(s2, "AssertText", "body", "Vị trí tuyển dụng E2E Test", "Xác nhận tin mới xuất hiện trên danh sách");
            Add(s2, "PostLogout", "", "/Account/Logout", "Đăng xuất tài khoản HR an toàn");

            // 3. Auth Validation E2E
            const string s3 = "Auth Validation E2E";
            Add(s3, "Navigate", "", "/Account/Login", "Mở trang Đăng nhập");
            Add(s3, "Click", ".register-btn", "500", "Chuyển sang tab Đăng ký");
            Add(s3, "Fill", "input[name='Register.FullName']", "E2E Validation User", "Nhập họ tên hợp lệ");
            Add(s3, "Fill", "input[name='Register.Email']", "test_e2e_fixture_user@smartcv.vn", "Nhập email đã tồn tại để kiểm tra chặn trùng");
            Add(s3, "Fill", "input[name='Register.Password']", "Password123!", "Nhập mật khẩu hợp lệ");
            Add(s3, "Fill", "input[name='Register.ConfirmPassword']", "Password123!", "Nhập xác nhận mật khẩu");
            Add(s3, "Click", ".form-box.register button[type='submit']", "", "Gửi form đăng ký trùng email");
            Add(s3, "AssertText", ".form-box.register .auth-error-alert", "Email này đã được đăng ký", "Xác nhận thông báo chặn trùng email");
            Add(s3, "Navigate", "", "/Account/Login", "Quay lại tab Đăng nhập");
            Add(s3, "Fill", "input[name='Login.Email']", "test_e2e_fixture_user@smartcv.vn", "Nhập email đúng");
            Add(s3, "Fill", "input[name='Login.Password']", "WrongPass123!", "Nhập sai mật khẩu");
            Add(s3, "Click", ".form-box.login button[type='submit']", "", "Gửi form đăng nhập sai mật khẩu");
            Add(s3, "AssertText", ".form-box.login .auth-error-alert", "không chính xác", "Xác nhận cảnh báo sai thông tin đăng nhập");

            // 4. Jobs Validation E2E
            const string s4 = "Jobs Validation E2E";
            Add(s4, "Navigate", "", "/Account/Login", "Mở trang Đăng nhập");
            Add(s4, "Fill", "input[name='Login.Email']", "test_e2e_fixture_hr@smartcv.vn", "Nhập email HR kiểm thử");
            Add(s4, "Fill", "input[name='Login.Password']", "Password123!", "Nhập mật khẩu HR");
            Add(s4, "Click", ".form-box.login button[type='submit']", "", "Đăng nhập HR");
            Add(s4, "AssertUrl", "", "/", "Về Trang chủ");
            Add(s4, "Navigate", "", "/Jobs/Create", "Mở trang Đăng tin tuyển dụng");
            Add(s4, "Click", "form button[type='submit']", "", "Gửi form trống để kiểm tra ràng buộc");
            Add(s4, "AssertText", "span[data-valmsg-for='Title']", "Tiêu đề là bắt buộc", "Xác nhận báo lỗi thiếu Tiêu đề");
            Add(s4, "Fill", "input[name='Title']", "Validation Job Test", "Nhập tiêu đề hợp lệ");
            Add(s4, "Fill", "textarea[name='Description']", "Mô tả kiểm thử validation.", "Nhập mô tả");
            Add(s4, "Fill", "textarea[name='Requirements']", "Yêu cầu kiểm thử validation.", "Nhập yêu cầu");
            Add(s4, "Fill", "input[name='Location']", "Hà Nội", "Điền địa điểm");
            Add(s4, "Fill", "input[name='Deadline']", "2020-01-01", "Nhập hạn nộp trong quá khứ");
            Add(s4, "Click", "form button[type='submit']", "", "Gửi form với hạn nộp quá khứ");
            Add(s4, "AssertText", "span[data-valmsg-for='Deadline']", "lớn hơn", "Xác nhận chặn hạn nộp trong quá khứ");
            Add(s4, "PostLogout", "", "/Account/Logout", "Đăng xuất HR");

            // 5. Canvas CV E2E (Mới: Kiểm thử Kho mẫu Live A4 -> Mở trình thiết kế Canvas Studio)
            const string s5 = "Canvas CV E2E";
            Add(s5, "Navigate", "", "/Account/Login", "Mở trang Đăng nhập");
            Add(s5, "Fill", "input[name='Login.Email']", "test_e2e_fixture_user@smartcv.vn", "Nhập email ứng viên kiểm thử");
            Add(s5, "Fill", "input[name='Login.Password']", "Password123!", "Nhập mật khẩu ứng viên");
            Add(s5, "Click", ".form-box.login button[type='submit']", "", "Đăng nhập ứng viên");
            Add(s5, "AssertUrl", "", "/", "Về Trang chủ");
            Add(s5, "Navigate", "", "/Resume/CanvasTemplates", "Mở Kho mẫu CV thiết kế tự do (Live A4)");
            Add(s5, "AssertText", "body", "Kho Mẫu CV", "Xác nhận danh sách mẫu CV trực tuyến hiển thị");
            Add(s5, "EvalClick", "form[action*='CreateCanvas'] button[type='submit']", "", "Chọn mẫu CV đầu tiên để khởi tạo bản thiết kế");
            Add(s5, "AssertUrl", "", "**/Resume/Studio*", "Chuyển vào không gian thiết kế CV Canvas Studio");
            Add(s5, "AssertText", "body", "Xuất PDF", "Xác nhận thanh công cụ Canvas Studio & khung A4 sẵn sàng");
            Add(s5, "PostLogout", "", "/Account/Logout", "Đăng xuất ứng viên");

            // 6. Interview Practice E2E (Mới: Kiểm thử Phòng luyện phỏng vấn AI & Ngân hàng Đề Trắc nghiệm IT)
            const string s6 = "Interview Practice E2E";
            Add(s6, "Navigate", "", "/Account/Login", "Mở trang Đăng nhập");
            Add(s6, "Fill", "input[name='Login.Email']", "test_e2e_fixture_user@smartcv.vn", "Nhập email ứng viên kiểm thử");
            Add(s6, "Fill", "input[name='Login.Password']", "Password123!", "Nhập mật khẩu ứng viên");
            Add(s6, "Click", ".form-box.login button[type='submit']", "", "Đăng nhập ứng viên");
            Add(s6, "AssertUrl", "", "/", "Về Trang chủ");
            Add(s6, "Navigate", "", "/Interview/Practice", "Mở trung tâm Luyện phỏng vấn AI");
            Add(s6, "AssertText", "body", "Luyện phỏng vấn AI", "Xác nhận giao diện Luyện phỏng vấn thích ứng 3 cấp");
            Add(s6, "EvalClick", "#btnTodayQuickDrill", "", "Bấm khởi tạo nhanh bài ôn 5 câu từ Ngân hàng Đề IT");
            Add(s6, "AssertUrl", "", "**/Interview/PracticeQuiz*", "Chuyển vào phòng thi Trắc nghiệm IT");
            Add(s6, "AssertText", "body", "Nộp bài", "Xác nhận đề trắc nghiệm và bảng câu hỏi tải thành công");
            Add(s6, "PostLogout", "", "/Account/Logout", "Đăng xuất ứng viên");

            return list;
        }
    }
}
