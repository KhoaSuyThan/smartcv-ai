---
name: quality-gate
description: Quy trình kiểm soát chất lượng, tự động kiểm tra biên dịch .NET/Vue, cập nhật CHANGELOG và ghi nhật ký AI_USAGE_LOG trước khi bàn giao.
---

# Kỹ năng Kiểm soát Chất lượng & Bàn giao (`quality-gate`)

Kỹ năng này bắt buộc kích hoạt trước khi kết thúc bất kỳ lượt chỉnh sửa mã nguồn nào trên dự án SmartCV.

## 1. Các bước Kiểm tra Tự động Bắt buộc
1. **Kiểm tra Biên dịch Backend (.NET Core / C#):**
   * Chạy lệnh kiểm tra cú pháp và build: `dotnet build --no-incremental` (hoặc `dotnet build`).
   * **Lưu ý khóa file:** Nếu người dùng đang chạy `dotnet run` ở terminal khác, file `bin/Debug/net10.0/DoAnCS.exe` có thể bị lock. Thông báo cho người dùng dừng dev server tạm thời hoặc kiểm tra qua cú pháp không khóa.
   * Tiêu chuẩn đạt: `0 Error(s)`.
2. **Kiểm tra Biên dịch Frontend (Vue 3 / Vite - `CVBuilderApp`):**
   * Chạy lệnh: `npm --prefix CVBuilderApp run build`.
   * Tiêu chuẩn đạt: Đóng gói thành công, không phát sinh lỗi cú pháp hay thiếu import component.
3. **Kiểm tra Kiểm thử Chủ động (Active Testing):**
   * Xác minh luồng dữ liệu hoặc kiểm tra phản hồi API/Controller liên quan đến tính năng vừa thay đổi.

## 2. Quy tắc Cập nhật `CHANGELOG.md`
* Luôn cập nhật tóm tắt các thay đổi vào file `CHANGELOG.md` tại thư mục gốc.
* **Quy tắc 1 ngày 1 mục:** Mỗi ngày làm việc chỉ duy trì **duy nhất 1 heading `## [YYYY-MM-DD]`**. Nếu ngày đó đã có mục thì chỉ gộp/bổ sung các bullet points vào mục của ngày đó, không tạo thêm heading ngày trùng lặp.
* **Vị trí bắt buộc:** Chèn nội dung mới nhất ngay bên dưới dòng thứ 7 (ngay sau dấu phân cách `---`).
* **Định dạng tiêu đề:** `## [YYYY-MM-DD] - <Tiêu đề ngắn gọn bằng Tiếng Việt>`.
* **Nội dung:** Ngắn gọn, súc tích, đi thẳng vào cốt lõi thay đổi kỹ thuật.

## 3. Quy tắc Cập nhật Nhật ký `AI_USAGE_LOG.md`
* Bắt buộc cập nhật mỗi phiên làm việc để đảm bảo tính minh bạch học thuật.
* Duy trì chuẩn 5 cột:
  ```text
  | Thời gian | AI | Nội dung yêu cầu | AI tạo ra | Sinh viên xử lý |
  ```
* Cột *Sinh viên xử lý* phải nêu rõ vai trò kiểm tra, đánh giá, kiểm thử thực tế và nắm vững bản chất kỹ thuật của sinh viên.

## 4. Bàn giao & Minh chứng
* Trình bày minh chứng rõ ràng: kết quả build pass, file đã thay đổi, các điểm cốt lõi kỹ thuật.
* Cung cấp gợi ý lệnh Git (nhánh & commit) theo chuẩn `SMARTCV-<Số>` đã hoàn thành.
