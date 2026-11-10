---
name: db-sync
description: Hướng dẫn quản trị schema, đồng bộ script SQL tại DtbDoAnCS và seeding tự động trong Program.cs cho dự án SmartCV.
---

# Kỹ năng Quản trị & Đồng bộ CSDL SmartCV (`db-sync`)

Áp dụng khi cần thiết kế schema mới, bổ sung bảng/cột hoặc đồng bộ dữ liệu cho SmartCV (ví dụ: `CoverLetter`, `SavedJobs`, `QuizResults`).

## 1. Nguyên tắc An toàn CSDL Bắt buộc
* **Xin phép người dùng trước khi sửa:** Bất kỳ thay đổi cấu trúc bảng, cột, khóa ngoại hoặc index nào **BẮT BUỘC** phải có kế hoạch (Plan) và được người dùng xác nhận bằng văn bản trước khi thực thi.
* **Không làm mất dữ liệu hiện có:** Ưu tiên dùng cú pháp an toàn, kiểm tra tồn tại:
  ```sql
  IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CoverLetters')
  BEGIN
      -- Tạo bảng
  END
  ```
  ```sql
  IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'TargetRole')
  BEGIN
      ALTER TABLE Users ADD TargetRole NVARCHAR(255) NULL;
  END
  ```

## 2. Quy trình Đồng bộ 4 Bước
Mỗi khi thêm thực thể mới hoặc sửa đổi cấu trúc CSDL:
1. **Bước 1 - Tạo/Sửa Model C# (`Models/`):**
   * Định nghĩa thuộc tính, kiểu dữ liệu, các ràng buộc DataAnnotations (`[Key]`, `[Required]`, `[StringLength]`, `[ForeignKey]`).
2. **Bước 2 - Đăng ký vào DbContext (`Data/AppDbContext.cs`):**
   * Thêm thuộc tính `DbSet<TEntity>` vào `AppDbContext`.
   * Cấu hình quan hệ (Fluent API trong `OnModelCreating`) nếu có quan hệ khóa ngoại phức tạp hoặc xóa phân tầng (`Cascade/Restrict`).
3. **Bước 3 - Cập nhật Script SQL trong `DtbDoAnCS/`:**
   * Viết script SQL tương ứng lưu vào thư mục `DtbDoAnCS/`.
   * Đảm bảo script có thể chạy độc lập trên SQL Server Management Studio (SSMS) mà không gây lỗi.
4. **Bước 4 - Cập nhật Logic Seeding Tự động (`Program.cs`):**
   * Bổ sung logic khởi tạo dữ liệu mẫu trong khối `using (var scope = app.Services.CreateScope())` tại `Program.cs`.
   * Đảm bảo hệ thống tự động sinh dữ liệu khởi động khi clone sang máy tính mới mà không cần can thiệp thủ công.

## 3. Thứ tự Phụ thuộc Khóa ngoại (FK Hierarchy)
Khi viết script khởi tạo hoặc seeding, luôn tuân theo thứ tự phân cấp bảng:
1. `Users`, `Roles` (Bảng người dùng cốt lõi).
2. `Resumes` / `CVs` (Hồ sơ ứng viên thuộc User).
3. `JobPostings` (Tin tuyển dụng của nhà tuyển dụng).
4. `SavedJobs`, `JobApplications` (Bảng liên kết User - Job).
5. `CoverLetters` (Thư xin việc liên kết User, Resume, Job).
6. `InterviewSessions`, `PracticeChatLogs`, `QuizResults` (Dữ liệu phỏng vấn & trắc nghiệm AI).
