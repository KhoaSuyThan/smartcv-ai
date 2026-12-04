# KẾ HOẠCH TỔNG THỂ CHUẨN HÓA VẬN HÀNH THỰC TẾ (PRODUCTION READINESS MASTER PLAN — SMARTCV)

- **Ngày kiểm toán:** 04/12/2026
- **Mục tiêu:** Rà soát và lập lộ trình xử lý toàn bộ lỗ hổng bảo mật, lỗi nghiệp vụ, kiểm soát chi phí AI, điểm nghẽn hiệu năng và hardening hạ tầng trước khi đưa SmartCV vào vận hành thực tế.
- **Quy ước mức ưu tiên:**
  - `P0` — Chặn lên Production (bắt buộc xử lý trước khi mở người dùng thật).
  - `P1` — Quan trọng (ảnh hưởng nghiệp vụ thực tế hoặc độ ổn định khi nhiều người dùng).
  - `P2` — Tối ưu, bảo trì và dọn dẹp kỹ thuật.

---

## TỔNG QUAN 5 NHÓM CÔNG VIỆC

| Mã nhóm | Tên nhóm | Số hạng mục | Mức ưu tiên chính | Trạng thái |
| :--- | :--- | :---: | :---: | :---: |
| **G1 (`SEC`)** | Bảo mật (Security) | 7 | `P0` / `P1` | `[x]` Hoàn thành (7/7) |
| **G2 (`BIZ`)** | Nghiệp vụ (Business Logic) | 5 | `P1` | `[ ]` Chưa lập plan chi tiết |
| **G3 (`AI`)** | AI & Kiểm soát chi phí (AI Cost & Quota) | 2 | `P0` | `[ ]` Chưa lập plan chi tiết |
| **G4 (`PERF`)** | Hiệu năng & Đa người dùng (Performance & Concurrency) | 5 | `P1` / `P2` | `[ ]` Chưa lập plan chi tiết |
| **G5 (`OPS`)** | Triển khai & Vận hành (DevOps / Hardening) | 3 | `P1` / `P2` | `[ ]` Chưa lập plan chi tiết |

---

## NHÓM 1 — BẢO MẬT (`SEC`)

- [x] **`SEC-01` `[P0]` Chặn bypass thanh toán PayOS:**
  - `Controllers/AccountController.cs` (`L1164-L1215`): `GET /Account/PaymentCallback` (`[AllowAnonymous]`) đang nâng cấp `IsPro = true` chỉ dựa vào query string (`code=00&status=PAID&cancel=false`) mà không gọi PayOS API xác minh trạng thái đơn hàng.
  - `Controllers/AccountController.cs` (`L1106-L1139`, `L1219-L1258`): `CreatePayOSPayment` chưa kiểm tra Role khi chọn gói và chưa lưu riêng cột `Amount`; `PayOSWebhook` chưa đối chiếu `Amount` trả về với giá gói.
- [x] **`SEC-02` `[P0]` Chặn chiếm quyền Doanh nghiệp (Company Takeover):**
  - `Controllers/AccountController.cs` (`L195-L219`, `L702-L716`, `L969-L996`): Đăng ký hoặc nâng cấp `Recruiter` chỉ cần nhập trùng tên công ty có sẵn sẽ tự động được gán `CompanyID` không qua duyệt, dẫn tới quyền xem toàn bộ CV ứng viên và ghi đè thông tin công ty nạn nhân.
- [x] **`SEC-03` `[P0]` Vá lỗ hổng phân quyền chéo Recruiter (IDOR):**
  - `Controllers/InterviewController.cs` (`L1930-L2276`): `GetAiSuggestedQuestions`, `AssignInterviewToCandidate`, `GetCandidateInterviewResult`, `GetAiFeedbackForAnswer`, `SubmitRecruiterEvaluation` thiếu kiểm tra `Job.CompanyID` / `AssignedByRecruiterID`.
  - `Controllers/SmartMatchController.cs` (`L277-L374`): `GetResults` thiếu kiểm tra `job.CompanyID`.
  - `Controllers/FileController.cs` (`L18-L50`): `DownloadCv` cho phép mọi Recruiter tải CV riêng tư (`IsPublic == false`) nếu biết tên file.
  - `Controllers/TalentController.cs` (`L145-L172`): `Details` không chặn khi ứng viên không có CV công khai, cho phép dò quét hồ sơ `User` theo ID.
- [x] **`SEC-04` `[P0]` Khóa Upload & Download file (Stored XSS / Path Traversal):**
  - Thiếu whitelist extension, kiểm tra magic bytes và giới hạn dung lượng tại Avatar (`Controllers/AccountController.cs:L646-L669`), đính kèm Liên hệ `AllowAnonymous` (`Controllers/SupportController.cs:L44-L58`), ảnh mẫu CV Admin (`Controllers/AdminController.cs:L491-L506`, `L597-L612`) và Upload PDF (`Controllers/ResumeController.cs:L68`).
  - `Controllers/FileController.cs` (`L52-L68`): `DownloadSupportAttachment` nối thẳng `filename` vào `Path.Combine` chưa chuẩn hóa `Path.GetFileName` / kiểm tra `Path.GetFullPath`.
- [x] **`SEC-05` `[P0]` Gỡ Backdoor E2E & Vá luồng Quên mật khẩu:**
  - Khóa bypass `test_e2e_` chỉ chạy ở `Development` (`Controllers/AccountController.cs:L162`, `Controllers/JobsController.cs:L234, L270`, `Services/EmailService.cs:L22`).
  - `Controllers/AccountController.cs` (`L1288-L1431`): Đổi OTP từ `new Random()` sang `RandomNumberGenerator`, chặn User Enumeration, chặn crash `SaltParseException` với tài khoản OAuth (`EXTERNAL_LOGIN_...`), kiểm tra độ mạnh mật khẩu và cập nhật `LastLoginTime` để thu hồi phiên cũ khi đổi mật khẩu.
- [x] **`SEC-06` `[P0]` Vá CSRF, Mã hóa API Key, Proxy Header & HTML Injection:**
  - Bổ sung `[ValidateAntiForgeryToken]` trên các POST quan trọng (`JobsController`, `AdminController`, `ResumeController`, `CoverLetterController`, `CVBuilderApiController`, `SmartMatchController`, `SupportController`, `TalentController`, `AccountController`); đổi `JobsController.Approve/Reject` (`L472-L503`) từ `GET` sang `POST`.
  - `Services/EncryptionService.cs` (`L26-L31`): Loại bỏ AES Key và IV tĩnh hardcoded.
  - `Program.cs` (`L353-L359`): Giới hạn `ForwardedHeadersOptions` (`KnownNetworks`/`KnownProxies`) tránh giả mạo `X-Forwarded-For`.
  - Encode HTML (`WebUtility.HtmlEncode`) khi chèn input người dùng vào template email (`AccountController`, `JobsController`, `SupportController`).
- [x] **`SEC-07` `[P1]` Giữ Single-Session khi đổi Role & Harden Cookie Auth:**
  - `Controllers/AccountController.cs` (`L1004-L1061`): Bổ sung claim `LoginTime` và `SessionId` khi `SignInAsync` lại trong `UpgradeToEmployer` và `CancelEmployerRole`.
  - `Program.cs` (`L81-L87`): Cấu hình tường minh `HttpOnly`, `SecurePolicy`, `SameSite` cho Cookie Auth.

---

## NHÓM 2 — NGHIỆP VỤ (`BIZ`)

- [ ] **`BIZ-01` `[P1]` Chuyển SmartMatch sang quét CV người dùng thật:**
  - `Controllers/SmartMatchController.cs` (`L132-L226`): Hiện `AnalyzeJob` chỉ quét tập tĩnh 3.320 CV (`Clean_CVs_PII_v2.json`), cần tích hợp quét các CV công khai thật từ bảng `Resumes` / `CVEmbeddings`.
- [ ] **`BIZ-02` `[P1]` Sửa lỗi lọc tin tuyển dụng đang mở trong ResumeController:**
  - `Controllers/ResumeController.cs` (`L784`): `GetAvailableJobs()` đang lọc nhầm `j.Status == 0` thay vì `j.Status == 1` như toàn hệ thống.
- [ ] **`BIZ-03` `[P1]` Đồng bộ cờ tính năng & phân quyền Canvas Studio:**
  - `appsettings.json` (`L64-L67`), `Controllers/ResumeController.cs` (`L857-L926`, `L1202-L1223`), `Controllers/CanvasStudioApiController.cs` (`L280, L403, L667, L989, L1191`): Thống nhất kiểm tra `CanvasStudio:Enabled` & `AccessMode` giữa View và API.
- [ ] **`BIZ-04` `[P1]` Sửa các lỗi nghiệp vụ rải rác trên Resume, Jobs & Admin:**
  - `Controllers/ResumeController.cs` (`L247-L275`): `LogExport` phải kiểm tra `r.UserID == userId` trước khi ghi `ResumeExport`.
  - `Controllers/AdminController.cs` (`L981-L1001`): `ApproveUpgrade` cần gán `ProExpirationDate`.
  - `Controllers/AdminController.cs` (`L375, L681, L695`): `EditCompany` dùng DTO chống Over-posting; `DeleteCompany`/`DeleteJob` xử lý gỡ khóa ngoại `ApplicationTrackers`/`Users.CompanyID` trước khi xóa.
  - `Controllers/JobsController.cs` (`L901`, `L999-L1016`): Sửa link thông báo Offer sai param (`?jobId=` -> `id`); chống tạo đơn trùng khi double-click tại `ApplyOneClick`.
- [ ] **`BIZ-05` `[P1]` Chuẩn hóa gửi Email Liên hệ qua `IEmailService`:**
  - `Controllers/SupportController.cs` (`L82-L101`): Thay `SmtpClient` hardcode `smtp.gmail.com:587` & email cá nhân bằng `IEmailService`.

---

## NHÓM 3 — AI & KIỂM SOÁT CHI PHÍ (`AI`)

- [ ] **`AI-01` `[P0]` Bảo vệ cổng FastAPI nội bộ (`8000`) & chống OOM upload:**
  - `AiMatchService/main.py` (`L131-L179`, `L435-L444`, `L661`): Bổ sung xác thực API Key nội bộ (`X-Internal-Api-Key`) giữa .NET và FastAPI; giới hạn dung lượng file upload trước khi đọc vào RAM.
- [ ] **`AI-02` `[P0]` Gắn Rate Limit, Quota ngày & phân tách Model Free/Pro:**
  - Gắn `[EnableRateLimiting("AiApiPolicy")]` và kiểm tra quota ngày cho `CoverLetterController.Generate` (`L114-L332`), `CanvasStudioApiController.Translate/RewriteBullet` (`L988-L1305`), các endpoint AI/STT/TTS trong `InterviewController`, và `ResumeController.ParseCvPdf` (`L1530-L1592`).
  - `Controllers/AIController.cs`: Sửa `TranslateCV` (`L222`) không truyền cứng `isPro: true` cho User Free; khóa `test_playground` (`L628-L629`) chỉ cho `Admin`; loại bỏ fallback `userId = 1` (`L321-L330`).

---

## NHÓM 4 — HIỆU NĂNG & ĐA NGƯỜI DÙNG (`PERF`)

- [ ] **`PERF-01` `[P1]` Loại bỏ truy vấn DB trên mọi HTTP Request:**
  - `Program.cs` (`L142-L160`): `OnValidatePrincipal` gọi `dbCtx.Users.FindAsync(userId)` ở mọi request để đồng bộ `IsPro` -> chuyển sang cache ngắn hạn hoặc invalidation khi nâng/hạ gói Pro.
- [ ] **`PERF-02` `[P1]` Chống block Event Loop & Race Condition trong FastAPI:**
  - `AiMatchService/main.py` (`L50-L444`): Chuyển các endpoint nặng CPU (`embed`, `extract-pdf`, `fast-filter`, `hybrid-match`, `transcribe`) từ `async def` chạy đồng bộ sang `def` / `run_in_threadpool`; thêm `threading.Lock` cho `load_vector_assets` và `get_whisper_model`.
- [ ] **`PERF-03` `[P1]` Không xả VRAM Ollama toàn cục theo từng phiên người dùng:**
  - `Controllers/InterviewController.cs` (`L684, L694-L698, L1035`): Gỡ gọi `_ollamaService.UnloadModelAsync()` khi 1 người rời phòng phỏng vấn để không làm gián đoạn phiên của người dùng khác.
- [ ] **`PERF-04` `[P1]` Sửa lỗi Concurrency, Scoped Task, HttpClient & Background Service:**
  - Thay `_ = Task.Run(() => _emailService...)` với service `Scoped` (`AccountController`, `JobsController`, `ProExpirationService`) bằng Background Queue dùng `IServiceScopeFactory`.
  - Thay `new HttpClient()` trực tiếp (`SmartMatchController`, `ResumeController`, `InterviewController`) bằng `IHttpClientFactory`.
  - Tối ưu thời gian retry trong `Services/GeminiService.cs` (`L75-L132`) tránh treo request 75–120s.
  - Ghi file cache atomic/lock tại `Controllers/SmartMatchController.cs` (`L910`); lưu trạng thái từng bản ghi & hỗ trợ đa instance tại `Services/InterviewReminderBackgroundService.cs` (`L72-L169`).
- [ ] **`PERF-05` `[P2]` Tối ưu truy vấn, bộ nhớ & đăng nhập:**
  - Phân trang `JobsController.Index` (`L31-L39`); thống kê bằng SQL `Count/GroupBy` thay vì `ToListAsync()` tại `AdminController.cs` (`L143`); cache static `TikToken.EncodingForModel("gpt-4")` tại `AIController.cs` (`L801`); chuyển `GetLocationFromIPAsync` (`AccountController.cs:L1483-L1522`) sang chạy nền hoặc bỏ chặn đăng nhập.

---

## NHÓM 5 — TRIỂN KHAI & VẬN HÀNH (`OPS`)

- [ ] **`OPS-01` `[P1]` Gỡ lộ thông tin nhạy cảm & cấu hình cứng môi trường Dev:**
  - Xóa `Console.WriteLine($"Using Connection String: ...")` (`Program.cs:L30`); ẩn `ex.Message` nội bộ trước khi trả về client; giới hạn truy cập `/health` (`Program.cs:L432`).
  - Thống nhất cấu hình URL `127.0.0.1:8000` (`PythonAI:BaseUrl` vs `AiMatchService:BaseUrl`), `127.0.0.1:11434`, `UploadsFolder` (`C:\Uploads\DoAnWeb`); đổi `Directory.GetCurrentDirectory()` sang `IWebHostEnvironment.ContentRootPath`; xử lý TimeZone tương thích Linux/Windows (`JobsController.cs:L631`).
- [ ] **`OPS-02` `[P1]` Chặn Playwright tự cài đặt & chạy E2E trên Production:**
  - `Program.cs` (`L458-L471`) và `Controllers/AdminController.cs` (`L1031-L1182`): Chỉ kích hoạt tải Chromium nền và các endpoint chạy Playwright E2E khi `app.Environment.IsDevelopment()`.
- [ ] **`OPS-03` `[P2]` Dọn dẹp Caching, Logging, Mail & Dead Code:**
  - Không áp `Cache-Control: immutable` 1 năm cho `/avt` (`Program.cs:L375-L401`).
  - Chuẩn hóa `Console.WriteLine` sang `ILogger` (Serilog); nâng cấp `Services/EmailService.cs` sang MailKit; chuyển `Services/ProExpirationService.cs` sang `DateTime.UtcNow` + async; xử lý/dọn dead code `Services/MomoService.cs`.

---

## LỘ TRÌNH ĐỀ XUẤT TRIỂN KHAI THEO TỪNG NHÓM

1. **Đợt 1:** Nhóm **G1 (`SEC`)** — Vá toàn bộ lỗ hổng `[P0]` (PayOS, Company Takeover, IDOR, Upload/Download, Backdoor, CSRF, Encryption).
2. **Đợt 2:** Nhóm **G3 (`AI`)** — Khóa FastAPI nội bộ, gắn Rate Limit & Quota AI, sửa `TranslateCV` & `test_playground`.
3. **Đợt 3:** Nhóm **G2 (`BIZ`)** — Sửa lỗi nghiệp vụ (`SmartMatch`, `GetAvailableJobs`, `CanvasStudio`, `ApproveUpgrade`, Offer link, `LogExport`).
4. **Đợt 4:** Nhóm **G4 (`PERF`)** — Bỏ query DB mỗi request, fix FastAPI event loop, bỏ unload VRAM toàn cục, chuẩn hóa Email Queue & `IHttpClientFactory`.
5. **Đợt 5:** Nhóm **G5 (`OPS`)** — Cấu hình môi trường Production, tắt Playwright trên Prod, ẩn `ex.Message`, chuẩn hóa Logging & Caching.
