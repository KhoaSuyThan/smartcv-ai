# 03. Luồng Doanh nghiệp & Giảng viên

> **Tệp mã nguồn tham chiếu:**  
> - Doanh nghiệp: `modules/enterprise/controllers/BaseEnterpriseController.php`, `DashboardController.php`, `CandidateController.php`, `SeminarController.php`.  
> - Giảng viên: `modules/teacher/controllers/BaseTeacherController.php`, `DashboardController.php`, `StudentController.php`.

---

## PHẦN A. LUỒNG DOANH NGHIỆP (`modules/enterprise`)

### A.1. Kiểm soát truy cập (`BaseEnterpriseController`)
- Bắt buộc `user.role === 'company'`.
- Bắt buộc tài khoản đã được gán `user.company_id > 0` và doanh nghiệp đó chưa bị xóa (`company.is_deleted = 0`).
- Tự động kiểm tra `hasOwnedSeminar(company_id)` qua bảng pivot `event_company` để ẩn/hiện menu Hội thảo trên thanh điều hướng.

### A.2. Tổng quan Doanh nghiệp (`GET /enterprise/dashboard`)
Hiển thị 2 cụm số liệu chỉ thuộc `company_id` của doanh nghiệp đang đăng nhập:
1. **Thống kê Ứng tuyển:**
   - Tổng lượt ứng tuyển (`COUNT(*)` trên `student_job`), số ứng viên duy nhất (`COUNT(DISTINCT user_id)`), lượt ứng tuyển hôm nay, số vị trí có ứng viên.
   - Top 6 vị trí có nhiều lượt nộp nhất (`topJobs`).
   - 8 hồ sơ ứng tuyển gần nhất (`recentApplications`).
2. **Thống kê Hội thảo phụ trách (nếu có gán trong `event_company`):**
   - Tổng hội thảo, số hội thảo sắp diễn ra / đã qua, tổng lượt đăng ký, tổng số câu hỏi, tỷ lệ sinh viên đặt câu hỏi (`question_rate %`), Top 5 hội thảo đông người đăng ký nhất.

### A.3. Quản lý Ứng viên & Tải CV (`modules/enterprise/controllers/CandidateController`)

```mermaid
flowchart LR
    Ent["HR Doanh nghiệp"] --> List["GET /enterprise/candidates<br/>Lọc Vị trí + Từ khóa (MSSV/Tên/Email)"]
    List --> Meta["POST update-meta<br/>Ghim ứng viên + Ghi chú nội bộ"]
    List --> ViewCV["GET /candidate/download-cv<br/>Xem PDF inline trên trình duyệt"]
    List --> Zip["POST bulk-download-cv<br/>Nén ZIP toàn bộ CV theo thư mục Vị trí"]
    List --> Xlsx["GET export<br/>Xuất Excel kèm Hyperlink CV & Ghi chú"]
```

Chi tiết từng chức năng:
1. **Danh sách ứng viên (`GET /enterprise/candidates`):**
   - Sắp xếp ưu tiên: ứng viên **được ghim** (`enterprise_is_pinned DESC`) → mới cập nhật ghi chú (`enterprise_note_updated_at DESC`) → mới ứng tuyển (`created_at DESC`).
   - Bộ lọc: theo **Vị trí tuyển dụng** (`job_title_id`) và **Từ khóa** tìm trên `username`, `fullname`, `email` của sinh viên.
   - Thống kê số lượt nộp trên từng vị trí (`statsPerJob`).
2. **Ghim & Ghi chú nội bộ (`POST /enterprise/candidate/update-meta?id=...`):**
   - Cập nhật `enterprise_is_pinned` (`0/1`), `enterprise_note` và `enterprise_note_updated_at` trên bản ghi `student_job` (kiểm tra đúng `company_id`).
   - *(Lưu ý: Ghi chú chỉ lưu nội bộ cho doanh nghiệp, sinh viên không nhìn thấy và không có trạng thái duyệt Đạt/Loại).*
3. **Tải hàng loạt CV nén ZIP (`POST /enterprise/candidate/bulk-download-cv`):**
   - HR chọn một hoặc nhiều `job_title_ids[]`.
   - Hệ thống gom tất cả file CV PDF thực tế tương ứng và đóng gói bằng `ZipArchive` theo cấu trúc thư mục:
     `<Tên_Vị_Trí>/<MSSV> - <Họ_Tên>.pdf`
   - Đặt cookie `download_token=done` để frontend tắt trạng thái loading khi tải xong, đồng thời tự động xóa file ZIP tạm sau khi gửi (`EVENT_AFTER_SEND`).
4. **Xuất Excel ứng viên (`GET /enterprise/candidate/export`):**
   - Xuất file `.xlsx` theo bộ lọc hiện tại gồm 11 cột: *STT, MSSV, Họ tên, Email, SĐT, Lớp, Ngành, Vị trí ứng tuyển, Ngày ứng tuyển, **Hyperlink tải CV**, Ghi chú doanh nghiệp*.

### A.4. Quản lý Hội thảo phụ trách (`modules/enterprise/controllers/SeminarController`)
- **Danh sách hội thảo (`GET /enterprise/seminars`):** Chỉ hiển thị các sự kiện thuộc `event_company` của doanh nghiệp. Lọc theo từ khóa và trạng thái thời gian (`all`, `upcoming`, `past`). Kèm thống kê lượt đăng ký và số câu hỏi cho từng hội thảo.
- **Danh sách sinh viên tham gia (`GET /enterprise/event-participants?id=...`):**
  - Đọc và giải nén mảng JSON `student_event.registrations` cho đúng `event_id` (kiểm tra quyền sở hữu qua `findOwnedEvent`).
  - Lọc đa tiêu chí: từ khóa, Lớp, Chuyên ngành, có đặt câu hỏi (`has_question`), có kỳ vọng (`has_expectation`), có link CV (`has_cv`); sắp xếp theo tên hoặc thời gian đăng ký.
- **Xuất Excel người tham gia (`GET /enterprise/export-event-participants?id=...`):** Xuất 11 cột thông tin sinh viên + câu hỏi + kỳ vọng + link CV + thời gian đăng ký.

---

## PHẦN B. LUỒNG GIẢNG VIÊN (`modules/teacher`)

### B.1. Kiểm soát truy cập (`BaseTeacherController`)
- Bắt buộc `user.role === 'teacher'`.
- Mọi truy vấn chỉ giới hạn trong tập MSSV được Admin phân công cho giảng viên đó trong bảng `teacher_student` (`teacher_id = Yii::$app->user->id`).
- **Cơ chế phân giải thông tin sinh viên (`TeacherStudent::getStudentInfo()`):**
  - Ưu tiên lấy hồ sơ từ bảng `user` của JobFair (nếu SV đã tạo tài khoản).
  - Fallback sang tra cứu `OjService` (`db_oj`) nếu SV chưa đăng ký tài khoản JobFair (cho phép giảng viên vẫn xem được họ tên/lớp/email ngay cả khi SV chưa lên hệ thống).

### B.2. Tổng quan Giảng viên (`GET /teacher/dashboard`)
- **4 chỉ số tổng quan:**
  1. Tổng số sinh viên được phân công hướng dẫn.
  2. Số sinh viên đã đăng ký tài khoản trên hệ thống.
  3. Số sinh viên đã đăng ký ít nhất 1 hội thảo.
  4. Tổng lượt ứng tuyển việc làm của nhóm sinh viên hướng dẫn.
- **Dòng thời gian hoạt động gần nhất (Recent Activities — 12 mục mới nhất):**
  - Gom 3 loại hoạt động từ nhóm SV hướng dẫn: **Đăng ký hội thảo** (`event`), **Ứng tuyển việc làm** (`job`), **Cập nhật CV** (`cv`).
  - Hỗ trợ lọc theo từng sinh viên (`activity_student`) và theo loại hoạt động (`activity_type`).

### B.3. Quản lý Sinh viên hướng dẫn & Theo dõi CV (`modules/teacher/controllers/StudentController`)

```mermaid
flowchart TD
    GV["Giảng viên"] --> List["GET /teacher/students<br/>Lọc: Từ khóa / Tài khoản / Hội thảo / Ứng tuyển"]
    GV --> CVTab["GET /teacher/students/cv<br/>Lọc: Đã nộp CV / Chưa nộp CV"]
    List --> Detail["GET /teacher/student/detail?code=MSSV<br/>Xem hồ sơ + Hội thảo + Đơn ứng tuyển"]
    Detail --> Note["POST update-note (AJAX)<br/>Lưu ghi chú theo dõi"]
    CVTab --> ViewCV["GET /candidate/cv?user_id=...<br/>Xem CV sinh viên (Read-Only)"]
    List --> Export["GET /teacher/students/export<br/>Xuất báo cáo Excel 10 cột"]
```

Chi tiết từng chức năng:
1. **Danh sách sinh viên (`GET /teacher/students`):**
   - Bộ lọc: Từ khóa (MSSV/ghi chú), Trạng thái tài khoản (`registered` / `unregistered`), Hội thảo đã đăng ký (`seminar_id`), Trạng thái ứng tuyển (`has` / `none`).
   - **Sắp xếp chuẩn tiếng Việt (`buildVietnameseNameSortKey`):** Chuyển không dấu và đảo thứ tự từ để sắp xếp đúng chuẩn **Tên → Tên lót → Họ**.
   - Hiển thị kèm số hội thảo, số đơn ứng tuyển và số CV của từng sinh viên.
2. **Theo dõi tình trạng CV (`GET /teacher/students/cv`):**
   - Chuyên trang kiểm tra tiến độ nộp CV của nhóm SV hướng dẫn; lọc theo từ khóa và trạng thái CV (`has`: đã có CV / `none`: chưa nộp CV).
   - Cho phép bấm mở trang xem CV ở chế độ **chỉ đọc** (`/candidate/cv?user_id=...`, được bảo vệ bởi `CandidateController::canViewStudentCv`).
3. **Chi tiết 1 sinh viên (`GET /teacher/student/detail?code=<MSSV>`):**
   - Hiển thị hồ sơ cá nhân, danh sách hội thảo đã đăng ký (kèm câu hỏi đã gửi) và toàn bộ lượt ứng tuyển việc làm (kèm link xem CV đã dùng).
4. **Cập nhật ghi chú theo dõi (`POST /teacher/student/update-note?id=...`):** Lưu cột `teacher_student.note` qua AJAX.
5. **Xuất báo cáo Excel (`GET /teacher/students/export`):** Xuất file `danh_sach_sv_<teacher>_<YYYYMMDD>.xlsx` gồm 10 cột: *MSSV, Họ tên, Lớp, Ngành, Email, Điện thoại, Trạng thái tài khoản, Số sự kiện, Số việc ứng tuyển, Ghi chú*.
