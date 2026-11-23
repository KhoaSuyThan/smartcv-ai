# KẾ HOẠCH HIỆU CHỈNH TOÀN DIỆN BỘ BÓC TÁCH & CHUẨN HÓA KHO 333 BÀI JD
**Ngày lập:** 26/10/2026  
**Mục tiêu:** Khắc phục triệt để 4 lỗi phản biện của người dùng trên tập 346 bài True Backlog:
1. Nhận diện chuẩn xác chức danh thực tế (`role_title_original`), chấm dứt việc lấy tiêu đề bài viết làm chức danh.
2. Tách ranh giới từng vị trí độc lập đối với bài có nhiều vị trí (Multi-position sectioning) thay vì gộp chung vào một JD.
3. Cắt bỏ triệt để Footer CMS (`Mã bài viết`, `Các tin khác`, `Xem tất cả`) không để lọt vào nội dung hay benefits.
4. Lấy nguồn từ văn bản sạch UTF-8 (`khoacntt_articles_encoding_v1.json`), định dạng 100% đúng Schema V3 (mảng `{ text, source_span }`, `source_spans`, `pii_mask_status`).

---

## 1. NGUYÊN NHÂN GỐC RỄ CỦA 4 VẤN ĐỀ
1. **Sao chép chức danh từ bài viết (86/105):** Script cũ dùng fallback `article['article_title']` khi không tìm thấy heading h1 riêng, làm tiêu đề thông báo tuyển dụng của công ty bị gán thành chức danh.
2. **Lẫn Footer & Liên kết ngoài (80/105):** Script cũ chưa có bước tiền xử lý cắt bỏ khối footer CMS HUTECH (`\d{7,10}\n\nCác tin khác...`), dẫn tới khối này bị gom vào `benefits` của vị trí cuối cùng.
3. **Lệch Schema V3:** Trách nhiệm/yêu cầu/quyền lợi bị lưu dạng mảng chuỗi đơn thuần (`string[]`), thiếu cấu trúc `{ text, source_span: text }` và thiếu `pii_mask_status`, `source_spans`.
4. **Encoding Mojibake:** Đã lấy nhầm nguồn raw v2 gốc thay vì bản đã khôi phục UTF-8 tại `Data/processed/khoacntt_articles_encoding_v1.json`.

---

## 2. QUY TRÌNH KỸ THUẬT HIỆU CHỈNH (6 BƯỚC)

### Bước 1: Khảo sát & Phân tích Ranh giới Vị trí Tuyển dụng
- Đọc dữ liệu từ `Data/processed/khoacntt_articles_encoding_v1.json` (đã khôi phục sạch 100% UTF-8).
- Nạp danh sách 346 bài True Backlog từ `Data/processed/backlog_true_unprocessed_manifest_v1.json`.
- Nhận diện tiêu đề vị trí việc làm (Role Heading Patterns):
  - Dạng in hoa nổi bật: `THỰC TẬP SINH PG/DEVELOPER`, `NETWORK ENGINEER`, `CUSTOMER SERVICE`
  - Dạng tiền tố: `Vị trí: ...`, `VỊ TRÍ QUẢN LÝ KHU VỰC`, `Chức danh: ...`, `1. Vị trí kỹ thuật...`
  - Dạng số thứ tự: `1. ...`, `I. ...`, `Vị trí 1: ...`
- Tách bài viết thành các phân đoạn candidate độc lập nếu có $\ge 2$ vị trí; nếu bài chỉ có 1 vị trí thì trích xuất đúng tên vị trí đó.

### Bước 2: Bộ Lọc & Cắt Bỏ Footer CMS Triệt Để
- Viết hàm `strip_cms_footer(raw_text)`:
  - Cắt bỏ phần từ mã số bài viết CMS (7-10 chữ số) hoặc từ cụm "Các tin khác", "Tin liên quan", "Xem tất cả" về sau.
  - Cắt bỏ các thông tin liên hệ, nộp hồ sơ ở cuối bài để không lọt vào nội dung mô tả công việc hay quyền lợi.

### Bước 3: Trích Xuất Cấu Trúc Khối Nội Dung Của Từng Vị Trí
- Cho mỗi vị trí được bóc tách:
  - `role_title_original`: Lấy đúng chuỗi tên vị trí trong bài viết (chữ in hoa hoặc title case thực tế).
  - `responsibilities`: Các mục mô tả công việc, nhiệm vụ (object `{ text, source_span }`).
  - `requirements`: Các mục yêu cầu công việc, kỹ năng, chuyên môn, kinh nghiệm (object `{ text, source_span }`).
  - `benefits`: Các mục quyền lợi, chế độ đãi ngộ (object `{ text, source_span }`).
  - Phân loại rõ ràng: Không cho tiêu đề vị trí khác hoặc danh sách liên kết lọt vào benefits.

### Bước 4: Chuẩn Hóa Schema V3 & Khử Định Danh Nội Bộ
- Chuẩn hóa theo Schema V3 chuẩn:
  - `jd_id`: `JD_BCK_KHOACNTT_ART_XXXX_YY`
  - `role_title_normalized`: Ánh xạ sang canonical taxonomy IT.
  - `seniority_levels`: Entry / Junior / Mid / Senior / Lead.
  - `experience_min_years`: Trích xuất số năm thực tế; nếu không nêu thì để `null`.
  - `pii_mask_status`: `PII_AUDITED_INTERNAL_ONLY` kèm `pii_audit_metrics`.
  - `source_spans`: Ghi nhận span của role_title, responsibilities, requirements, benefits.
  - `skills_normalized`: Trích xuất kỹ năng có bằng chứng khớp trường nguồn.

### Bước 5: Kiểm Định Nghiêm Ngặt Bằng Validator
- Kiểm tra 8 tiêu chí kiểm định:
  1. 0 bản ghi có `role_title_original` trùng `article_title`.
  2. 0 bản ghi chứa chuỗi "Các tin khác", "Tin liên quan", mã số bài viết CMS trong `responsibilities`, `requirements`, `benefits`.
  3. 100% bản ghi tuân thủ Schema V3 (`responsibilities` là `{ text, source_span }`).
  4. 100% bằng chứng kỹ năng khớp nguồn.
  5. 100% ID độc nhất, không trùng Baseline 188 JD.
  6. 0 lỗi rò rỉ email/phone trong các trường nội dung.
  7. 100% `access_control: "INTERNAL_REVIEW_ONLY"` và `review_status: "PENDING_REVIEW"`, `is_train_eligible: false`.
  8. Khôi phục UTF-8 hoàn chỉnh (0 lỗi Mojibake).

### Bước 6: Xuất Bản Dữ Liệu & Cập Nhật Báo Cáo
- Xuất file `Data/normalized/backlog_candidates_normalized_v2.json`.
- Xuất manifest loại trừ an toàn cập nhật `backlog_excluded_articles_manifest_v2.json`.
- Cập nhật Báo cáo nghiệm thu `Data/normalized/backlog_333_audit_and_harvest_report_v2.md`.
- Chạy `dotnet build -t:Compile` kiểm tra an toàn.
