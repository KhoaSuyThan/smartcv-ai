# 02. Luồng Sinh viên & Trang Công khai

> **Tệp mã nguồn tham chiếu:** `controllers/SiteController.php`, `controllers/CandidateController.php`, `controllers/CompanyController.php`, `controllers/EventController.php`, `controllers/ScholarshipController.php`, `controllers/FeedbackController.php`, `controllers/NotificationController.php`.

---

## 1. Trang chủ & Nội dung Công khai

- **Trang chủ (`GET /` → `site/index`):** Hiển thị thông tin sự kiện lấy động từ bảng `setting` (tên sự kiện, thời gian, địa điểm, video hero, giới thiệu, 6 chỉ số thống kê, link thông cáo báo chí), danh sách Nhà tài trợ (map logo từ bảng `company`), Sự kiện sắp diễn ra, tối đa 9 Tin tức nổi bật và 6 Video YouTube.
- **Tin tức (`GET /tin-tuc`, `/tin-tuc/<id>`):** Danh sách bài viết (kèm link ngoài) sắp xếp theo `display_order`.
- **Video (`video/index`):** Video nhúng YouTube theo `display_order`.
- **Doanh nghiệp (`GET /company/index`, `/company/detail?id=...`):** Hiển thị các công ty chưa xóa (`is_deleted = 0`), sắp xếp ưu tiên công ty có ít CV nộp trước (`total_cv_count ASC`) kết hợp `show_index DESC` để cân bằng lượng ứng tuyển giữa các doanh nghiệp.
- **Sitemap SEO (`GET /sitemap.xml`):** Tự động sinh XML sitemap.

---

## 2. Luồng Hồ sơ cá nhân & Tài khoản Sinh viên

### 2.1. Trang Hồ sơ tổng hợp (`GET /ho-so-ca-nhan` → `candidate/profile`)
Hiển thị bảng tổng quan cá nhân của sinh viên đang đăng nhập gồm 5 khối:
1. Thông tin cá nhân & **Giảng viên hướng dẫn** (tra cứu từ bảng `teacher_student` theo `student_code = username`).
2. **Lịch sử Học bổng:** Trạng thái hồ sơ hiện tại (*Đang xét duyệt / Đã duyệt / Từ chối*).
3. **Lịch sử Sự kiện:** Giải nén từ cột JSON `student_event.registrations` và sắp xếp mới nhất trước.
4. **Lịch sử Ứng tuyển:** Toàn bộ các vị trí đã nộp trong `student_job` (kèm tên doanh nghiệp, đầu việc, ngày nộp).
5. **Số lượng CV hiện có** (`StudentCv::countByUserId`).

### 2.2. Cập nhật Tài khoản (`GET/POST /candidate/account`)
- Cho phép cập nhật **Email** (kiểm tra định dạng & duy nhất trong bảng `user`) và **Số điện thoại** (chỉ giữ ký tự số, tự thêm `0` khi hiển thị nếu thiếu).
- Các thông tin định danh khác (MSSV, Họ tên, Lớp, Ngành) không cho sửa trực tiếp ở trang này.

---

## 3. Luồng Quản lý CV PDF (`GET/POST /quan-ly-cv` → `candidate/cv`)

### 3.1. Quy tắc nghiệp vụ & Bảo mật file CV
- **Giới hạn cấu hình động (bảng `setting`):**
  - Tối đa **3 CV / sinh viên** (`cv_max_count`, mặc định `3`).
  - Dung lượng tối đa **7 MB / file** (`cv_max_file_size_mb`, mặc định `7`).
- **Kiểm tra định dạng nghiêm ngặt (`StudentCv`):**
  - Chỉ nhận phần mở rộng `.pdf` và MIME `application/pdf` hoặc `application/x-pdf`.
  - **Kiểm tra Magic Bytes (`validatePdfSignature`):** Đọc 1024 byte đầu của file để xác nhận có chuỗi chữ ký `%PDF-`, chống đổi đuôi file giả mạo.
- **Lưu trữ file:** Hỗ trợ cả đường dẫn mới (`web/uploads/cv/<user_id>/...` qua `UploadHelper`) và đường dẫn private cũ (`runtime/private/cv/`), chặn path traversal (`..`).

### 3.2. Các thao tác trên CV
- **Tải lên mới (`POST /quan-ly-cv`):** Kiểm tra quota `< maxCv` → validate PDF → lưu file → lưu bảng `student_cv`.
- **Cập nhật đè file (`POST /candidate/update-cv?id=...`):** Bắt buộc chọn file PDF mới, ghi đè file mới và xóa file vật lý cũ. Vì `cv_id` giữ nguyên nên tất cả đơn ứng tuyển đang trỏ tới CV đó tự động nhận bản CV mới.
- **Xóa CV (`POST /candidate/delete-cv?id=...`):**
  - **Ràng buộc an toàn:** Nếu CV đang được sử dụng trong ít nhất 1 bản ghi `student_job`, hệ thống **CHẶN XÓA** và liệt kê các công việc đang dùng CV đó; yêu cầu sinh viên cập nhật đè file hoặc hủy ứng tuyển trước.
- **Xem việc làm dùng CV (`GET /candidate/cv-jobs?id=...`):** Trả JSON danh sách các lượt ứng tuyển gắn với CV.
- **Xem/Tải CV inline (`GET /candidate/download-cv?id=...`):**
  - Kiểm tra quyền truy cập (`canViewStudentCv`):
    - **Sinh viên:** Chỉ xem được CV của chính mình.
    - **Giảng viên:** Chỉ xem được CV của sinh viên nằm trong danh sách hướng dẫn (`teacher_student`).
    - **Doanh nghiệp & Admin:** Được xem CV của mọi sinh viên (`role = student`).
  - Trả file PDF dạng `inline` (mở trực tiếp trên trình duyệt).

---

## 4. Luồng Tìm việc, Ứng tuyển & Hủy ứng tuyển

```mermaid
sequenceDiagram
    actor SV as Sinh viên
    participant CC as CompanyController
    participant DB as MariaDB (student_cv / student_job)

    SV->>CC: GET /job (Lọc theo Doanh nghiệp, Đầu việc, Từ khóa - AJAX)
    CC->>DB: Truy vấn company_job (Ưu tiên DN ít CV hơn lên đầu)
    CC-->>SV: Danh sách vị trí + Trạng thái đã ứng tuyển

    SV->>CC: POST /company/apply (company_id, job_title_id, cv_id)
    CC->>CC: Kiểm tra role=student & Rate Limit (20 lần/15 phút)
    CC->>DB: Kiểm tra có >= 1 CV, cv_id thuộc SV, job hợp lệ, chưa ứng tuyển trùng
    alt Đạt điều kiện
        CC->>DB: INSERT student_job (user_id, company_id, job_title_id, cv_id)
        CC-->>SV: JSON {success: true, student_job_id, cv_name}
    else Không đạt
        CC-->>SV: JSON {success: false, message: lý do}
    end

    SV->>CC: POST /company/cancel-apply (company_id, job_title_id)
    CC->>DB: DELETE bản ghi student_job tương ứng
    CC-->>SV: JSON {success: true}
```

- **Trang Job Board (`GET /job` → `company/jobs`):** Lọc đa chọn theo `company_ids[]`, `job_title_ids[]` và từ khóa tên chức danh (`jt.title_name`). Hỗ trợ tải lại danh sách bằng AJAX (`_job_list`).
- **Ứng tuyển (`POST /company/apply`):**
  - Chỉ `ROLE_STUDENT` mới được phép; Rate Limit **20 lần / 15 phút**.
  - Bắt buộc sinh viên đã có **ít nhất 1 CV** trong hệ thống.
  - Không cho phép ứng tuyển trùng 1 cặp `(company_id, job_title_id)`.
- **Hủy ứng tuyển (`POST /company/cancel-apply`):** Xóa trực tiếp bản ghi `student_job`. *(Không có ràng buộc trạng thái vì hệ thống chưa có pipeline duyệt hồ sơ).*

---

## 5. Luồng Sự kiện / Hội thảo (`EventController`)

> **Đặc điểm thiết kế quan trọng:** Bảng `student_event` lưu **1 dòng duy nhất cho mỗi MSSV (`student_code` UNIQUE)**; tất cả các hội thảo mà sinh viên đó đăng ký được lưu thành mảng JSON trong cột `registrations`:
> `[{"event_id": 1, "questions": "...", "expectations": "...", "cv_link": "...", "registered_at": "YYYY-MM-DD HH:MM:SS"}]`

- **Xem danh sách (`GET /su-kien`):** Hiển thị sự kiện `is_show = 1, is_deleted = 0`. Nếu đã đăng nhập, sự kiện đã đăng ký được đẩy lên đầu danh sách.
- **Đăng ký sự kiện (`POST /event/register` - AJAX):**
  - Hỗ trợ **cả Khách (`?`) và Sinh viên đã đăng nhập (`@`)**, cho phép đăng ký nhiều hội thảo cùng lúc kèm `questions`, `expectations`, `cv_link`.
  - Với **Khách**, hỗ trợ tra cứu MSSV (`site/check-mssv?context=event` — ưu tiên bảng `student_event` cục bộ rồi mới fallback `db_oj`), giải mã token AES-256-CBC cho email/SĐT đang che; chặn lưu nếu chuỗi vẫn còn dấu `*`.
  - Chỉ chấp nhận sự kiện có `is_active_registration = 1` và bỏ qua sự kiện đã đăng ký trước đó.
  - Tự động gửi **Email xác nhận đăng ký** (HTML template `@app/mail/event_registration`, cấu hình anti-spam headers qua `EmailHelper`).
- **Tra cứu lịch sử đăng ký (`GET /event/check-registration?mssv=...`):**
  - Rate Limit: **30 lần / 5 phút / IP**.
  - **Bảo mật link họp online (`meeting_link`):** Chỉ trả về `meeting_link` khi **cả 2 điều kiện thỏa mãn**: người dùng **đã đăng nhập** VÀ sự kiện **đã đóng đăng ký** (`is_active_registration = 0`).
- **Hủy đăng ký (`POST /event/cancel`):** Yêu cầu đăng nhập; chỉ cho hủy khi hội thảo còn mở đăng ký (`is_active_registration = 1`).
- **Xem & Cập nhật câu hỏi/kỳ vọng (`POST /event/get-registration`, `/event/save-question`):** Yêu cầu đăng nhập, cập nhật trực tiếp phần tử tương ứng trong mảng JSON `registrations`.

---

## 6. Luồng Đăng ký Học bổng (`GET /hoc-bong`, `POST /hoc-bong/dang-ky`)

- **Cổng đóng/mở động:** Phụ thuộc cấu hình `setting.allow_scholarship == '1'`.
- **Trang thông tin (`scholarship/index`):** Hiển thị các doanh nghiệp tài trợ học bổng (`scholarship_sponsor_company_ids`), danh sách CV hiện có của sinh viên để chọn đính kèm (tự gắn link `candidate/download-cv?id=...`), và trạng thái hồ sơ nếu đã nộp.
- **Đăng ký (`POST /hoc-bong/dang-ky` - AJAX):**
  - Yêu cầu đăng nhập (`@`), Rate Limit **5 lần / 30 phút**.
  - Tự động khóa và lấy `student_code`, `student_name`, `student_class` từ tài khoản đang đăng nhập (tránh sửa trên client).
  - Sinh viên chọn loại học bổng (`scholarship_types`), các vai trò/đối tượng xét (`student_roles[]`), điểm rèn luyện (`0..100`), hoạt động phong trào, và CV đính kèm (kiểm tra đúng chủ sở hữu CV).
  - Lưu vào bảng `scholarship_student` với trạng thái mặc định `STATUS_PENDING (0)`.

---

## 7. Luồng Thông báo & Phản hồi

### 7.1. Thông báo từ BTC (`NotificationController`)
- Chỉ áp dụng cho vai trò `student` (`target_role = 'student'`, `is_active = 1`).
- Sinh viên có thể đánh dấu đã đọc & ẩn popup (`POST /notification/mark-read`) hoặc đánh dấu đọc tất cả (`POST /notification/mark-all-read`) → ghi vào bảng `notification_user` (`is_read = 1`, `hide_modal`, `read_at`).

### 7.2. Gửi Phản hồi / Góp ý (`POST /phan-hoi` → `feedback/create`)
- Cho phép mọi tài khoản đã đăng nhập (`@`), Rate Limit **10 lần / 15 phút**.
- Validate tiêu đề (`>= 5` ký tự), nội dung (`>= 10` ký tự), ảnh đính kèm tùy chọn (`PNG/JPG/JPEG/WEBP <= 5MB`, lưu tại `web/uploads/feedback/<user_id>/`).
- Lưu bảng `feedback` với `status = STATUS_PENDING (0)`. Khi Admin trả lời, hệ thống gửi email trực tiếp tới người gửi.
