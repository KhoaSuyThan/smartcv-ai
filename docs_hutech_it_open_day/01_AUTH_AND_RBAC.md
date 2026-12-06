# 01. Luồng Xác thực & Phân quyền 4 Vai trò

> **Tệp mã nguồn tham chiếu:** `controllers/SiteController.php`, `models/User.php`, `models/LoginForm.php`, `models/SignupForm.php`, `commands/RbacController.php`, `services/impl/OjService.php`, `components/RateLimitTrait.php`, `modules/*/controllers/Base*Controller.php`.

---

## 1. Luồng Đăng nhập (`GET/POST /dang-nhap` → `site/login`)

### 1.1. Cơ chế bảo mật & giới hạn tần suất
- **Rate Limiting (chống brute-force):**
  - Theo IP: tối đa **12 lượt / 15 phút** (`site_login`).
  - Theo từng username: tối đa **8 lượt / 15 phút** (`site_login_user_<username>`).
  - Vượt ngưỡng → ghi `AuditLog` (`login_rate_limited`) và trả cảnh báo.
- **Kích hoạt Google reCAPTCHA động:**
  - Hệ thống đếm số lần sai theo khóa `login_attempts:sha1(username|ip)` trong `FileCache` (TTL 30 phút).
  - Nếu sai **>= 5 lần** (và `GoogleRecaptchaValidator::isEnabled()` là `true`) → bắt buộc xác thực Google reCAPTCHA.
  - Đăng nhập thành công → xóa bộ đếm sai.
- **Xác thực tài khoản:** Cho phép đăng nhập bằng **Username (MSSV / mã tài khoản) hoặc Email**, chỉ chấp nhận `status = 10` (`STATUS_ACTIVE`). Nếu tích "Ghi nhớ đăng nhập" (`rememberMe`), cookie kéo dài **30 ngày**.
- **Ghi nhận AuditLog:** Lưu toàn bộ sự kiện `login_success`, `login_failed`, `login_rate_limited` (đã loại bỏ mật khẩu khỏi payload).

### 1.2. Điều hướng sau đăng nhập theo vai trò

```mermaid
flowchart TD
    Start["POST /dang-nhap (Username/Email + Password)"] --> RL{"Kiểm tra Rate Limit"}
    RL -- "Vượt ngưỡng" --> Warn["Ghi AuditLog + Cảnh báo"]
    RL -- "Hợp lệ" --> Cap{"Sai >= 5 lần?"}
    Cap -- "Có" --> CheckCap["Bắt buộc Google reCAPTCHA"]
    Cap -- "Không" --> Auth["Kiểm tra mật khẩu (User ACTIVE)"]
    CheckCap --> Auth
    Auth -- "Sai" --> Fail["Tăng đếm sai + Ghi AuditLog<br/>Nếu username chưa tồn tại: Gợi ý Đăng ký"]
    Auth -- "Đúng" --> Role{"Kiểm tra User.role"}
    Role -- "admin" --> RAdmin["/admin/dashboard"]
    Role -- "company" --> REnt["/enterprise/dashboard"]
    Role -- "teacher" --> RTeach["/teacher/dashboard"]
    Role -- "student" --> RStu["goBack() / Trang chủ (/)"]
```

---

## 2. Luồng Đăng ký Sinh viên & Tra cứu MSSV từ OJ (`GET/POST /dang-ky` → `site/signup`)

Hệ thống **chỉ cho phép tự đăng ký vai trò Sinh viên (`student`)**. Tài khoản Admin, Doanh nghiệp và Giảng viên do Admin cấp.

### 2.1. Tra cứu nhanh MSSV (`GET /site/check-mssv?mssv=...&context=signup`)
- **Rate Limit:** tối đa **40 lần / 5 phút** (`check_mssv`).
- **Bước 1:** Kiểm tra MSSV đã có tài khoản trong bảng `user` chưa → nếu có, trả `account_exists = true` kèm link `/dang-nhap?username=<mssv>`.
- **Bước 2:** Nếu `OJ_LOOKUP_ENABLED = true`, gọi `OjService::findStudentByMssv($mssv)` truy vấn DB phụ `onlinejudge` (bảng `user`, `user_profile`, `student_class_user`, `student_class`).
- **Bước 3 (Bảo vệ PII):**
  - Che (mask) email và SĐT qua `MaskHelper` trước khi trả về trình duyệt (ví dụ `ab***@gmail.com`, `090****123`).
  - Đóng gói dữ liệu thật `{email, phone, oj_user_id, ts}` và mã hóa bằng **AES-256-CBC + HMAC** (`Yii::$app->security->encryptByKey` dùng `cookieValidationKey`, hết hạn sau **30 phút**).
  - Với context `signup`, lưu `oj_user_id` và `oj_data_token` trực tiếp vào **Session** (`oj_signup_<mssv>`) và **không trả ra client**.

### 2.2. Xử lý tạo tài khoản (`SignupForm::signup`)
- **Rate Limit:** tối đa **8 lần / 30 phút** (`site_signup`).
- **Khôi phục dữ liệu che:** Khi sinh viên submit form mà giữ nguyên giá trị email/SĐT đang bị che (masked), backend giải mã token từ Session để so khớp và khôi phục lại email/SĐT thật trước khi validate.
- **Chuẩn hóa dữ liệu:** Chuẩn hóa SĐT (`+84`/`84` → `0...`); nếu chọn Ngành là `"Khác"` thì bắt buộc nhập `major_other`.
- **Validate & Lưu:** Kiểm tra trùng `username` (MSSV), `email`, độ dài mật khẩu `>= 6`, Google reCAPTCHA → tạo bản ghi `User` với `role = 'student'`, `status = 10` → ghi `AuditLog` (`signup_success`) → tự động đăng nhập và chuyển về trang chủ.

---

## 3. Luồng Quên mật khẩu & Đặt lại mật khẩu

| Route | Action | Luồng xử lý |
| :--- | :--- | :--- |
| `GET /site/lookup-email?username=...` | `actionLookupEmail` | Gợi ý email đã che (`maskedEmail`) từ MSSV để sinh viên nhớ email đã đăng ký (Rate Limit: 10 lần/phút). |
| `GET/POST /quen-mat-khau` | `actionRequestPasswordReset` | Rate Limit: **6 lần / 15 phút**. Tạo `password_reset_token` (`randomString_timestamp`, hiệu lực mặc định 3600s) và gửi link đặt lại mật khẩu qua email. |
| `GET/POST /dat-lai-mat-khau?token=...` | `actionResetPassword` | Kiểm tra token hợp lệ & còn hạn → lưu `password_hash` mới → xóa `password_reset_token`. |
| `POST /site/logout` | `actionLogout` | Bắt buộc method `POST`, hủy session và chuyển về trang chủ. |

---

## 4. Cơ chế Phân quyền & Ma trận 4 Vai trò

Hệ thống sử dụng kết hợp **2 lớp phân quyền**:
1. **Cột `user.role` + Yii2 `AccessControl` (lớp kiểm soát chính trên thực tế):** Các `BaseAdminController`, `BaseEnterpriseController`, `BaseTeacherController`, `CompanyController`, `CandidateController`, `NotificationController` kiểm tra trực tiếp `Yii::$app->user->identity->role` (và `isAdmin`).
2. **Yii2 RBAC `DbManager` (`commands/RbacController.php`):** Khởi tạo 3 quyền (`manageSystem`, `manageCompany`, `applyJob`) và kế thừa vai trò `admin > company / student` trong 4 bảng `auth_*`. *(Lưu ý: Vai trò `teacher` chủ yếu được kiểm soát trực tiếp qua cột `user.role = 'teacher'` trong `BaseTeacherController`).*

### 4.1. Định nghĩa trạng thái tài khoản (`User`)
- `STATUS_ACTIVE = 10`: Hoạt động bình thường.
- `STATUS_INACTIVE = 9`: Tạm khóa (không thể đăng nhập).
- `STATUS_DELETED = 0`: Xóa mềm (nếu Admin xóa lần 2 trên tài khoản đã xóa mềm thì sẽ xóa vĩnh viễn khỏi DB).

### 4.2. Ma trận quyền truy cập 4 vai trò + Khách

| Chức năng / Phân hệ | Khách (`?`) | Sinh viên (`student`) | Doanh nghiệp (`company`) | Giảng viên (`teacher`) | Quản trị viên (`admin`) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Trang chủ, Tin tức, Video, Danh sách DN & Job | Xem | Xem | Xem | Xem | Xem |
| Đăng ký sự kiện & tra cứu lịch sử sự kiện | Có (nhập MSSV) | Có (tự điền hồ sơ) | Xem | Xem | Quản trị toàn bộ |
| Hủy / Sửa câu hỏi sự kiện, Xem `meeting_link` | Không | Có | Không | Không | Quản trị toàn bộ |
| Hồ sơ cá nhân, Quản lý CV PDF (tối đa 3 CV) | Không | Quản lý (CRUD) | Xem CV SV (read-only) | Xem CV **chỉ SV mình HD** | Xem mọi CV SV |
| Ứng tuyển & Hủy ứng tuyển việc làm | Không | Có | Không | Không | Xem thống kê |
| Đăng ký học bổng | Xem thông tin | Có (đính kèm CV) | Không | Không | Duyệt & Xuất Excel |
| Nhận Thông báo popup (`/notification/*`) | Không | Có | Không | Không | Tạo/Bật-tắt/Sửa/Xóa |
| Gửi Phản hồi (`/phan-hoi`) | Không | Có | Có | Có | Xem & Trả lời qua Email |
| Portal Doanh nghiệp (`/enterprise/*`) | Không | Không | **Toàn quyền DN mình** | Không | Không (dùng `/admin/*`) |
| Portal Giảng viên (`/teacher/*`) | Không | Không | Không | **Toàn quyền SV mình HD** | Quản lý phân công tại `/admin/user/teachers` |
| Portal Quản trị (`/admin/*`) | Không | Không | Không | Không | **Toàn quyền hệ thống** |

### 4.3. Điều hướng trang Hồ sơ chung (`GET /site/profile`)
Khi người dùng truy cập `/site/profile`, hệ thống tự điều hướng theo vai trò:
- `student` → `candidate/profile` (`/ho-so-ca-nhan`)
- `teacher` → `/teacher/dashboard`
- `company` → `/enterprise/dashboard`
- `admin` → `admin/scholarship`
