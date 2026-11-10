# QUY ƯỚC ĐẶT TÊN NHÁNH GIT & COMMIT THEO JIRA CLOUD (SMARTCV)

Mỗi khi người dùng cung cấp hoặc nhắc đến mã Jira Issue thuộc dự án **SmartCV - AI** (Mã tiền tố: `SMARTCV-<Số>`):

---

## 1. Lệnh tạo & chuyển nhánh (Branch Naming)
* **Ngôn ngữ bắt buộc:** **Tiếng Anh ngắn gọn, rõ nghĩa** (kết hợp với tiền tố mã Jira `SMARTCV-<Số>`).
* **Cú pháp chuẩn:**
  ```bash
  git checkout -b SMARTCV-<Số>-<short-english-slug>
  ```
* **Ví dụ thực tế tương ứng với Jira Board SmartCV:**
  * `git checkout -b SMARTCV-8-cover-letter-schema`
  * `git checkout -b SMARTCV-9-generate-cover-letter`
  * `git checkout -b SMARTCV-10-cover-letter-editor-preview`
  * `git checkout -b SMARTCV-11-export-cover-letter-pdf`
  * `git checkout -b SMARTCV-14-ats-keyword-gap`
  * `git checkout -b SMARTCV-15-ai-bullet-polishing`
  * `git checkout -b SMARTCV-37-quiz-report-a4-pdf`
* **Nhánh chung kỹ thuật (nếu không gắn mã Jira):** Dùng tiếng Anh ngắn gọn (`main`, `dev`, `feat/voice-ai`, `fix/login-bug`).

---

## 2. Lệnh Commit (Commit Message)
* **Ngôn ngữ bắt buộc:** **100% Tiếng Việt có dấu**, rõ nghĩa, đi thẳng vào trọng tâm công việc kỹ thuật vừa thực hiện.
* **Cấu trúc thông điệp chuẩn Jira Cloud:**
  ```bash
  git commit -m "SMARTCV-<Số>: <Hành động cụ thể bằng tiếng Việt có dấu>"
  ```

**Ví dụ thực tế:**
* `git commit -m "SMARTCV-8: Thiết kế Schema CSDL & Entity CoverLetter"`
* `git commit -m "SMARTCV-9: Tích hợp Ollama sinh Cover Letter theo CV, JD và giọng văn"`
* `git commit -m "SMARTCV-10: Xây dựng giao diện soạn thảo & xem trước Cover Letter"`
* `git commit -m "SMARTCV-11: Xuất Cover Letter ra PDF A4 chuẩn in ấn"`
* `git commit -m "SMARTCV-37: Báo cáo Tổng kết Bài thi Trắc nghiệm & Xuất PDF A4 chuẩn in ấn"`
