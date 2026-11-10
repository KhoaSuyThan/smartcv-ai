---
name: jira-git
description: Hướng dẫn đặt tên nhánh Git bằng tiếng Anh ngắn gọn và thông điệp commit bằng tiếng Việt có dấu chuẩn mã Jira SMARTCV.
---

# Kỹ năng Quản lý Git & Jira (`jira-git`)

Kỹ năng này áp dụng mỗi khi người dùng cung cấp hoặc làm việc với Jira Issue thuộc Board **SmartCV - AI** (Mã tiền tố: `SMARTCV-`).

## 1. Quy tắc Đặt tên Nhánh (Branch Naming)
Mọi nhánh làm việc cho một tính năng, sửa lỗi hoặc nghiên cứu đều dùng **tiếng Anh ngắn gọn**, phân tách bằng dấu gạch ngang và gắn với mã Jira Story / Task của dự án:

* **Cú pháp chuẩn:** `SMARTCV-<Mã-Jira>-<short-english-slug>`
* **Quy tắc:**
  * Bắt đầu bằng mã Jira `SMARTCV-<Số>-`.
  * Slug bằng **tiếng Anh ngắn gọn, viết thường**, phân tách bằng dấu gạch ngang `-`.
  * Không thêm tiền tố `feat/`, `fix/` khi đã có mã Jira.
* **Ví dụ thực tế từ Jira Board SmartCV:**
  * `SMARTCV-8-cover-letter-schema`
  * `SMARTCV-9-generate-cover-letter`
  * `SMARTCV-10-cover-letter-editor-preview`
  * `SMARTCV-11-export-cover-letter-pdf`
  * `SMARTCV-14-ats-keyword-gap`
  * `SMARTCV-15-ai-bullet-polishing`
  * `SMARTCV-37-quiz-report-a4-pdf`
* **Nhánh chung (nếu không có mã Jira):** Dùng tiếng Anh ngắn gọn (`main`, `dev`, `feat/voice-ai`, `fix/login-bug`).

## 2. Quy tắc Viết Commit (Commit Message)
* **Ngôn ngữ bắt buộc:** **100% Tiếng Việt có dấu**, rõ nghĩa, đi thẳng vào trọng tâm công việc, không viết chung chung.
* **Cấu trúc thông điệp commit:**
  ```text
  SMARTCV-<Mã-Jira>: <Hành động cụ thể bằng tiếng Việt có dấu>
  ```
* **Ví dụ chuẩn:**
  * `git commit -m "SMARTCV-8: Thiết kế Schema CSDL & Entity CoverLetter"`
  * `git commit -m "SMARTCV-9: Tích hợp Ollama sinh Cover Letter theo CV, JD và giọng văn"`
  * `git commit -m "SMARTCV-10: Xây dựng giao diện soạn thảo & xem trước Cover Letter đồng bộ"`
  * `git commit -m "SMARTCV-11: Xuất Cover Letter ra PDF A4 chuẩn in ấn"`
  * `git commit -m "SMARTCV-37: Báo cáo Tổng kết Bài thi Trắc nghiệm & Xuất PDF A4 chuẩn in ấn"`

## 3. Quy trình Thao tác Git an toàn
1. **Kiểm tra trạng thái:** Luôn kiểm tra `git status` trước khi gợi ý lệnh commit hoặc checkout.
2. **Không tự ý commit:** Tuyệt đối để người dùng tự review và gõ lệnh commit trên terminal.
3. **Độc lập nhánh:** Khi chuyển sang nhiệm vụ mới, hướng dẫn người dùng checkout từ nhánh chính (`main` hoặc `dev`) để tránh mang rác từ nhánh cũ.
