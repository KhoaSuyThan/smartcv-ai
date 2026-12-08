# 05. Cấu trúc Cơ sở dữ liệu & Phân tích Khoảng trống nghiệp vụ

> **Nguồn tổng hợp:** 36 file migrations tại `migrations/` và các ActiveRecord models tại `models/`.  
> **Hệ quản trị CSDL:** MariaDB `10.11` / MySQL — Database chính: `hutech_jobfair` (kèm DB phụ chỉ đọc `onlinejudge` trên Production).

---

## 1. Sơ đồ quan hệ thực thể (ERD)

```mermaid
erDiagram
    user ||--o{ student_cv : "so huu (max 3)"
    user ||--o{ student_job : "ung tuyen"
    user ||--o{ audit_log : "ghi nhan"
    user ||--o{ feedback : "gui phan hoi"
    user ||--o{ notification_user : "da doc"
    user ||--o{ user_online : "phien online"
    user ||--o{ teacher_student : "GVHD (teacher_id)"
    company ||--o{ user : "tai khoan DN (company_id)"

    company ||--o{ company_job : "tuyen dung"
    job_title ||--o{ company_job : "chuc danh"
    company_job ||--o{ student_job : "luot ung tuyen"
    student_cv ||--o{ student_job : "CV dinh kem"

    company ||--o{ event_company : "phu trach"
    event ||--o{ event_company : "co DN"

    notification ||--o{ notification_user : "trang thai doc"

    user {
        int id PK
        string username UK
        string email UK
        string password_hash
        string role
        smallint status
        int company_id FK
        int oj_user_id
    }

    company {
        int id PK
        string company_name
        string job_description_link
        int show_index
        boolean is_deleted
    }

    job_title {
        int id PK
        string title_name
    }

    company_job {
        int company_id PK,FK
        int job_title_id PK,FK
        boolean is_deleted
    }

    student_cv {
        int id PK
        int user_id FK
        string cv_name
        string file_path
        int file_size
    }

    student_job {
        int id PK
        int user_id
        int company_id FK
        int job_title_id FK
        int cv_id FK
        tinyint enterprise_is_pinned
        text enterprise_note
    }

    event {
        int id PK
        string event_name
        datetime event_time
        string meeting_link
        boolean is_active_registration
    }

    event_company {
        int event_id PK,FK
        int company_id PK,FK
    }

    student_event {
        int id PK
        string student_code UK
        text registrations_json
    }

    scholarship_student {
        int id PK
        string student_code
        int scholarship_type
        int status
        float student_point
        string student_cv_link
    }

    teacher_student {
        int id PK
        int teacher_id FK
        string student_code UK
        text note
    }
```

*(Lưu ý: Các bảng `student_event` và `scholarship_student` liên kết mềm với `user` thông qua `student_code = user.username` thay vì khóa ngoại cứng để hỗ trợ trường hợp khách/sinh viên chưa có tài khoản hoặc giữ lịch sử độc lập).*

---

## 2. Đặc tả chi tiết các bảng trong `hutech_jobfair`

### 2.1. Nhóm Tài khoản, Phân quyền & Giám sát

| Bảng | Các cột chính | Ràng buộc & Ghi chú |
| :--- | :--- | :--- |
| **`user`** | `id` (PK), `username` (UK), `email` (UK), `auth_key`, `password_hash`, `password_reset_token` (UK), `status` (`0/9/10`), `role` (`student/admin/teacher/company`), `company_id` (FK→`company.id`, `SET NULL`), `fullname`, `phone`, `class_name`, `major`, `oj_user_id`, `enterprise_access_email_sent_at`, `enterprise_access_email_sent_by`, `enterprise_access_email_send_count`, `created_at`, `updated_at` | Bảng trung tâm cho cả 4 vai trò. MSSV của sinh viên lưu tại cột `username`. |
| **`user_profile`** | `user_id` (PK), `company_id` (FK→`company.id`), `full_name`, `class_name`, `phone` | Bảng kế thừa từ giai đoạn đầu (trước khi có bảng `user` nội bộ), hiện gần như không còn dùng vì đã gộp profile vào `user`. |
| **`teacher_student`** | `id` (PK), `teacher_id` (FK→`user.id`), `student_code` (UK), `note`, `created_at`, `updated_at` | Ràng buộc `UNIQUE(student_code)` đảm bảo 1 sinh viên chỉ thuộc 1 GVHD. |
| **`audit_log`** | `id` (PK), `user_id` (FK→`user.id`, `CASCADE`), `action`, `model`, `record_id`, `details` (JSON text), `ip_address`, `user_agent`, `created_at` | Lưu tự động qua `AuditLogBehavior` và log xác thực. |
| **`user_online`** | `id` (PK), `session_id` (UK), `user_id` (nullable), `last_activity`, `ip_address`, `user_agent` | Theo dõi phiên online real-time (timeout 600s). |
| **`auth_rule`, `auth_item`, `auth_item_child`, `auth_assignment`** | Chuẩn Yii2 RBAC (`@yii/rbac/migrations`) | Quản lý quyền `manageSystem`, `manageCompany`, `applyJob` và gán role. |

### 2.2. Nhóm Doanh nghiệp, Việc làm & Ứng tuyển

| Bảng | Các cột chính | Ràng buộc & Ghi chú |
| :--- | :--- | :--- |
| **`company`** | `id` (PK), `show_index`, `company_name`, `company_description`, `company_video`, `company_link`, `meeting_link`, `job_description_link`, `logo`, `is_deleted` | Lưu hồ sơ doanh nghiệp; xóa mềm bằng `is_deleted`. |
| **`job_title`** | `id` (PK), `title_name` | Danh mục tên chức danh công việc dùng chung. |
| **`company_job`** | `company_id` (PK, FK→`company.id`), `job_title_id` (PK, FK→`job_title.id`), `is_deleted` | Khóa chính ghép `(company_id, job_title_id)`. **Không chứa mô tả JD chi tiết hay kỹ năng yêu cầu.** |
| **`student_cv`** | `id` (PK), `user_id` (FK→`user.id`, `CASCADE`), `cv_name`, `file_path`, `file_size`, `created_at`, `updated_at` | Lưu metadata file PDF (tối đa 3 CV/SV, ≤ 7MB). Không lưu nội dung text trích xuất từ PDF. |
| **`student_job`** | `id` (PK), `user_id`, `company_id`, `job_title_id`, `cv_id`, `enterprise_is_pinned`, `enterprise_note`, `enterprise_note_updated_at`, `created_at` | FK ghép `(company_id, job_title_id)` → `company_job`. **Không có cột `status` duyệt hồ sơ, không có điểm matching.** |

### 2.3. Nhóm Sự kiện & Học bổng

| Bảng | Các cột chính | Ràng buộc & Ghi chú |
| :--- | :--- | :--- |
| **`event`** | `id` (PK), `event_name`, `event_description`, `event_time`, `event_location`, `link_detail`, `meeting_link`, `is_show`, `is_active_registration`, `is_deleted`, `display_order` | Lưu danh sách hội thảo/sự kiện. |
| **`event_company`** | `event_id` (PK, FK→`event.id`), `company_id` (PK, FK→`company.id`), `created_at`, `updated_at` | Bảng N-N phân quyền doanh nghiệp phụ trách hội thảo. |
| **`student_event`** | `id` (PK), `student_code` (UK), `student_name`, `student_class`, `student_major`, `student_phone`, `student_email`, `registrations` (JSON text), `created_at`, `updated_at` | **Đã refactor sang lưu 1 dòng/MSSV**, danh sách sự kiện đăng ký nằm trong chuỗi JSON `registrations`. |
| **`scholarship_student`** | `id` (PK), `student_code`, `student_class`, `student_phone`, `student_gender`, `student_activities`, `student_cv_link`, `student_roles`, `scholarship_type`, `status` (`0/1/2`), `student_point`, `is_deleted`, `created_at`, `updated_at` | Hồ sơ đăng ký học bổng; có cột `status` duyệt (`0`: chờ, `1`: duyệt, `2`: từ chối). |

### 2.4. Nhóm Nội dung, Thông báo, Phản hồi & Cấu hình

| Bảng | Các cột chính | Ràng buộc & Ghi chú |
| :--- | :--- | :--- |
| **`news`** | `id` (PK), `title`, `summary`, `content`, `img`, `link`, `status`, `display_order`, `created_at`, `updated_at` | Tin tức hiển thị trên trang chủ và mục Tin tức. |
| **`video`** | `id` (PK), `name`, `link`, `description`, `status`, `display_order`, `created_at`, `updated_at` | Video YouTube nhúng trên trang chủ. |
| **`notification`** | `id` (PK), `title`, `content`, `target_role` (`student`), `is_active`, `created_by`, `created_at`, `updated_at` | Thông báo popup gửi tới sinh viên. |
| **`notification_user`** | `id` (PK), `notification_id` (FK→`notification.id`), `user_id` (FK→`user.id`), `is_read`, `hide_modal`, `read_at`, `created_at`, `updated_at` | `UNIQUE(notification_id, user_id)` lưu trạng thái đã đọc/ẩn popup từng SV. |
| **`feedback`** | `id` (PK), `user_id`, `subject`, `message`, `image_path`, `image_size`, `status` (`0/1`), `admin_reply`, `replied_at`, `replied_by`, `created_at`, `updated_at` | Góp ý của người dùng và nội dung phản hồi từ Admin. |
| **`setting`** | `id` (PK), `key` (UK), `value`, `label`, `type` (`text/editor/datetime/image/json/boolean`), `updated_at` | Lưu cấu hình động toàn trang (nhà tài trợ, ngành học, quota CV, cờ học bổng, số liệu trang chủ...). |

### 2.5. Cơ sở dữ liệu phụ (`db_oj` — `onlinejudge`, chỉ dùng trên Production)
Truy vấn chỉ đọc trong `OjService::findStudentByMssv($mssv)` nối 4 bảng:
- `onlinejudge.user` (`id`, `username`, `email`, `nickname`)
- `onlinejudge.user_profile` (`user_id`, `phone`)
- `onlinejudge.student_class_user` (`user_id`, `class_id`)
- `onlinejudge.student_class` (`id`, `name`)

---

## 3. Phân tích Khoảng trống nghiệp vụ (Cơ sở đề xuất Service mới trong Docker)

Qua rà soát toàn bộ mã nguồn `hutech-it-open-day`, các điểm nghẽn chính trong luồng **Tuyển dụng & Ứng tuyển** gồm:

1. **Tin tuyển dụng thiếu cấu trúc JD chuẩn:** `company_job` chỉ lưu cặp `(company_id, job_title_id)` và 1 đường dẫn ngoài `company.job_description_link`, không có mô tả công việc, yêu cầu kỹ năng (skills), kinh nghiệm hay tiêu chí đánh giá có cấu trúc trong DB để máy móc xử lý.
2. **CV PDF là "hộp đen" tĩnh:** `student_cv` chỉ lưu đường dẫn file PDF. Hệ thống không trích xuất văn bản (PDF parsing), không nhận diện kỹ năng/học vấn/dự án và không hỗ trợ sinh viên kiểm tra chất lượng CV trước khi nộp.
3. **Không có Matching / Chấm điểm ATS tự động:** Sinh viên nộp đơn "mù", không biết độ phù hợp với vị trí; ngược lại HR doanh nghiệp phải nén ZIP hàng loạt CV PDF và xuất Excel về tự mở đọc thủ công từng file.
4. **Thiếu quy trình duyệt hồ sơ (ATS Pipeline) & phản hồi hai chiều:** `student_job` chỉ có `enterprise_is_pinned` và `enterprise_note` nội bộ — chưa có trạng thái xét duyệt (*Chờ duyệt → Đã xem → Mời phỏng vấn → Đạt / Từ chối*), lịch hẹn phỏng vấn hay email/thông báo trạng thái phản hồi về cho sinh viên.
5. **Điểm kỹ thuật nhỏ tồn đọng trong hệ thống cũ:**
   - `student_event.registrations` lưu dạng JSON text nên mọi thao tác đếm/lọc sự kiện phải load toàn bảng `StudentEvent` lên PHP để `json_decode`.
   - `Admin\EventController::actionSendReminder()` chưa gọi thực gửi email và đang đọc quan hệ cũ `$event->studentEvents`.

> **Định hướng kiến trúc tích hợp SmartCV AI trong Docker (Đồng bộ hiện trạng `DoAnWeb` ngày `08/12/2026`):**  
> Bổ sung **2 container độc lập** chạy song song trong cùng `docker-compose.yml` (nâng cụm từ 3 lên 5 container, không sửa lõi PHP Yii2 và **0 lệnh `ALTER TABLE`** lên các bảng cũ của `hutech_jobfair`):
> - **`smartcv-ai` (Python FastAPI nội bộ `:8000`, bảo vệ bằng `X-Internal-Api-Key`):** Dùng **`fastembed` ONNX int8** (`Qdrant/paraphrase-multilingual-MiniLM-L12-v2-onnx-Q`, 384d, ~250–350 MB RAM, **không cài `torch`/`sentence-transformers`/`faster-whisper`**) + `PyMuPDF` + `ats_scorer` + `pii_extractor` + `edge-tts` để bóc tách CV PDF 2 cột, ẩn danh PII, chấm điểm ATS (`Proven` vs `Unverified`) & Keyword Gap.
> - **`smartcv-web` (ASP.NET Core .NET 10 + Vue 3 CV Builder 34 mẫu + Playwright PDF + Design System `--scv-*`):** Kết nối chung MariaDB `hutech_jobfair` (tạo 13 bảng vệ tinh tiền tố `scv_*`), mount chung volume `./web/uploads/cv`, hỗ trợ SSO 1 chạm HMAC-SHA256 từ Yii2, **Hybrid LLM (`Ollama Local` theo cờ `Ollama:Enabled` ↔ `Groq Cloud` ↔ `Gemini API`)** kèm hậu kiểm `AtsGroundingService`, Pipeline duyệt 5 bước + lịch phỏng vấn `.ics`, **Phòng phỏng vấn STAR/Quiz/Webcam MediaPipe 478 điểm offline + Voice STT Hybrid (Web Speech API + Groq Whisper `whisper-large-v3-turbo`)**, và tùy chọn chia sẻ **Portfolio Slug / Mã QR `vCard 3.0` Privacy-by-Default** phục vụ kết nối trực tiếp tại Ngày hội việc làm. *(Lược bỏ PayOS/Pro/OAuth ngoài/Canvas Studio ở giai đoạn tích hợp lõi).*
