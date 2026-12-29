USE DoAnWebCS;
GO

-- ============================================================================
-- SCRIPT SEED DỮ LIỆU: 6 KỊCH BẢN KIỂM THỬ PLAYWRIGHT E2E (TestSteps)
-- Cập nhật đồng bộ với TestingDatabaseInitializer.cs (2026-12-29)
-- ============================================================================

DELETE FROM TestSteps WHERE ScenarioName IN (
    'Auth E2E',
    'Jobs E2E',
    'Auth Validation E2E',
    'Jobs Validation E2E',
    'Canvas CV E2E',
    'Interview Practice E2E'
);
GO

-- 1. KỊCH BẢN: Auth E2E
INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Auth E2E', 1, 'Navigate', NULL, '/Account/Login', N'Mở trang Đăng nhập / Đăng ký'),
('Auth E2E', 2, 'Click', '.register-btn', '600', N'Chuyển sang biểu mẫu Đăng ký'),
('Auth E2E', 3, 'Fill', 'input[name=''Register.FullName'']', 'E2E Candidate', N'Nhập họ tên ứng viên'),
('Auth E2E', 4, 'Fill', 'input[name=''Register.Email'']', 'test_e2e_candidate@smartcv.vn', N'Nhập email ứng viên kiểm thử'),
('Auth E2E', 5, 'Fill', 'input[name=''Register.Password'']', 'Password123!', N'Nhập mật khẩu hợp lệ'),
('Auth E2E', 6, 'Fill', 'input[name=''Register.ConfirmPassword'']', 'Password123!', N'Xác nhận mật khẩu'),
('Auth E2E', 7, 'Click', '.form-box.register button[type=''submit'']', '', N'Gửi biểu mẫu Đăng ký'),
('Auth E2E', 8, 'AssertUrl', NULL, '**/Account/VerifyRegisterOTP*', N'Chuyển sang màn hình xác thực OTP'),
('Auth E2E', 9, 'Fill', '.otp-input', '123456', N'Nhập mã OTP kiểm thử 123456'),
('Auth E2E', 10, 'Click', 'form button[type=''submit'']', '', N'Xác nhận mã OTP'),
('Auth E2E', 11, 'AssertUrl', NULL, '**/Account/Login*', N'Quay về trang Đăng nhập sau kích hoạt'),
('Auth E2E', 12, 'Fill', 'input[name=''Login.Email'']', 'test_e2e_candidate@smartcv.vn', N'Nhập email đăng nhập'),
('Auth E2E', 13, 'Fill', 'input[name=''Login.Password'']', 'Password123!', N'Nhập mật khẩu đăng nhập'),
('Auth E2E', 14, 'Click', '.form-box.login button[type=''submit'']', '', N'Bấm nút Đăng nhập'),
('Auth E2E', 15, 'AssertUrl', NULL, '/', N'Đăng nhập thành công về Trang chủ'),
('Auth E2E', 16, 'PostLogout', NULL, '/Account/Logout', N'Đăng xuất an toàn qua POST + CSRF'),
('Auth E2E', 17, 'AssertUrl', NULL, '/', N'Xác nhận đã đăng xuất về Trang chủ');
GO

-- 2. KỊCH BẢN: Jobs E2E
INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Jobs E2E', 1, 'Navigate', NULL, '/Account/Login', N'Mở trang Đăng nhập / Đăng ký'),
('Jobs E2E', 2, 'Click', '.register-btn', '600', N'Chuyển sang biểu mẫu Đăng ký'),
('Jobs E2E', 3, 'Fill', 'input[name=''Register.FullName'']', 'E2E Recruiter User', N'Nhập họ tên Nhà tuyển dụng'),
('Jobs E2E', 4, 'Fill', 'input[name=''Register.Email'']', 'test_e2e_recruiter@smartcv.vn', N'Nhập email Nhà tuyển dụng'),
('Jobs E2E', 5, 'Fill', 'input[name=''Register.Password'']', 'Password123!', N'Nhập mật khẩu'),
('Jobs E2E', 6, 'Fill', 'input[name=''Register.ConfirmPassword'']', 'Password123!', N'Xác nhận mật khẩu'),
('Jobs E2E', 7, 'Select', '#roleSelect', 'Recruiter', N'Chọn vai trò Nhà tuyển dụng'),
('Jobs E2E', 8, 'Fill', 'input[name=''Register.CompanyName'']', 'E2E Test Company', N'Nhập tên doanh nghiệp mới'),
('Jobs E2E', 9, 'Fill', 'input[name=''Register.TaxCode'']', '0319998877', N'Nhập mã số thuế doanh nghiệp'),
('Jobs E2E', 10, 'Click', '.form-box.register button[type=''submit'']', '', N'Gửi biểu mẫu Đăng ký HR'),
('Jobs E2E', 11, 'AssertUrl', NULL, '**/Account/VerifyRegisterOTP*', N'Chuyển sang trang OTP'),
('Jobs E2E', 12, 'Fill', '.otp-input', '123456', N'Nhập mã OTP kiểm thử 123456'),
('Jobs E2E', 13, 'Click', 'form button[type=''submit'']', '', N'Xác thực OTP'),
('Jobs E2E', 14, 'AssertUrl', NULL, '**/Account/Login*', N'Chuyển về trang Đăng nhập'),
('Jobs E2E', 15, 'Fill', 'input[name=''Login.Email'']', 'test_e2e_recruiter@smartcv.vn', N'Nhập email HR'),
('Jobs E2E', 16, 'Fill', 'input[name=''Login.Password'']', 'Password123!', N'Nhập mật khẩu HR'),
('Jobs E2E', 17, 'Click', '.form-box.login button[type=''submit'']', '', N'Đăng nhập tài khoản HR'),
('Jobs E2E', 18, 'AssertUrl', NULL, '/', N'Về Trang chủ sau đăng nhập'),
('Jobs E2E', 19, 'Navigate', NULL, '/Jobs/Create', N'Mở trang Đăng tin tuyển dụng'),
('Jobs E2E', 20, 'Fill', 'input[name=''Title'']', N'Vị trí tuyển dụng E2E Test', N'Nhập tiêu đề tin tuyển dụng'),
('Jobs E2E', 21, 'Select', '#salaryType', N'Nhập liệu', N'Chọn chế độ nhập lương cụ thể'),
('Jobs E2E', 22, 'Fill', '#customSalary', '18-25', N'Nhập khoảng lương 18-25 triệu'),
('Jobs E2E', 23, 'Fill', 'input[name=''Deadline'']', 'TOMORROW', N'Đặt hạn nộp hồ sơ vào ngày mai'),
('Jobs E2E', 24, 'Fill', 'input[name=''Location'']', N'TP. Hồ Chí Minh', N'Điền địa điểm làm việc'),
('Jobs E2E', 25, 'Fill', 'textarea[name=''Description'']', N'Phát triển hệ thống Web .NET Core và tích hợp AI.', N'Nhập mô tả công việc'),
('Jobs E2E', 26, 'Fill', 'textarea[name=''Requirements'']', N'Thành thạo C#, ASP.NET Core, SQL Server.', N'Nhập yêu cầu ứng viên'),
('Jobs E2E', 27, 'Click', 'form button[type=''submit'']', '', N'Gửi biểu mẫu Đăng tin'),
('Jobs E2E', 28, 'AssertUrl', NULL, '**/Jobs/Manage*', N'Chuyển hướng về Quản lý tin tuyển dụng'),
('Jobs E2E', 29, 'AssertText', 'body', N'Vị trí tuyển dụng E2E Test', N'Xác nhận tin mới xuất hiện trên danh sách'),
('Jobs E2E', 30, 'PostLogout', NULL, '/Account/Logout', N'Đăng xuất tài khoản HR an toàn');
GO

-- 3. KỊCH BẢN: Auth Validation E2E
INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Auth Validation E2E', 1, 'Navigate', NULL, '/Account/Login', N'Mở trang Đăng nhập'),
('Auth Validation E2E', 2, 'Click', '.register-btn', '500', N'Chuyển sang tab Đăng ký'),
('Auth Validation E2E', 3, 'Fill', 'input[name=''Register.FullName'']', 'E2E Validation User', N'Nhập họ tên hợp lệ'),
('Auth Validation E2E', 4, 'Fill', 'input[name=''Register.Email'']', 'test_e2e_fixture_user@smartcv.vn', N'Nhập email đã tồn tại để kiểm tra chặn trùng'),
('Auth Validation E2E', 5, 'Fill', 'input[name=''Register.Password'']', 'Password123!', N'Nhập mật khẩu hợp lệ'),
('Auth Validation E2E', 6, 'Fill', 'input[name=''Register.ConfirmPassword'']', 'Password123!', N'Nhập xác nhận mật khẩu'),
('Auth Validation E2E', 7, 'Click', '.form-box.register button[type=''submit'']', '', N'Gửi form đăng ký trùng email'),
('Auth Validation E2E', 8, 'AssertText', '.form-box.register .auth-error-alert', N'Email này đã được đăng ký', N'Xác nhận thông báo chặn trùng email'),
('Auth Validation E2E', 9, 'Navigate', NULL, '/Account/Login', N'Quay lại tab Đăng nhập'),
('Auth Validation E2E', 10, 'Fill', 'input[name=''Login.Email'']', 'test_e2e_fixture_user@smartcv.vn', N'Nhập email đúng'),
('Auth Validation E2E', 11, 'Fill', 'input[name=''Login.Password'']', 'WrongPass123!', N'Nhập sai mật khẩu'),
('Auth Validation E2E', 12, 'Click', '.form-box.login button[type=''submit'']', '', N'Gửi form đăng nhập sai mật khẩu'),
('Auth Validation E2E', 13, 'AssertText', '.form-box.login .auth-error-alert', N'không chính xác', N'Xác nhận cảnh báo sai thông tin đăng nhập');
GO

-- 4. KỊCH BẢN: Jobs Validation E2E
INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Jobs Validation E2E', 1, 'Navigate', NULL, '/Account/Login', N'Mở trang Đăng nhập'),
('Jobs Validation E2E', 2, 'Fill', 'input[name=''Login.Email'']', 'test_e2e_fixture_hr@smartcv.vn', N'Nhập email HR kiểm thử'),
('Jobs Validation E2E', 3, 'Fill', 'input[name=''Login.Password'']', 'Password123!', N'Nhập mật khẩu HR'),
('Jobs Validation E2E', 4, 'Click', '.form-box.login button[type=''submit'']', '', N'Đăng nhập HR'),
('Jobs Validation E2E', 5, 'AssertUrl', NULL, '/', N'Về Trang chủ'),
('Jobs Validation E2E', 6, 'Navigate', NULL, '/Jobs/Create', N'Mở trang Đăng tin tuyển dụng'),
('Jobs Validation E2E', 7, 'Click', 'form button[type=''submit'']', '', N'Gửi form trống để kiểm tra ràng buộc'),
('Jobs Validation E2E', 8, 'AssertText', 'span[data-valmsg-for=''Title'']', N'Tiêu đề là bắt buộc', N'Xác nhận báo lỗi thiếu Tiêu đề'),
('Jobs Validation E2E', 9, 'Fill', 'input[name=''Title'']', 'Validation Job Test', N'Nhập tiêu đề hợp lệ'),
('Jobs Validation E2E', 10, 'Fill', 'textarea[name=''Description'']', N'Mô tả kiểm thử validation.', N'Nhập mô tả'),
('Jobs Validation E2E', 11, 'Fill', 'textarea[name=''Requirements'']', N'Yêu cầu kiểm thử validation.', N'Nhập yêu cầu'),
('Jobs Validation E2E', 12, 'Fill', 'input[name=''Location'']', N'Hà Nội', N'Điền địa điểm'),
('Jobs Validation E2E', 13, 'Fill', 'input[name=''Deadline'']', '2020-01-01', N'Nhập hạn nộp trong quá khứ'),
('Jobs Validation E2E', 14, 'Click', 'form button[type=''submit'']', '', N'Gửi form với hạn nộp quá khứ'),
('Jobs Validation E2E', 15, 'AssertText', 'span[data-valmsg-for=''Deadline'']', N'lớn hơn', N'Xác nhận chặn hạn nộp trong quá khứ'),
('Jobs Validation E2E', 16, 'PostLogout', NULL, '/Account/Logout', N'Đăng xuất HR');
GO

-- 5. KỊCH BẢN: Canvas CV E2E (Mới)
INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Canvas CV E2E', 1, 'Navigate', NULL, '/Account/Login', N'Mở trang Đăng nhập'),
('Canvas CV E2E', 2, 'Fill', 'input[name=''Login.Email'']', 'test_e2e_fixture_user@smartcv.vn', N'Nhập email ứng viên kiểm thử'),
('Canvas CV E2E', 3, 'Fill', 'input[name=''Login.Password'']', 'Password123!', N'Nhập mật khẩu ứng viên'),
('Canvas CV E2E', 4, 'Click', '.form-box.login button[type=''submit'']', '', N'Đăng nhập ứng viên'),
('Canvas CV E2E', 5, 'AssertUrl', NULL, '/', N'Về Trang chủ'),
('Canvas CV E2E', 6, 'Navigate', NULL, '/Resume/CanvasTemplates', N'Mở Kho mẫu CV thiết kế tự do (Live A4)'),
('Canvas CV E2E', 7, 'AssertText', 'body', N'Kho Mẫu CV', N'Xác nhận danh sách mẫu CV trực tuyến hiển thị'),
('Canvas CV E2E', 8, 'EvalClick', 'form[action*=''CreateCanvas''] button[type=''submit'']', '', N'Chọn mẫu CV đầu tiên để khởi tạo bản thiết kế'),
('Canvas CV E2E', 9, 'AssertUrl', NULL, '**/Resume/Studio*', N'Chuyển vào không gian thiết kế CV Canvas Studio'),
('Canvas CV E2E', 10, 'AssertText', 'body', N'Xuất PDF', N'Xác nhận thanh công cụ Canvas Studio & khung A4 sẵn sàng'),
('Canvas CV E2E', 11, 'PostLogout', NULL, '/Account/Logout', N'Đăng xuất ứng viên');
GO

-- 6. KỊCH BẢN: Interview Practice E2E (Mới)
INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Interview Practice E2E', 1, 'Navigate', NULL, '/Account/Login', N'Mở trang Đăng nhập'),
('Interview Practice E2E', 2, 'Fill', 'input[name=''Login.Email'']', 'test_e2e_fixture_user@smartcv.vn', N'Nhập email ứng viên kiểm thử'),
('Interview Practice E2E', 3, 'Fill', 'input[name=''Login.Password'']', 'Password123!', N'Nhập mật khẩu ứng viên'),
('Interview Practice E2E', 4, 'Click', '.form-box.login button[type=''submit'']', '', N'Đăng nhập ứng viên'),
('Interview Practice E2E', 5, 'AssertUrl', NULL, '/', N'Về Trang chủ'),
('Interview Practice E2E', 6, 'Navigate', NULL, '/Interview/Practice', N'Mở trung tâm Luyện phỏng vấn AI'),
('Interview Practice E2E', 7, 'AssertText', 'body', N'Luyện phỏng vấn AI', N'Xác nhận giao diện Luyện phỏng vấn thích ứng 3 cấp'),
('Interview Practice E2E', 8, 'EvalClick', '#btnTodayQuickDrill', '', N'Bấm khởi tạo nhanh bài ôn 5 câu từ Ngân hàng Đề IT'),
('Interview Practice E2E', 9, 'AssertUrl', NULL, '**/Interview/PracticeQuiz*', N'Chuyển vào phòng thi Trắc nghiệm IT'),
('Interview Practice E2E', 10, 'AssertText', 'body', N'Nộp bài', N'Xác nhận đề trắc nghiệm và bảng câu hỏi tải thành công'),
('Interview Practice E2E', 11, 'PostLogout', NULL, '/Account/Logout', N'Đăng xuất ứng viên');
GO

PRINT N'Hoàn tất nạp dữ liệu Seed 6 kịch bản TestSteps thành công!';
GO
