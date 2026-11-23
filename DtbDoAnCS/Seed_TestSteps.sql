USE DoAnWebCS;
GO

-- ============================================================================
-- SCRIPT SEED DỮ LIỆU: CÁC KỊCH BẢN KIỂM THỬ PLAYWRIGHT E2E (TestSteps)
-- Ngày tạo: 2026-11-21
-- ============================================================================

-- 1. KỊCH BẢN: Auth E2E (Đăng ký, xác thực OTP, Đăng nhập, Đăng xuất ứng viên)
DELETE FROM TestSteps WHERE ScenarioName = 'Auth E2E';
GO

INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Auth E2E', 1, 'Navigate', '', '/Account/Login', N'Vào trang Login'),
('Auth E2E', 2, 'Click', '.register-btn', '1000', N'Chuyển sang Tab Register (chờ 1s)'),
('Auth E2E', 3, 'Fill', 'input[name=''Register.FullName'']', 'E2E Candidate', N'Nhập họ tên ứng viên'),
('Auth E2E', 4, 'Fill', 'input[name=''Register.Email'']', 'test_e2e_candidate@smartcv.vn', N'Nhập email ứng viên'),
('Auth E2E', 5, 'Fill', 'input[name=''Register.Password'']', 'Password123!', N'Nhập mật khẩu'),
('Auth E2E', 6, 'Fill', 'input[name=''Register.ConfirmPassword'']', 'Password123!', N'Nhập xác nhận mật khẩu'),
('Auth E2E', 7, 'Click', '.form-box.register button[type=''submit'']', '', N'Nhấp Đăng ký'),
('Auth E2E', 8, 'AssertUrl', '', '**/Account/VerifyRegisterOTP', N'Kiểm tra chuyển sang trang OTP'),
('Auth E2E', 9, 'Fill', '.otp-input', '123456', N'Điền mã OTP bypass 123456'),
('Auth E2E', 10, 'Click', 'form button[type=''submit'']', '', N'Xác thực OTP'),
('Auth E2E', 11, 'AssertUrl', '', '**/Account/Login', N'Kiểm tra chuyển về trang Đăng nhập'),
('Auth E2E', 12, 'Fill', 'input[name=''Login.Email'']', 'test_e2e_candidate@smartcv.vn', N'Nhập email đăng nhập'),
('Auth E2E', 13, 'Fill', 'input[name=''Login.Password'']', 'Password123!', N'Nhập mật khẩu đăng nhập'),
('Auth E2E', 14, 'Click', '.form-box.login button[type=''submit'']', '', N'Nhấp nút Đăng nhập'),
('Auth E2E', 15, 'AssertUrl', '', '/', N'Xác nhận đăng nhập thành công và về Trang chủ'),
('Auth E2E', 16, 'Navigate', '', '/Account/Logout', N'Đăng xuất tài khoản'),
('Auth E2E', 17, 'AssertUrl', '', '/', N'Kiểm tra đăng xuất hoàn tất');
GO

-- 2. KỊCH BẢN: Jobs E2E (Đăng ký Recruiter, Đăng tin tuyển dụng, Sửa tin, Xóa tin)
DELETE FROM TestSteps WHERE ScenarioName = 'Jobs E2E';
GO

INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Jobs E2E', 1, 'Navigate', '', '/Account/Login', N'Vào trang Login'),
('Jobs E2E', 2, 'Click', '.register-btn', '1000', N'Chuyển sang Tab Register (chờ 1s)'),
('Jobs E2E', 3, 'Fill', 'input[name=''Register.FullName'']', 'E2E Recruiter User', N'Nhập họ tên nhà tuyển dụng'),
('Jobs E2E', 4, 'Fill', 'input[name=''Register.Email'']', 'test_e2e_recruiter@smartcv.vn', N'Nhập email nhà tuyển dụng'),
('Jobs E2E', 5, 'Fill', 'input[name=''Register.Password'']', 'Password123!', N'Nhập mật khẩu'),
('Jobs E2E', 6, 'Fill', 'input[name=''Register.ConfirmPassword'']', 'Password123!', N'Nhập xác nhận mật khẩu'),
('Jobs E2E', 7, 'Select', '#roleSelect', 'Recruiter', N'Chọn vai trò Recruiter'),
('Jobs E2E', 8, 'Fill', 'input[name=''Register.CompanyName'']', 'E2E Test Company', N'Nhập tên công ty'),
('Jobs E2E', 9, 'Fill', 'input[name=''Register.TaxCode'']', '123456789', N'Nhập mã số thuế'),
('Jobs E2E', 10, 'Click', '.form-box.register button[type=''submit'']', '', N'Nhấp nút Đăng ký'),
('Jobs E2E', 11, 'AssertUrl', '', '**/Account/VerifyRegisterOTP', N'Kiểm tra chuyển sang trang OTP'),
('Jobs E2E', 12, 'Fill', '.otp-input', '123456', N'Điền mã OTP bypass 123456'),
('Jobs E2E', 13, 'Click', 'form button[type=''submit'']', '', N'Xác thực OTP'),
('Jobs E2E', 14, 'AssertUrl', '', '**/Account/Login', N'Kiểm tra chuyển về trang Đăng nhập'),
('Jobs E2E', 15, 'Fill', 'input[name=''Login.Email'']', 'test_e2e_recruiter@smartcv.vn', N'Nhập email đăng nhập'),
('Jobs E2E', 16, 'Fill', 'input[name=''Login.Password'']', 'Password123!', N'Nhập mật khẩu đăng nhập'),
('Jobs E2E', 17, 'Click', '.form-box.login button[type=''submit'']', '', N'Nhấp nút Đăng nhập'),
('Jobs E2E', 18, 'AssertUrl', '', '/', N'Xác nhận đăng nhập thành công và về Trang chủ'),
('Jobs E2E', 19, 'Navigate', '', '/Jobs/Create', N'Vào trang Tạo tin tuyển dụng'),
('Jobs E2E', 20, 'Fill', 'input[name=''Title'']', 'Vị trí tuyển dụng E2E Test', N'Nhập tiêu đề tin tuyển dụng'),
('Jobs E2E', 21, 'Select', '#salaryType', N'Nhập liệu', N'Chọn loại lương Nhập liệu'),
('Jobs E2E', 22, 'Fill', '#customSalary', '15-20', N'Nhập mức lương tự chọn'),
('Jobs E2E', 23, 'Fill', 'input[name=''Deadline'']', 'TOMORROW', N'Nhập hạn nộp hồ sơ (ngày mai)'),
('Jobs E2E', 24, 'Fill', 'input[name=''Location'']', N'Hà Nội', N'Nhập địa điểm làm việc'),
('Jobs E2E', 25, 'Fill', 'textarea[name=''Description'']', N'Mô tả công việc kiểm thử tự động.', N'Nhập mô tả công việc'),
('Jobs E2E', 26, 'Fill', 'textarea[name=''Requirements'']', N'Yêu cầu ứng viên thành thạo Playwright.', N'Nhập yêu cầu công việc'),
('Jobs E2E', 27, 'Click', 'form button[type=''submit'']', '', N'Đăng tin tuyển dụng'),
('Jobs E2E', 28, 'AssertUrl', '', '**/Jobs/Manage', N'Kiểm tra chuyển hướng về trang Quản lý tin'),
('Jobs E2E', 29, 'AssertText', 'body', 'Vị trí tuyển dụng E2E Test', N'Xác nhận tin tuyển dụng hiển thị trên danh sách'),
('Jobs E2E', 30, 'Click', 'a[title=''Chỉnh sửa'']', '', N'Nhấn nút Chỉnh sửa tin'),
('Jobs E2E', 31, 'AssertUrl', '', '**/Jobs/Edit/*', N'Kiểm tra chuyển hướng về trang Sửa tin'),
('Jobs E2E', 32, 'Fill', 'input[name=''Title'']', 'Vị trí tuyển dụng E2E Test - Updated', N'Nhập tiêu đề mới đã chỉnh sửa'),
('Jobs E2E', 33, 'Click', 'form button[type=''submit'']', '', N'Cập nhật tin tuyển dụng'),
('Jobs E2E', 34, 'AssertUrl', '', '**/Jobs/Manage', N'Kiểm tra chuyển hướng về trang Quản lý tin sau khi cập nhật'),
('Jobs E2E', 35, 'AssertText', 'body', 'Vị trí tuyển dụng E2E Test - Updated', N'Xác nhận tin đã được cập nhật tiêu đề mới'),
('Jobs E2E', 36, 'Click', 'button[title=''Xóa'']', 'ACCEPT_DIALOG', N'Nhấn nút Xóa tin (chấp nhận dialog)'),
('Jobs E2E', 37, 'AssertTextNot', 'body', 'Vị trí tuyển dụng E2E Test - Updated', N'Xác nhận tin tuyển dụng đã bị biến mất'),
('Jobs E2E', 38, 'Navigate', '', '/Account/Logout', N'Đăng xuất tài khoản Recruiter');
GO

-- 3. KỊCH BẢN: Auth Validation E2E (Kiểm thử báo lỗi form và validate Auth)
DELETE FROM TestSteps WHERE ScenarioName = 'Auth Validation E2E';
GO

INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Auth Validation E2E', 1, 'Navigate', '', '/Account/Login', N'Vào trang Login'),
('Auth Validation E2E', 2, 'Click', '.register-btn', '500', N'Chuyển sang Tab Register (chờ 0.5s)'),
('Auth Validation E2E', 3, 'Fill', 'input[name=''Register.FullName'']', 'E2E Validation User', N'Nhập họ tên hợp lệ'),
('Auth Validation E2E', 4, 'Fill', 'input[name=''Register.Email'']', 'existed_user_validation@smartcv.vn', N'Nhập email đã tồn tại để trigger lỗi server'),
('Auth Validation E2E', 5, 'Fill', 'input[name=''Register.Password'']', 'Password123!', N'Nhập mật khẩu hợp lệ'),
('Auth Validation E2E', 6, 'Fill', 'input[name=''Register.ConfirmPassword'']', 'Password123!', N'Nhập xác nhận mật khẩu khớp'),
('Auth Validation E2E', 7, 'Click', '.form-box.register button[type=''submit'']', '', N'Nhấp Đăng ký để trigger trùng email'),
('Auth Validation E2E', 8, 'AssertText', '.form-box.register .auth-error-alert', N'Email này đã được đăng ký', N'Kiểm tra thông báo lỗi trùng email từ máy chủ'),
('Auth Validation E2E', 9, 'Navigate', '', '/Account/Login', N'Làm mới quay về trang Đăng nhập'),
('Auth Validation E2E', 10, 'Fill', 'input[name=''Login.Email'']', 'existed_user_validation@smartcv.vn', N'Nhập email đúng'),
('Auth Validation E2E', 11, 'Fill', 'input[name=''Login.Password'']', 'WrongPass123!', N'Nhập sai mật khẩu'),
('Auth Validation E2E', 12, 'Click', '.form-box.login button[type=''submit'']', '', N'Nhấp nút Đăng nhập'),
('Auth Validation E2E', 13, 'AssertText', '.form-box.login .auth-error-alert', N'không chính xác', N'Kiểm tra thông báo đăng nhập sai mật khẩu');
GO

-- 4. KỊCH BẢN: Jobs Validation E2E (Kiểm thử báo lỗi form và validate Job Create)
DELETE FROM TestSteps WHERE ScenarioName = 'Jobs Validation E2E';
GO

INSERT INTO TestSteps (ScenarioName, StepOrder, ActionType, TargetSelector, Value, Description) VALUES
('Jobs Validation E2E', 1, 'Navigate', '', '/Account/Login', N'Vào trang Login'),
('Jobs Validation E2E', 2, 'Fill', 'input[name=''Login.Email'']', 'existed_recruiter_validation@smartcv.vn', N'Nhập email nhà tuyển dụng'),
('Jobs Validation E2E', 3, 'Fill', 'input[name=''Login.Password'']', 'Password123!', N'Nhập mật khẩu'),
('Jobs Validation E2E', 4, 'Click', '.form-box.login button[type=''submit'']', '', N'Nhấp Đăng nhập'),
('Jobs Validation E2E', 5, 'AssertUrl', '', '/', N'Đợi chuyển hướng thành công về trang chủ'),
('Jobs Validation E2E', 6, 'Navigate', '', '/Jobs/Create', N'Đến trang Tạo tin tuyển dụng'),
('Jobs Validation E2E', 7, 'Click', 'form button[type=''submit'']', '', N'Nhấp đăng tin khi form trống'),
('Jobs Validation E2E', 8, 'AssertText', 'span[data-valmsg-for=''Title'']', N'Tiêu đề là bắt buộc', N'Kiểm tra thông báo lỗi trống Tiêu đề'),
('Jobs Validation E2E', 9, 'Fill', 'input[name=''Title'']', 'Validation Job Test', N'Nhập tiêu đề hợp lệ'),
('Jobs Validation E2E', 10, 'Fill', 'textarea[name=''Description'']', N'Mô tả công việc validation.', N'Nhập mô tả công việc'),
('Jobs Validation E2E', 11, 'Fill', 'textarea[name=''Requirements'']', N'Yêu cầu ứng viên validation.', N'Nhập yêu cầu công việc'),
('Jobs Validation E2E', 12, 'Fill', 'input[name=''Location'']', N'Hà Nội', N'Nhập địa điểm validation'),
('Jobs Validation E2E', 13, 'Fill', 'input[name=''Deadline'']', '2000-01-01', N'Nhập hạn nộp hồ sơ trong quá khứ'),
('Jobs Validation E2E', 14, 'Click', 'form button[type=''submit'']', '', N'Nhấp Đăng tin lỗi hạn nộp'),
('Jobs Validation E2E', 15, 'AssertText', 'span[data-valmsg-for=''Deadline'']', N'phải lớn hơn ngày hiện tại', N'Kiểm tra thông báo ngày hết hạn quá khứ');
GO

PRINT N'Hoàn tất nạp dữ liệu Seed TestSteps thành công!';
GO
