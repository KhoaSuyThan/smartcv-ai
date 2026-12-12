# 04. Luồng Quản trị viên (Admin) & Giám sát Hệ thống

> **Tệp mã nguồn tham chiếu:** `modules/admin/controllers/*.php` (14 controllers kế thừa `BaseAdminController`), `controllers/SettingController.php`, `controllers/NewsController.php`, `controllers/VideoController.php`, `components/OnlineTracker.php`, `components/AuditLogBehavior.php`.

---

## 1. Dashboard & Giám sát Real-time (`GET /admin/dashboard`)

- **Chỉ số tổng quan:** Tổng số doanh nghiệp, tổng sự kiện, số sự kiện đang mở đăng ký, tổng lượt đăng ký sự kiện, tổng hồ sơ học bổng, tổng tài khoản đang hoạt động, phân bố tài khoản theo 4 vai trò (`Admin / Sinh viên / Giảng viên / Doanh nghiệp`).
- **Biểu đồ & Top thống kê:** Top 6 sự kiện nhiều người đăng ký nhất; Top 8 vị trí tuyển dụng và Top 8 doanh nghiệp có nhiều lượt ứng tuyển nhất (tách rõ lượt có đính kèm CV).
- **Giám sát dung lượng lưu trữ (`getStorageStats`):** Tính tổng dung lượng thư mục CV (`web/uploads/cv`) và dung lượng ổ đĩa máy chủ (cảnh báo khi đã dùng `>= 70%`).
- **Theo dõi người dùng Online Real-time (`OnlineTracker` + `UserOnline`):**
  - `OnlineTracker` được đăng ký ở `bootstrap` của ứng dụng Web (`config/web.php`), ghi nhận `session_id`, `user_id`, `last_activity`, `ip_address`, `user_agent` vào bảng `user_online`.
  - **Tối ưu ghi DB:** Dùng `FileCache` chỉ cập nhật DB tối đa **1 lần mỗi 30 giây / session**. Tự dọn session hết hạn ngẫu nhiên (`gcProbability = 5%`, `timeout = 600s` = 10 phút).
  - **2 AJAX endpoints cho Dashboard:**
    - `GET /admin/dashboard/online-stats`: Đếm tổng online = `loggedIn` (đếm `DISTINCT user_id`) + `guests` (đếm theo session).
    - `GET /admin/dashboard/online-details?role=...&q=...`: Trả danh sách chi tiết user đang online (tên, vai trò, lớp, GVHD của SV, IP, thời gian hoạt động gần nhất).

---

## 2. Thống kê Ứng tuyển & Quản lý CV toàn hệ thống

- **Thống kê ứng tuyển (`GET /admin/application-stats`):**
  - Lọc theo khoảng ngày (`from_date`, `to_date`), từ khóa và 2 tab góc nhìn: theo **Vị trí (`job`)** hoặc theo **Doanh nghiệp (`company`)**.
  - Hiển thị tổng lượt ứng tuyển, số sinh viên duy nhất và số lượt có đính kèm CV.
- **Quản lý CV toàn hệ thống (`GET /admin/cv`):**
  - Xem toàn bộ CV PDF của sinh viên đang hoạt động; lọc theo từ khóa (MSSV/Tên/Email/Tên CV), Lớp, Ngành; sắp xếp theo tên CV, MSSV hoặc thời gian cập nhật.
- **Danh sách ứng tuyển gốc (`GET /doanh-nghiep` → `candidate/index`, chỉ Admin):** Lọc chéo Doanh nghiệp × Đầu việc kèm thống kê theo bộ lọc.

---

## 3. Quản lý Người dùng & Phân công Giảng viên hướng dẫn (`modules/admin/controllers/UserController`)

### 3.1. CRUD Tài khoản (`/admin/user`, `create`, `view`, `update`, `delete`)
- Tìm kiếm/lọc qua `UserSearch`, hỗ trợ mở modal AJAX để tạo/xem/sửa.
- **Chính sách xóa 2 cấp (`actionDelete`):**
  - Chặn Admin tự xóa chính mình.
  - Lần xóa thứ 1: chuyển `status = STATUS_DELETED (0)` (xóa mềm).
  - Lần xóa thứ 2 (nếu đã ở trạng thái `STATUS_DELETED`): xóa vĩnh viễn khỏi bảng `user`.

### 3.2. Quản lý & Tạo nhanh Giảng viên (`/admin/teacher-supervision` → `admin/user/teachers`)
- Lọc giảng viên theo từ khóa, trạng thái và tình trạng phân công (`has` / `none`), hiển thị số lượng SV phụ trách (`supervised_count`).
- **Tạo nhanh hàng loạt tài khoản Giảng viên (2 bước Preview → Confirm):**
  - Nhập nhiều dòng theo cú pháp: `Tên đăng nhập_Họ tên_Email_Mật khẩu`.
  - Validate đồng loạt trùng trong danh sách và trùng trong DB → xem trước (`preview`) → xác nhận lưu trong 1 Transaction DB.

### 3.3. Phân công Sinh viên cho Giảng viên (`manage-students`, `quick-add-students`, `remove-*`)
- **2 cách gán sinh viên (`TeacherStudentImportForm`):**
  1. Upload file danh sách (Excel/CSV) tại `/admin/user/manage-students?id=<teacher_id>`.
  2. Dán nhanh danh sách MSSV (`quick-add-students`) ngay tại trang danh sách giảng viên.
- **Ràng buộc nghiệp vụ:** 1 MSSV (`student_code`) là **UNIQUE** trong toàn bảng `teacher_student` — mỗi sinh viên chỉ thuộc duy nhất 1 giảng viên hướng dẫn.
- Hỗ trợ xóa lẻ 1 SV (`remove-student`), xóa toàn bộ SV của 1 GV (`remove-all-students`), hoặc xóa toàn bộ phân công của tất cả GV (`remove-all-supervisions`) để làm sạch dữ liệu cho mùa sự kiện mới.

---

## 4. Quản lý Doanh nghiệp, Đầu việc & Tài khoản Doanh nghiệp (`modules/admin/controllers/CompanyController` & `JobTitleController`)

```mermaid
flowchart LR
    Admin["Admin"] --> Co["CRUD Doanh nghiệp<br/>(Logo, STT, Link JD, Nhóm tài trợ)"]
    Admin --> JT["CRUD Đầu việc (JobTitle)<br/>+ Gán vào CompanyJob"]
    Admin --> Acc["Quản lý Tài khoản DN (role=company)<br/>Gắn user.company_id"]
    Acc --> Mail["Gửi Email truy cập hàng loạt<br/>(Link Reset Pass hoặc Mật khẩu tạm)<br/>+ Tracking số lần gửi"]
    Admin --> Perm["Phân quyền Hội thảo cho DN<br/>(Sync bảng event_company)"]
```

- **Quản lý Doanh nghiệp (`/admin/company`):**
  - Thêm/sửa/xóa mềm (`is_deleted = 1`), upload logo (`png/jpg/jpeg/gif <= 2MB`), cập nhật nhanh `show_index` và `job_description_link` (`quick-update`).
  - Tự động đồng bộ tên công ty vào nhóm Nhà tài trợ trong `setting` khi tạo hoặc đổi tên doanh nghiệp.
  - **Ràng buộc xóa an toàn (`actionDelete`):** Chặn xóa doanh nghiệp nếu đang có đầu việc gán trong `company_job` HOẶC còn tài khoản doanh nghiệp đang liên kết.
- **Quản lý Đầu việc (`/admin/job-title` & `/admin/company-job?id=...`):**
  - Quản lý danh mục chức danh chung (`job_title`), sau đó gán/gỡ từng chức danh vào từng doanh nghiệp (AJAX) trong bảng `company_job`, đồng thời cập nhật `job_description_link` của doanh nghiệp.
- **Quản lý Tài khoản Doanh nghiệp (`/admin/company-accounts`):**
  - Tạo/cập nhật tài khoản `role = company` gắn với `company_id`, thống kê số doanh nghiệp chưa có tài khoản (`missingCompanyCount`).
  - **Gửi email cấp quyền truy cập (`POST /admin/send-company-account-email`):**
    - Hỗ trợ gửi lẻ hoặc gửi hàng loạt theo checkbox `account_ids[]`.
    - 2 chế độ: gửi **link đặt lại mật khẩu** (`password_reset_token`) hoặc **tạo mật khẩu tạm ngẫu nhiên** (`reset_random_password = 1`).
    - **Chống gửi nhầm & theo dõi lịch sử:** Lưu `enterprise_access_email_sent_at`, `enterprise_access_email_sent_by`, `enterprise_access_email_send_count` trên bảng `user`; yêu cầu xác nhận (`confirm_resend = 1`) nếu gửi lại cho tài khoản đã từng nhận email.
- **Phân quyền Hội thảo cho Doanh nghiệp (`/admin/company-permission`):** Gán danh sách `event_ids[]` cho từng doanh nghiệp vào bảng `event_company`.

---

## 5. Quản lý Sự kiện, Học bổng & Các phân hệ nội dung khác

### 5.1. Quản lý Sự kiện / Hội thảo (`modules/admin/controllers/EventController`)
- CRUD sự kiện kèm đồng bộ doanh nghiệp phụ trách (`event_company`).
- **Sắp xếp thứ tự hiển thị (`POST /admin/update-event-order`):** Bọc trong Transaction DB để đánh lại `display_order` liên tục `1..N`.
- **Bật/tắt cổng đăng ký (`POST /admin/toggle-event-registration`):** Cập nhật nhanh `is_active_registration` (`0/1`) qua AJAX.
- **Danh sách tham gia & Xuất Excel (`participants`, `export-participants`):** Đọc JSON `student_event.registrations`, lọc theo lớp/ngành/câu hỏi/kỳ vọng/CV, xuất Excel 11 cột.
- **Nhắc lịch sự kiện (`send-reminder`):** Tìm các sự kiện sắp diễn ra trong **48 giờ tới** để xử lý nhắc lịch sinh viên. *(Lưu ý kỹ thuật: Hiện tại `actionSendReminder()` mới chỉ đếm `$countEmails` qua quan hệ `$event->studentEvents` — vốn không còn khớp sau khi refactor `student_event` sang JSON — và chưa thực sự gọi `mailer->send()`).*

### 5.2. Quản lý & Duyệt Học bổng (`modules/admin/controllers/ScholarshipController`)
- Xem danh sách hồ sơ (`ScholarshipStudentSearch`), xem chi tiết modal AJAX (`detail`), xóa bản ghi (`delete`).
- **Duyệt trạng thái hồ sơ (`POST /admin/scholarship/update-status?id=...` - AJAX):** Chuyển giữa 3 trạng thái: `0` (*Đang xét duyệt*), `1` (*Đã được duyệt*), `2` (*Từ chối*).
- **Cấu hình động (`/admin/scholarship-settings`):** Bật/tắt cổng đăng ký (`allow_scholarship`), tùy chỉnh danh sách Loại học bổng (`scholarship_types`), Đối tượng xét tuyển (`scholarship_roles`) và Doanh nghiệp tài trợ học bổng (`scholarship_sponsor_company_ids`).
- **Xuất Excel (`/admin/export-scholarship`):** Xuất 13 cột thông tin hồ sơ, điểm rèn luyện, link CV và trạng thái duyệt.

### 5.3. Phản hồi, Thông báo, Nhà tài trợ, Tin tức, Video & Cài đặt
- **Phản hồi (`modules/admin/controllers/FeedbackController`):** Xem thống kê (`total / pending / replied`), xem chi tiết đính kèm ảnh, và **Trả lời phản hồi (`POST /admin/reply-feedback`)** → gửi email HTML/Text trực tiếp tới người dùng, sau đó cập nhật `admin_reply`, `status = REPLIED (1)`, `replied_at`, `replied_by`.
- **Thông báo (`modules/admin/controllers/NotificationController`):** Tạo, sửa, xóa và bật/tắt (`toggle`) thông báo gửi tới toàn bộ Sinh viên (`target_role = 'student'`).
- **Nhà tài trợ (`modules/admin/controllers/SponsorController`):** Chỉnh sửa cấu trúc JSON các hạng nhà tài trợ hiển thị trên trang chủ.
- **Tin tức, Video & Cấu hình chung (`NewsController`, `VideoController`, `SettingController`):** CRUD tin tức, video YouTube và các cặp khóa cấu hình `setting` (`text`, `editor`, `datetime`, `image`, `json`, `boolean`).

### 5.4. Nhật ký Hệ thống (`modules/admin/controllers/AuditLogController`)
- Mọi thao tác `insert / update / delete` trên các model gắn `AuditLogBehavior` (và các sự kiện đăng nhập/đăng ký trong `SiteController`) đều tự động ghi lại trong `audit_log` kèm `user_id`, `action`, `model`, `record_id`, `details` (JSON chênh lệch `from → to`), `ip_address`, `user_agent`.
- Hỗ trợ lọc theo từ khóa, username, hành động, đối tượng (model), IP, khoảng ngày (`date_from` – `date_to`).
- Hỗ trợ dọn nhật ký cũ quá **30 ngày** (`POST /admin/audit-log/purge-old`).
