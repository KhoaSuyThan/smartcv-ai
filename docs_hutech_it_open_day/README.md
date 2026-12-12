# Tài liệu Phân tích Hệ thống: HUTECH IT Open Day

> **Nguồn mã nguồn phân tích:** `C:\Users\aaa\Pictures\SaveCode\hutech-it-open-day`  
> **Dự án SmartCV AI đối chiếu tích hợp:** `C:\Users\aaa\Pictures\DoAnWeb_CS\DoAnWeb` *(đồng bộ hiện trạng đến `08/12/2026`)*  
> **Mục đích tài liệu:** Mô tả đầy đủ kiến trúc, luồng nghiệp vụ 4 vai trò và cấu trúc cơ sở dữ liệu của hệ thống **HUTECH IT Open Day** làm tài liệu tham chiếu nghiệp vụ và cơ sở thiết kế/tích hợp cụm Service **SmartCV AI** trong Docker.

---

## 1. Mục lục bộ tài liệu

| STT | Tài liệu | Nội dung chính |
| :-: | :--- | :--- |
| 0 | **[README.md](README.md)** | Tổng quan hệ thống, Tech Stack, kiến trúc phân tầng và môi trường Docker |
| 1 | **[01_AUTH_AND_RBAC.md](01_AUTH_AND_RBAC.md)** | Luồng Đăng nhập, Đăng ký (tích hợp tra cứu OJ), Quên mật khẩu, Rate Limit, Captcha & Phân quyền 4 vai trò |
| 2 | **[02_STUDENT_AND_PUBLIC_FLOWS.md](02_STUDENT_AND_PUBLIC_FLOWS.md)** | Luồng Công khai & Sinh viên: Hồ sơ, CV PDF, Ứng tuyển/Hủy ứng tuyển, Sự kiện, Học bổng, Thông báo & Phản hồi |
| 3 | **[03_ENTERPRISE_AND_TEACHER_FLOWS.md](03_ENTERPRISE_AND_TEACHER_FLOWS.md)** | Luồng Doanh nghiệp (Ứng viên, Ghim/Ghi chú, Tải ZIP CV, Hội thảo) & Giảng viên (Theo dõi SV, CV, Excel) |
| 4 | **[04_ADMIN_FLOWS.md](04_ADMIN_FLOWS.md)** | Luồng Quản trị viên (Admin): Dashboard, OnlineTracker, User/GVHD, Doanh nghiệp, Sự kiện, Học bổng, AuditLog |
| 5 | **[05_DATABASE_SCHEMA_AND_GAPS.md](05_DATABASE_SCHEMA_AND_GAPS.md)** | Sơ đồ ERD, đặc tả chi tiết toàn bộ bảng CSDL (36 migrations + RBAC + `db_oj`) & Khoảng trống nghiệp vụ |

---

## 2. Tổng quan dự án

**HUTECH IT Open Day** là hệ thống web phục vụ Ngày hội việc làm và kết nối doanh nghiệp của Khoa Công nghệ thông tin — Trường ĐH Công nghệ TP.HCM (HUTECH), triển khai thực tế tại `itopenday.hutech.edu.vn`.

Hệ thống kết nối **4 nhóm người dùng chính**:
1. **Sinh viên (`student`):** Tạo tài khoản (hỗ trợ tra cứu MSSV từ hệ thống OnlineJudge), quản lý tối đa 3 file CV PDF, ứng tuyển việc làm, đăng ký hội thảo, nộp hồ sơ học bổng và gửi phản hồi.
2. **Doanh nghiệp (`company`):** Xem thống kê, lọc/ghim/ghi chú danh sách sinh viên ứng tuyển, tải hàng loạt CV PDF (nén ZIP), xuất Excel danh sách ứng viên và theo dõi sinh viên đăng ký hội thảo phụ trách.
3. **Giảng viên (`teacher`):** Theo dõi tiến độ nhóm sinh viên được phân công hướng dẫn (đăng ký tài khoản, nộp CV, đăng ký sự kiện, ứng tuyển việc làm), ghi chú và xuất báo cáo Excel.
4. **Quản trị viên (`admin`):** Vận hành toàn bộ hệ thống, phân công GVHD, quản trị doanh nghiệp/tài khoản/đầu việc, sự kiện, duyệt học bổng, giám sát người dùng online real-time và tra cứu nhật ký (`AuditLog`).

---

## 3. Công nghệ & Kiến trúc hệ thống

### 3.1. Tech Stack
- **Ngôn ngữ & Framework:** PHP (`>= 7.4`, Docker dùng PHP 8.5-FPM) + **Yii 2 Basic** (`yiisoft/yii2 ~2.0.45`).
- **Frontend:** Server-side rendering (Yii2 Views) + **Bootstrap 5** (`yiisoft/yii2-bootstrap5`), AJAX/jQuery.
- **Cơ sở dữ liệu:** MariaDB `10.11` / MySQL (`hutech_jobfair`, `utf8mb4_unicode_ci`) quản lý qua **36 migrations**. Kết nối phụ `db_oj` (chỉ đọc) sang DB `onlinejudge` ở môi trường Production.
- **Thư viện chính:**
  - `phpoffice/phpspreadsheet`: Nhập/xuất Excel (`.xlsx`).
  - `yiisoft/yii2-symfonymailer`: Gửi email (Mailpit ở local, Gmail SMTP ở production).
  - `google/recaptcha`: Xác thực Google reCAPTCHA v2.
  - `vlucas/phpdotenv`: Nạp biến môi trường từ `.env` / `.env.docker`.
  - `codeception/codeception`: Kiểm thử tự động.

### 3.2. Kiến trúc phân tầng (Layered Architecture + DI Container)

Hệ thống tách biệt tầng nghiệp vụ qua Dependency Injection Container khai báo trong `config/web.php`:

```mermaid
flowchart LR
    Client["Trình duyệt (4 Vai trò)"] --> Nginx["Nginx + PHP-FPM"]
    Nginx --> Entry["web/index.php + Bootstrap (OnlineTracker)"]
    Entry --> Ctrl["Controllers & Modules (admin / enterprise / teacher)"]
    Ctrl --> Svc["Services Layer (interfaces / impl)"]
    Svc --> Repo["Repositories Layer (interfaces / impl)"]
    Repo --> Model["ActiveRecord Models (+ AuditLogBehavior)"]
    Ctrl --> Model
    Model --> DB[("MariaDB: hutech_jobfair")]
    Svc --> OJ[("DB phụ: onlinejudge (chỉ prod)")]
    Ctrl --> Mail["Mailer (Mailpit Local / Gmail Prod)"]
    Ctrl --> Storage["File Storage (uploads/ & runtime/private/cv)"]
```

### 3.3. Cấu trúc thư mục mã nguồn chính
- `controllers/`: Các controller công khai & sinh viên (`Site`, `Company`, `Candidate`, `Event`, `Scholarship`, `News`, `Video`, `Feedback`, `Notification`, `Setting`, `Sitemap`).
- `modules/admin/`: Phân hệ Quản trị viên (14 controllers kế thừa `BaseAdminController`).
- `modules/enterprise/`: Phân hệ Doanh nghiệp (`Dashboard`, `Candidate`, `Seminar` kế thừa `BaseEnterpriseController`).
- `modules/teacher/`: Phân hệ Giảng viên (`Dashboard`, `Student` kế thừa `BaseTeacherController`).
- `models/`: 34 ActiveRecord / Form / Search models.
- `services/` & `repositories/`: 9 cặp Interface + Implementation (`Candidate`, `Company`, `Event`, `JobTitle`, `News`, `Scholarship`, `Setting`, `Video` và `OjService`).
- `components/`: Thành phần dùng chung (`OnlineTracker`, `AuditLog`, `AuditLogBehavior`, `RateLimitTrait`, `GoogleRecaptchaValidator`, `MaskHelper`, `EmailHelper`, `ExcelHelper`, `UploadHelper`, `VnDateTimeHelper`, `FormatHelper`, `SeoHelper`).
- `commands/`: Lệnh CLI (`RbacController`, `SeedController`, `MigrateUsersController`).
- `migrations/`: 36 file migration quản lý toàn bộ schema.

---

## 4. Hạ tầng Docker Local & Tách bạch môi trường

Cụm Docker định nghĩa tại `docker-compose.yml` gồm 3 container độc lập:

| Service | Container | Stack | Cổng Local | Vai trò |
| :--- | :--- | :--- | :--- | :--- |
| `app` | `itopenday_web` | PHP 8.5-FPM + Nginx + Composer 2 | `http://localhost:8085` | Web Yii2 (tự tạo `.env`, cài `vendor/`, migrate, RBAC và auto-seed lần đầu) |
| `db` | `itopenday_db` | MariaDB `10.11` | `127.0.0.1:3308` | CSDL `hutech_jobfair` (user: `itopenday` / pass: `itopenday_secret`) |
| `mailpit` | `itopenday_mailpit` | `axllent/mailpit:latest` | Web: `8025` / SMTP: `1025` | Hứng và hiển thị toàn bộ email gửi ra ở môi trường Local |

### Cơ chế an toàn giữa Dev Local và VPS Production
- **`YII_ENV` & `YII_DEBUG`:** Production luôn ép tắt Debug/Gii; `SeedController` tự ném lỗi `ConsoleException` nếu chạy ở môi trường khác `dev/local/test`.
- **`OJ_LOOKUP_ENABLED`:** Local đặt `false` để chạy độc lập không cần DB `onlinejudge`; Production đặt `true`.
- **`RECAPTCHA_ENABLED`:** Local đặt `false` để test form nhanh; Production luôn ép bật `true` trong `GoogleRecaptchaValidator::isEnabled()`.
- **Email:** Local dùng `smtp://mailpit:1025`; Production dùng Gmail SMTP qua `.env`.

---

## 5. Hiện trạng Dự án SmartCV AI (`DoAnWeb`) & Định hướng Tích hợp (Cập nhật `08/12/2026`)

Dự án nền **SmartCV AI** (`DoAnWeb`) dự kiến đóng gói thành 2 Docker service chạy song song trong cùng `docker-compose.yml` (`smartcv-web` + `smartcv-ai`, nâng cụm từ 3 lên 5 container, dùng chung MariaDB `hutech_jobfair` với 13 bảng vệ tinh `scv_*` và **0 `ALTER TABLE`** lên bảng Yii2) đã được tối ưu mạnh về tài nguyên, AI và UX:

| Thành phần | Hiện trạng `DoAnWeb` (`08/12/2026`) | Ý nghĩa khi tích hợp vào `hutech-it-open-day` |
| :--- | :--- | :--- |
| **Python AI (`smartcv-ai`)** | Chuyển hoàn toàn sang **`fastembed` ONNX int8** (`Qdrant/paraphrase-multilingual-MiniLM-L12-v2-onnx-Q`, 384d, ~0.22 GB) + `PyMuPDF` + `numpy` + `edge-tts`; **đã gỡ bỏ hoàn toàn `torch`, `sentence-transformers`, `faster-whisper`, `soundfile`**. | Container nhẹ (~250–350 MB RAM thực tế, `mem_limit: 1024m`), tốc độ ~10 ms/CV, chạy mượt trên VPS/Docker không cần GPU. |
| **Hybrid LLM (`Ollama ↔ Groq ↔ Gemini`)** | Hỗ trợ cờ **`Ollama:Enabled`** (bypass 0 ms khi tắt trên VPS), ưu tiên Ollama Local (`smartcv-ats-3b` QLoRA / `qwen2.5:3b`) và tự fallback sang **Groq Cloud** (`openai/gpt-oss-20b` / `120b`, che PII cục bộ trước khi gửi + hậu kiểm `AtsGroundingService`) hoặc **Gemini API**. | Chạy tốt cả ở máy Local (có Ollama) lẫn server trường/VPS (chỉ cần Groq/Gemini API key mã hóa AES-256). |
| **Phỏng vấn AI Đa phương thức** | STAR Interview + Quiz chuyên môn + **Webcam on-device MediaPipe Face Landmarker** (478 điểm + Iris, 100% offline) + **Voice STT Hybrid** (Tầng 1 Web Speech API + Tầng 2 **Groq Whisper `whisper-large-v3-turbo`** gọi từ ASP.NET Core, tối đa 180s, tự ngắt sau 5s im lặng, cắt khoảng lặng PCM + lọc xác suất âm học chống ảo giác, bảo toàn WPM & Filler Words). | Không phải tải nặng Faster-Whisper trong container Python; dữ liệu hình ảnh Webcam xử lý 100% tại trình duyệt. |
| **Canvas Studio, Portfolio & QR `vCard 3.0`** | **Canvas Studio** (trình thiết kế CV chính dùng Declarative JSON Blueprint `Data/CanvasTemplates/`, Live Mini A4 Preview `210:297`, kéo thả tự do + Marquee/Bulk Edit/Drag Ghost + Smart PDF Export; **lược bỏ Vue 3 Builder cũ `CVBuilderApp`**), hệ thống giao diện **Dark Mode 3 tầng cô lập (`--scv-*`)**, và **Portfolio/CV công khai có Slug + Passcode + Mã QR / Danh thiếp `vCard 3.0` Privacy-by-Default** (sinh 100% phía client, không mặc định nhúng Email/SĐT). | Sinh viên tạo/sửa CV trực quan trên Canvas Studio, đồng bộ PDF vào `student_cv`, tùy chọn chia sẻ nhanh bằng Slug hoặc in mã QR `vCard 3.0` mang trực tiếp đến gian hàng doanh nghiệp tại Ngày hội. |

> Chi tiết lộ trình 6 Phase và 13 bảng vệ tinh `scv_*` được lưu tại `docs/plan/SMARTCV_INTEGRATION_PLAN.md` (trong repo `hutech-it-open-day`).
