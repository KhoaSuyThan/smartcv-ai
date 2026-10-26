# Kế hoạch Chi tiết Giai đoạn 5 — Phát hành Tập JD Chuẩn hóa Mở rộng (V3 Release)

**Ngày lập:** 26/10/2026  
**Căn cứ kế hoạch cha:** `PLAN_TACH_VA_CHUAN_HOA_JD_CON.md`  
**Mục tiêu cốt lõi:** Tạo lập tệp dữ liệu chuẩn hóa chính thức `jd_normalized_approved_v3.json` từ baseline 40 JD (`jd_normalized_approved_v2.json`) và các JD con mở rộng đã được người dùng phê duyệt, sau khi hoàn tất quy trình đối soát khử trùng lặp (deduplication) nghiêm ngặt.  
**Ranh giới kỹ thuật:** Giai đoạn này chỉ thực hiện đóng gói, kiểm định và nghiệm thu dữ liệu; tuyệt đối không tự ý bóc tách các bài viết còn nằm trong hàng đợi mà chưa qua cổng phân tích.

---

## 0. Điều kiện Tiên quyết & Kiểm tra Đầu vào

Trước khi tiến hành đóng gói V3, toàn bộ các điều kiện sau bắt buộc phải được hoàn tất và đối soát:
1. **Trạng thái phê duyệt:**
   - Hoàn tất rà soát và ghi nhận quyết định duyệt cho **34 JD con thuộc Batch 01 Expansion Pilot** và **16 JD con thuộc nhánh Single-Detailed** (hiện 50 JD này đang mang trạng thái kỹ thuật `PILOT_NORMALIZED_READY_FOR_REVIEW`).
2. **Xử lý các bài viết Multi-section còn lại:**
   - Xử lý các batch multi-section kế tiếp theo kế hoạch, đặc biệt là bài `KHOACNTT_ART_0366` (*Viễn Thông Phương Nam 2018*) với 3 vị trí độc lập: *Kỹ thuật viên Onsite*, *Kỹ thuật viên Indoor*, và *Kỹ thuật viên Điều hành*.
3. **Quyết định đối soát trùng lặp (Deduplication Decision Matrix):**
   - Hoàn tất đối chiếu chéo giữa các JD mới với baseline 40 JD và giữa các batch với nhau.
   - Mỗi candidate bắt buộc phải có quyết định rõ ràng: `APPROVED`, `REJECTED`, `DUPLICATE`, hoặc `PENDING_REVIEW`.
4. **Đồng bộ hóa Hàng đợi (`section_splitter_expansion_queue_v1.json`):**
   - Cập nhật trạng thái cho **8 bài cha Batch 01**: chuyển từ `PENDING_SPLIT` sang `BATCH_01_PARSED` (ghi nhận đã sinh 34 candidate), ngăn chặn rủi ro xử lý lặp hoặc chạy lại splitter.
   - Cập nhật trạng thái cho **19 bài cha Single-Detailed**: 16 bài `SINGLE_PARSED_COMPLETED` và 3 bài `EXCLUDED_NO_INDEPENDENT_JD`.
   - Lưu ý phân định: Con số 127 multi-section và 19 single-detailed là **số lượng bài viết cha**, không phải số lượng JD con đưa vào V3.

---

## 1. Đóng Băng Baseline V2 (40 JD)

* **Xác nhận số lượng:** Kiểm tra bắt buộc tập dữ liệu baseline [Data/normalized/jd_normalized_approved_v2.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Data/normalized/jd_normalized_approved_v2.json) có đúng **40 ID duy nhất** (35 JD V1 + 5 JD con CMC Telecom).
* **Khóa chữ ký toàn vẹn:** Ghi nhận và đối soát mã băm SHA-256 của baseline V2 trước khi hợp nhất (`4854c7d332608e42e29cccc59d680f0cc3b899eb5837a1f3763c4017be0df1c1`).
* **Bảo toàn nguyên trạng:** Giữ nguyên vẹn 100% nội dung của 40 JD baseline; tuyệt đối không thêm lại 5 JD con CMC Telecom đã có trong baseline.

---

## 2. Bảng Kiểm Kê & Ma Trận Nguồn (Audit Inventory Matrix)

Xây dựng bảng kiểm kê chi tiết cho từng JD mới được đề xuất với đầy đủ 7 trường thông tin:

| Trường | Định dạng / Ý nghĩa |
| :--- | :--- |
| `jd_id` | Mã định danh con duy nhất (`JD_EXP_...` hoặc `JD_SIN_...`) |
| `parent_article_id` | Mã bài viết cha nguồn (`KHOACNTT_ART_XXXX`) |
| `role_title_original` | Chức danh nguyên văn từ bài viết nguồn (kể cả chữ in HOA) |
| `role_title_normalized` | Chức danh chuẩn hóa theo taxonomy chuẩn |
| `role_title_source_status` | Phân loại trạng thái nguồn: `SOURCE_EXACT`, `SYNTHESIZED_MULTI_ROLE`, `PROGRAM_TITLE_DERIVED`, `MULTI_ROLE_SUMMARY`, `INFERRED_FROM_DUTIES`, `ARTICLE_TITLE_ONLY` |
| `review_status` | Trạng thái rà soát hiện tại (`READY_FOR_REVIEW`, `APPROVED`, `REJECTED`) |
| `pii_mask_status` | Trạng thái kiểm toán PII (`PII_AUDITED_INTERNAL_ONLY`) |
| `duplicate_decision` | Quyết định trùng lặp: `UNIQUE`, `DUPLICATE_WITH_BASELINE`, `DUPLICATE_CROSS_BATCH` |
| `user_approval_decision` | Quyết định của người dùng/chủ nhiệm đề tài: `APPROVED`, `REJECTED`, `PENDING_REVIEW` |

> **Ràng buộc cứng:** Chỉ những bản ghi có `user_approval_decision: "APPROVED"`, đầy đủ provenance, không trùng lặp và đạt chuẩn an toàn PII mới được phép đưa vào danh sách phát hành V3. Các bản ghi `PENDING_REVIEW` tiếp tục nằm ngoài V3.

---

## 3. Quy Trình Hợp Nhất & Công Thức Quy Mô Tập Dữ Liệu V3

* **Công thức xác định quy mô:**
  $$\text{Số JD trong V3} = 40\text{ (Baseline V2)} + \text{Số JD mới được duyệt và không trùng lặp}$$
  *Không tự ý chốt cứng số lượng V3 trước khi hoàn tất ma trận review và deduplication.*
* **Nguyên tắc hợp nhất:**
  - Sao chép 40 JD baseline V2 sang bản dựng V3.
  - Nối tiếp các JD con mới thỏa mãn tiêu chí phê duyệt.
  - Tuyệt đối không tự động gộp (merge) hai JD chỉ vì trùng công ty hoặc trùng chức danh nếu chúng khác biệt về nội dung mô tả, thời điểm đăng tải hoặc bài nguồn.
  - Bảo toàn cờ huấn luyện: Không tự ý thay đổi `is_train_eligible` hàng loạt. Duy trì cờ `is_train_eligible: false` theo từng bản ghi để bảo đảm an toàn dữ liệu.

---

## 4. Bộ Tiêu Chuẩn Kiểm Định Bản Dựng V3 (Gate 5 Validation)

Trước khi nghiệm thu phát hành, bản dựng V3 phải vượt qua bộ kiểm thử tự động gồm 7 bài test:
1. **Duy nhất ID:** 100% ID trong V3 là duy nhất; tổng số bản ghi bằng đúng danh sách được duyệt.
2. **Khớp Baseline V2:** 40 bản ghi đầu tiên khớp từng byte/ký tự với baseline V2 (SHA-256 bất biến).
3. **Truy vết Nguồn (Provenance):** Mỗi JD mới liên kết chính xác về `parent_article_id`, `parent_content_hash`, và `parent_raw_text_sha256`.
4. **Khớp Nguyên Văn Spans:** 100% source spans (nhiệm vụ, yêu cầu, quyền lợi) và bằng chứng kỹ năng khớp nguyên văn từng ký tự trong bài thô.
5. **Kiểm Soát Quyền Truy Cập & PII:** Không có rò rỉ email/số điện thoại cá nhân trong các trường nội dung; gắn nhãn minh bạch `access_control: "INTERNAL_REVIEW_ONLY"`.
6. **Khử trùng Triệt để:** 100% bản ghi đưa vào V3 đều có `duplicate_decision: "UNIQUE"`; không lọt bất kỳ bản ghi chưa phân loại hoặc bị trùng lặp.
7. **Bảo tồn Cờ Huấn Luyện:** Trạng thái PII và cờ `is_train_eligible: false` được bảo toàn nguyên vẹn trên từng bản ghi.

---

## 5. Xuất Bản Manifest V3 & Báo Cáo Nghiệm Thu

* **Tệp Manifest V3 (`Data/normalized/jd_normalized_v3_manifest.json`):**
  - Ghi nhận mã băm SHA-256 của baseline V2, file raw/encoding, hàng đợi queue, các tệp batch đầu vào và tệp V3 phát hành.
  - Phiên bản schema và taxonomy.
  - Thống kê độc lập 5 chỉ số phân biệt rõ ràng:
    + Số bài viết cha đã xử lý (`parent_articles_processed`).
    + Số candidate con đã bóc tách (`child_candidates_generated`).
    + Số JD con được duyệt đưa vào V3 (`child_jds_approved`).
    + Số JD trùng lặp hoặc bị loại (`jds_duplicate_or_excluded`).
    + Số JD còn chờ review ngoài V3 (`jds_pending_review`).
* **Báo cáo Nghiệm thu Tổng kết Giai đoạn 5 (`Data/normalized/section_splitter_phase5_release_report_v1.md`).**

---

## 6. Tiêu Chí Nghiệm Thu (Exit Criteria)

Chỉ phát hành V3 khi:
- Baseline V2 bất biến 100%.
- Toàn bộ bản ghi mới đều có quyết định phê duyệt rõ ràng từ người dùng.
- Không còn bất kỳ bản ghi duplicate hoặc chưa phân loại nào lọt vào V3.
- Manifest V3 khớp chính xác với tất cả các artifacts thực tế.
- **Ranh giới an toàn:** Tuyệt đối không tạo file train JSONL hoặc bắt đầu huấn luyện AI trong giai đoạn này.
