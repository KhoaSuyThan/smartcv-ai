# Kế hoạch Triển khai Nhánh 20 Bài Tuyển dụng Đơn vị trí (Single-Detailed JD Pipeline)

**Ngày lập:** 26/10/2026  
**Căn cứ kế hoạch cha:** `PLAN_TACH_VA_CHUAN_HOA_JD_CON.md` (Giai đoạn 3 — Nhánh `SINGLE_DETAILED_JD`)  
**Tập dữ liệu đầu vào:** 20 bài viết phân loại `SINGLE_DETAILED_JD` từ `Data/processed/section_splitter_expansion_queue_v1.json` và bản thô UTF-8 `Data/jobs_khoacntt_hutech_v2.json`  
**Mục tiêu cốt lõi:** Xây dựng quy trình xử lý, bóc tách và chuẩn hóa chuyên dụng cho các bài tuyển dụng 1 vị trí (1 bài cha = 1 JD độc lập), bảo đảm tính toàn vẹn ngữ nghĩa, bằng chứng nguyên văn và kiểm soát an toàn dữ liệu.

---

## 1. Bối cảnh & Hiện trạng 20 Bài Viết Đơn vị trí

* **Quy mô hàng đợi:** Đúng **20 bài viết** (`KHOACNTT_ART_0004`, `0013`, `0091`, `0093`, `0104`, `0116`, `0118`, `0183`, `0215`, `0216`, `0220`, `0221`, `0222`, `0250`, `0259`, `0311`, `0366`, `0401`, `0407`, `0445`).
* **Đối chiếu Baseline Approved V2 (40 JD):** **100% (20/20) `possible_existing_jd: false`** (không trùng URL hoặc bài viết với tập baseline đã duyệt).
* **Đặc điểm cấu trúc văn bản:**
  - Độ dài bài viết: Từ **1.085 đến 4.849 ký tự**.
  - Các bài có cấu trúc 3 phần tiêu chuẩn (*Mô tả công việc / Yêu cầu ứng viên / Quyền lợi*): `ART_0004` (VNPT), `ART_0013` (VietJapan Partner), `ART_0091` (VietJapan Partner 2024), `ART_0093` (DXC), `ART_0104` (ĐH KHTN), `ART_0116` (Knowledge Edge), `ART_0215` (Tenda), `ART_0221` (Anh Quân Software), `ART_0222` (ĐH KHTN 2021), `ART_0259` (Liên Phát), `ART_0401` (vHost)...
  - Các bài dạng chương trình thực tập/đào tạo đặc thù: `ART_0445` (Birdy Program PSD), `ART_0311` (KMS Fresher), `ART_0216` (HUTECH Đào tạo khảo thí)... cần thẩm định điều kiện cấu trúc trước khi sinh JD.

---

## 2. Nguyên tắc Thiết kế & Ranh giới Kỹ thuật

1. **Bảo toàn Tính Bất biến:** Tuyệt đối không thay đổi `Data/jobs_khoacntt_hutech_v2.json`, `Data/normalized/jd_normalized_approved_v2.json` (baseline 40 JD).
2. **Không ép tạo JD với bài không đủ mô tả:** Với các bài chỉ giới thiệu sự kiện hoặc không có mô tả nhiệm vụ công việc độc lập, đánh dấu `NO_INDEPENDENT_JD` hoặc `REVIEW_REQUIRED`, không suy diễn nội dung.
3. **Phân loại Ngữ nghĩa Chính xác (Rút kinh nghiệm từ Batch 01):**
   - Không đẩy metadata (địa điểm, thời gian làm việc, số lượng, thu nhập) vào khối `responsibilities`.
   - Không đưa quyền lợi, cơ hội thăng tiến hoặc chương trình đào tạo vào khối `responsibilities`.
   - Kỹ năng bắt buộc (`required`) chỉ gán khi có bằng chứng rõ trong phần Yêu cầu; kỹ năng trong phần giới thiệu, định hướng hoặc đào tạo phải mang nhãn `unspecified` hoặc `preferred`.
4. **Không trùng lặp từ khóa con (Anti Sub-term Overlap):**
   - Áp dụng cơ chế Longest-Match-First để tránh việc một cụm từ dài (như "Microsoft Office") bị match trùng lặp từ khóa con ("office") làm khống `occurrences_in_text`.
   - Đảm bảo tính nhất quán: Nếu `occurrences_in_text > 1`, `all_evidence_spans` bắt buộc phải là danh sách các span độc nhất; nếu `occurrences_in_text == 1`, `all_evidence_spans` là `null`.
5. **Cờ Kiểm soát Dữ liệu Minh bạch:**
   - `access_control: "INTERNAL_REVIEW_ONLY"` (lưu trữ đối soát kỹ thuật nội bộ).
   - `is_train_eligible: false` (khóa cứng huấn luyện 100%).
   - `structure_confirmed_by_user: false` (chờ người dùng phê duyệt từng JD).
   - `pii_mask_status: "PII_AUDITED_INTERNAL_ONLY"` (phạm vi: quét regex email/phone cơ bản trong nội dung loại trừ lương).

---

## 3. Quy trình Triển khai 4 Bước Chi tiết

```mermaid
flowchart TD
    A["20 bài Single-Detailed Queue"] --> B["Bước 1: Khảo sát & Bóc tách Ranh giới Candidate"]
    B --> C{"Đủ điều kiện tạo JD?"}
    C -- "Không đủ mô tả" --> D["Ghi nhận NO_INDEPENDENT_JD / Audit Log"]
    C -- "Đủ cấu trúc" --> E["Bước 2: Phân loại Ngữ nghĩa Trường (Resp / Req / Ben)"]
    E --> F["Bước 3: Chuẩn hóa Taxonomy Kỹ năng & Khử Trùng Bằng Chứng"]
    F --> G["Bước 4: Kiểm định Validator Nghiêm ngặt (7 Tiêu chuẩn)"]
    G --> H["Xuất bản: single_detailed_batch_01_candidates.json & normalized_v1.json"]
    H --> I["Lập Báo cáo Kiểm định Audit Report Giai đoạn 3"]
```

### Bước 1: Khảo sát & Bóc tách Ranh giới Candidate (`single_detailed_candidates.json`)
* Cắt bỏ 100% footer bài viết (`1463...`, "Các tin khác", menu điều hướng, thông tin trường HUTECH).
* Xác định ranh giới bắt đầu (`span_start`) và kết thúc (`span_end`) của nội dung tuyển dụng thực tế.
* Lưu trữ `span_text`, mã băm nội dung cha `parent_content_hash`, SHA-256 văn bản thô `parent_raw_text_sha256`.
* Gán mã định danh duy nhất: `JD_SIN_KHOACNTT_ART_XXXX_01`.

### Bước 2: Phân loại Ngữ nghĩa Trường dữ liệu
* Bóc tách thông minh 3 khối:
  - Trách nhiệm (`responsibilities`): Nhiệm vụ công việc thực tế của nhân viên.
  - Yêu cầu (`requirements`): Điều kiện về trình độ, kỹ năng, ngoại ngữ, kinh nghiệm.
  - Chế độ đãi ngộ & Quyền lợi (`benefits`): Thu nhập, bảo hiểm, đào tạo, cơ hội phát triển.
* Bóc tách riêng metadata: `location`, `work_schedule`, `seniority_levels`, `experience_min_years`.

### Bước 3: Ánh xạ Taxonomy Kỹ năng & Rà soát PII
* Áp dụng từ điển kỹ năng chuẩn hóa `SKILL_TAXONOMY` (sắp xếp độ dài từ khóa giảm dần).
* Phân loại ngữ cảnh `requirement_type` (`required`, `preferred`, `unspecified`).
* Quét kiểm tra PII (email, điện thoại cá nhân) loại trừ định dạng lương tiền tệ (`\d{1,3}(?:\.\d{3})+\s*(?:-|đến)...`).

### Bước 4: Kiểm định Validator Nghiêm ngặt & Xuất bản Báo cáo
* Chạy bộ validator độc lập kiểm tra 7 tiêu chuẩn:
  1. 100% ID duy nhất tiền tố `JD_SIN_`.
  2. 100% source spans khớp nguyên văn trong `span_text`.
  3. $0 \le \text{span\_start} < \text{span\_end} \le \text{len(raw\_article\_text)}$.
  4. 0 lỗi sub-term overlap, không có kỹ năng nào `occ > 1` mà `all_evidence_spans: null`.
  5. 100% `is_train_eligible: false` và `structure_confirmed_by_user: false`.
  6. Không lẫn metadata hoặc quyền lợi vào responsibilities.
  7. Báo cáo Markdown đồng bộ 100% số liệu thực tế từ JSON.

---

## 4. Danh mục Tệp tin Đầu ra Dự kiến

1. **Candidates:** `Data/processed/single_detailed_batch_01_candidates.json`
2. **Normalized:** `Data/normalized/staging/single_detailed/single_detailed_batch_01_normalized_v1.json`
3. **Báo cáo Kiểm định:** `Data/normalized/history/reports/single_detailed_batch_01_audit_v1.md`
4. **Nhật ký:** Cập nhật `CHANGELOG.md` và `AI_USAGE_LOG.md`.

---

## 5. Kế hoạch Thực hiện

Sau khi bạn duyệt Kế hoạch này, tôi sẽ tiến hành:
1. Viết script phân tích và bóc tách ranh giới cho 20 bài `SINGLE_DETAILED_JD` $\rightarrow$ sinh tệp candidates.
2. Xây dựng pipeline parser ngữ nghĩa chuyên sâu và trích xuất taxonomy $\rightarrow$ sinh tệp normalized.
3. Chạy validator 7 tiêu chuẩn và xuất bản Báo cáo kiểm định để bạn và Codex nghiệm thu.
