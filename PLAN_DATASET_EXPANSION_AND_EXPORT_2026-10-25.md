# Kế hoạch hoàn thiện JD và tạo bản dữ liệu dùng trong dự án

**Ngày lập:** 25/10/2026  
**Thời điểm bắt đầu:** Sau khi hoàn tất và nghiệm thu các batch mở rộng Section Splitter trong `PLAN_SECTION_SPLITTER_EXPANSION_2026-10-25.md`.  
**Phạm vi được chọn:** (1) tìm thêm JD chuẩn hóa từ bài đơn vị trí và rà các nhóm classifier có thể bỏ sót section; (2) audit PII và tạo bản export phù hợp sử dụng trong dự án.  
**Ngoài phạm vi:** huấn luyện/fine-tune, tạo train/val/test, mở khóa `is_train_eligible`, crawl thêm website.

## Baseline và nguyên tắc

- Baseline hiện tại: `Data/normalized/jd_normalized_approved_v2.json` gồm 40 JD, trong đó 35 JD cũ và 5 JD con CMC. Người dùng đã rà nội dung 40 JD; không yêu cầu rà lại toàn bộ baseline.
- Corpus Khoa CNTT: 483 bài, gồm 20 `SINGLE_DETAILED_JD`, 127 `MULTI_JD_SECTIONED`, 206 `MULTI_ROLE_LIST_ONLY`, 127 `GENERAL_RECRUITMENT`, 3 `NON_RECRUITMENT`.
- Giữ nguyên raw, approved V1/V2 và các output Section Splitter. Tất cả kết quả tiếp theo được lưu thành file phiên bản mới.
- Không xem classifier label là quyết định cuối. Không sinh JD từ danh sách chức danh nếu không có nội dung nhiệm vụ/yêu cầu riêng.
- Tách rõ trạng thái duyệt nội dung, trạng thái PII, quyền truy cập và khả năng train. Một cờ không thay thế các cờ còn lại.

## Luồng tổng thể

```mermaid
flowchart LR
    A["Hoàn tất Section Splitter"] --> B["Xử lý 20 bài SINGLE_DETAILED_JD"]
    A --> C["Rà 333 bài LIST_ONLY / GENERAL"]
    B --> D["Khử trùng + chuẩn hóa + nghiệm thu"]
    C --> D
    D --> E["Audit PII và ghi nhận review baseline"]
    E --> F["Tạo export phù hợp sử dụng trong dự án"]
    F --> G["Validator + manifest + báo cáo"]
```

## Giai đoạn 1 — Xử lý 20 bài `SINGLE_DETAILED_JD`

1. Lập queue 20 `article_id` từ `khoacntt_article_classification_v1.json`; kiểm tra URL/hash và encoding với bản dẫn xuất Giai đoạn 2.
2. Đối chiếu mỗi bài với approved V1/V2, toàn bộ JD con mới và job cards theo URL, công ty, tiêu đề vai trò, hash/nội dung. Gắn `POSSIBLE_DUPLICATE` khi chưa chắc.
3. Với bài có đúng một vị trí và mô tả/yêu cầu riêng, trích title, responsibilities, requirements, preferred qualifications, benefits và trường khác khi có bằng chứng.
4. Ghi source spans, parent URL/content hash/raw-text SHA-256, classification reason và confidence.
5. Bài thiếu mô tả/yêu cầu cụ thể, chỉ có poster/contact hoặc có dấu hiệu nhiều vị trí phải chuyển sang review, không tự ép vào single JD.
6. Chuẩn hóa theo schema/taxonomy đang dùng; kỹ năng có nhãn canonical duy nhất mỗi JD và vẫn bảo toàn các evidence spans/occurrences.
7. Xuất candidates riêng, chờ review; không ghi trực tiếp vào approved V2.

**Đầu ra:** `single_detailed_jd_candidates_v1.json`, bảng đối soát duplicate và review queue.

**Cổng đạt:** 20/20 bài có kết quả rõ (candidate, duplicate, rejected hoặc review-required); không mất bài hoặc gán nội dung không có bằng chứng.

## Giai đoạn 2 — Rà bài có thể bị classifier bỏ sót

Phạm vi gồm **206 `MULTI_ROLE_LIST_ONLY` + 127 `GENERAL_RECRUITMENT` = 333 bài**. Đây là hàng đợi khảo sát, không phải 333 JD tiềm năng chắc chắn.

1. Quét lại cấu trúc văn bản Unicode bằng nhiều tín hiệu: heading chức danh, mẫu đánh số, dấu phân cách, các heading nhiệm vụ/yêu cầu/quyền lợi, lặp tiêu đề role và đoạn nội dung độc lập.
2. Ưu tiên bài có tín hiệu mâu thuẫn với nhãn hiện tại (nhiều role heading nhưng classifier nói list-only; có section nhiệm vụ/yêu cầu nhưng nói general). Ghi evidence snippets và lý do đưa vào review.
3. Tạo ba kết quả: `RECLASSIFY_TO_SECTIONED_CANDIDATE`, `CONFIRMED_LIST_ONLY_OR_GENERAL`, `MANUAL_REVIEW`.
4. Người dùng duyệt các trường hợp đề xuất phân loại lại và các mẫu khó; chỉ các bài có ranh giới và nội dung riêng mới chuyển sang Section Splitter.
5. Tách bài bị bỏ sót theo pipeline đã nghiệm thu: source spans, child IDs, shared context, footer removal, provenance/hash và dedup với V1/V2.
6. Không đặt ngưỡng độ dài hoặc số kỹ năng làm điều kiện duy nhất; độ dài chỉ là chỉ báo. Không có mô tả/yêu cầu riêng thì giữ ngoài tập JD.

**Đầu ra:** `classification_reaudit_v1.json`, danh sách reclassify/review và thống kê số bài chuyển nhãn.

**Cổng đạt:** mọi bài trong 333 có kết quả; mọi bài được đưa sang splitter có bằng chứng cụ thể; danh sách bị loại vẫn truy vết được.

## Giai đoạn 3 — Khử trùng, chuẩn hóa và nghiệm thu JD mới

1. Gộp candidates đã duyệt từ 20 bài single, các bài reclassify và các batch Section Splitter đã nghiệm thu vào một candidate pool phiên bản mới.
2. So trùng với 40 baseline hiện tại và giữa các candidate mới. Trùng cùng JD thì chỉ giữ một record canonical, lưu mọi source/evidence liên quan; cùng role nhưng khác thời điểm/nội dung có căn cứ thì giữ bản riêng.
3. Kiểm tra cấu trúc: role, seniority, responsibilities, requirements, benefits; các trường không rõ để null/review.
4. Chuẩn hóa skill theo taxonomy đã duyệt. Không suy diễn từ benefits, thương hiệu, lộ trình nghề nghiệp hoặc heading điều hướng. Lưu `required/preferred/unspecified` theo ngữ cảnh, không ép nhãn.
5. Rà mọi record có span sai, field trộn giữa hai role, duplicate kỹ năng canonical, skill không có evidence hoặc role không khớp nguồn; chuyển lỗi sang review queue.
6. Người dùng duyệt preview danh sách JD mới sau dedup; quyết định `APPROVE`, `REJECT`, `KEEP_REVIEW_REQUIRED` được lưu thành decision log.

**Đầu ra:** danh sách JD mới đã duyệt và candidate/review queue, tách riêng khỏi baseline.

## Giai đoạn 4 — Audit PII và trạng thái review

### Baseline 40 JD

1. Ghi nhận xác nhận của người dùng rằng nội dung 40 JD đã được rà.
2. Đối chiếu phạm vi rà trước đây với các trường PII cụ thể: email, phone, URL/liên hệ cá nhân, tên recruiter/người liên hệ và các định danh cá nhân trong nội dung.
3. Không bắt người dùng rà lại toàn bộ JD. Chỉ rà phần PII còn thiếu căn cứ nếu lần rà trước không bao gồm mục đó.
4. Cập nhật trạng thái PII trong bản dẫn xuất/decision log theo đúng phạm vi xác nhận; không sửa đè baseline V1/V2.

### JD mới

1. Chạy detector trên nội dung và metadata sẽ xuất; ghi số hit trước/sau masking.
2. Mask email, phone, recruiter/contact và URL liên hệ. Phân biệt URL nguồn dùng cho provenance với URL liên hệ trong nội dung.
3. Rà thủ công các hit mơ hồ, tên người và mẫu sau masking. Chỉ gắn `PII_AUDITED_VERIFIED` khi có xác nhận cho đúng trường.

**Đầu ra:** PII audit ledger theo JD/field, trạng thái PII và danh sách ngoại lệ.

**Cổng đạt:** không còn contact PII chưa xử lý trong các trường export; các trường metadata định danh được ghi rõ phạm vi lưu và quyền truy cập.

## Giai đoạn 5 — Tạo bản export dùng trong dự án

Tạo hai dạng đầu ra riêng để tránh trộn mục đích:

1. **Bản internal provenance:** giữ parent/article IDs, URL/hash nguồn, company gốc và evidence phục vụ kiểm toán; giới hạn quyền truy cập nội bộ.
2. **Bản project-use minimized:** giữ JD ID, role/title, seniority, nội dung đã chuẩn hóa, skills/evidence cần thiết và alias công ty nếu cần; bỏ `company_name`, URL nguồn, raw candidate text, recruiter/contact và mapping định danh không cần cho chức năng.

Các bước:

- Chốt trường cần cho ứng dụng SmartCV trước khi export; không mang toàn bộ metadata nội bộ sang bản runtime.
- Cấp version mới, ví dụ `jd_project_export_v1.json`, cùng schema, manifest, hash và bảng mapping ID nguồn không chứa PII.
- Gắn access class cho từng record hoặc manifest có ánh xạ record-level rõ ràng.
- Giữ trạng thái `is_train_eligible` theo quyết định hiện tại; plan này không bật/tắt cờ và không tạo train JSONL.

**Cổng đạt:** export chỉ chứa trường đã duyệt cho đúng mục tiêu; không còn URL/contact/company gốc ngoài phạm vi; record truy về provenance nội bộ bằng ID không lộ thông tin.

## Giai đoạn 6 — Kiểm định và tổng kết

Validator cuối kiểm tra:

1. ID duy nhất, schema hợp lệ, baseline 40 không bị sửa và mọi record mới có parent provenance.
2. Source spans và offset khớp đúng bản encoding đã chốt; kỹ năng gốc có bằng chứng; canonical skill không trùng trong cùng JD.
3. Duplicate decisions nhất quán; thống kê batch khớp file đầu ra.
4. PII audit status đúng phạm vi; quét lại toàn bộ field export; xác minh không còn contact PII.
5. Export project-use không chứa trường cấm; internal provenance giữ riêng.
6. Training flag không bị thay đổi ngoài yêu cầu rõ ràng.
7. Hash mọi đầu vào/đầu ra trong manifest; không lặp lại hash cũ trong báo cáo nếu file đã đổi.

**Báo cáo tổng kết cần có:** số bài xử lý theo từng nhóm; số candidate JD; số approved/rejected/pending/duplicate; số JD mới ròng sau khi trừ baseline; trạng thái PII; số trường export; hash và giới hạn sử dụng.

## Thứ tự triển khai

1. Hoàn tất plan mở rộng Section Splitter hiện tại.
2. Xử lý 20 bài `SINGLE_DETAILED_JD`.
3. Rà 333 bài `MULTI_ROLE_LIST_ONLY`/`GENERAL_RECRUITMENT` để tìm false negatives; chuyển ứng viên có bằng chứng sang splitter.
4. Dedup và người dùng duyệt JD mới.
5. Audit PII theo phạm vi đã xác nhận; tạo internal provenance và project-use export.
6. Chạy validator cuối, cập nhật manifest và báo cáo.

**Không thuộc plan này:** training/fine-tuning, bật `is_train_eligible`, tạo train/validation/test, crawl thêm nguồn hoặc ghi đè dữ liệu raw/approved hiện tại.
