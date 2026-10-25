# Kế hoạch khảo sát dữ liệu và triển khai Section Splitter

**Ngày cập nhật:** 25/10/2026  
**Phạm vi:** Khảo sát 483 bài trong `Data/jobs_khoacntt_hutech_v2.json`, khắc phục encoding trên bản dẫn xuất, phân loại bài viết, thí điểm rồi mới mở rộng tách JD.  
**Trạng thái:** Chỉ là kế hoạch; chưa chạy xử lý hàng loạt, chưa sửa raw, chưa chuẩn hóa toàn bộ và chưa huấn luyện mô hình.

## Mục tiêu và nguyên tắc

- Tận dụng kho 483 bài để tìm các mô tả tuyển dụng chi tiết có thể tách thành JD độc lập, đồng thời giữ nguyên 35 JD đã nghiệm thu ở V1.
- Xem `Data/jobs_khoacntt_hutech_v2.json` là raw bất biến. Mọi hiệu chỉnh encoding, làm sạch, phân loại và phân đoạn phải xuất thành tệp phiên bản mới.
- Không coi 483 bài viết là 483 JD. Kho có thể chứa tin tuyển dụng, bài gộp nhiều vị trí, bài chỉ liệt kê, bài sự kiện/hợp tác và nội dung khác.
- Không tự suy diễn nội dung thiếu. Bản ghi không đủ căn cứ phải được giữ trong nhóm review/loại khỏi tập JD sử dụng được.
- `is_train_eligible` tiếp tục là `false`; kế hoạch này không tạo dữ liệu huấn luyện.

## Sơ đồ 6 giai đoạn

```mermaid
flowchart LR
    A["1. Đóng băng và kiểm kê raw"] --> B["2. Kiểm tra, sửa encoding trên bản dẫn xuất"]
    B --> C{"Cổng encoding đạt?"}
    C -- "Không" --> B
    C -- "Có" --> D["3. Phân loại 483 bài theo cấu trúc"]
    D --> E["4. Thí điểm Section Splitter trên bài rõ cấu trúc"]
    E --> F["5. Review, chuẩn hóa và kiểm định JD con"]
    F --> G["6. Xuất phiên bản dataset và báo cáo"]
    A -. "không chỉnh sửa" .-> R[("Raw v2 bất biến")]
```

## Giai đoạn 1 — Đóng băng và kiểm kê raw

1. Đọc raw ở chế độ chỉ đọc; xác nhận JSON hợp lệ, số lượng 483, `record_id`/URL duy nhất, các trường bắt buộc và kích thước văn bản.
2. Tính SHA-256 của raw v2 và ghi vào manifest đầu vào; lưu riêng hash của raw cũ để xác nhận không bị thay đổi.
3. Đối chiếu 120 bản ghi đầu với `Data/jobs_khoacntt_hutech.json`; không ghi ngược vào một trong hai tệp.
4. Ghi lại schema, nguồn crawl, phạm vi trang, thời điểm crawl nếu có, số URL lỗi/trùng và trường thiếu. Phân biệt số liệu có bằng chứng với thông tin chỉ được nêu trong báo cáo crawl.

**Đầu ra dự kiến:** manifest kiểm kê riêng, ví dụ `Data/raw/section_splitter_input_manifest_v1.json`.

**Cổng đạt:** raw parse được; hash và số lượng được ghi; không có thao tác ghi lên raw.

## Giai đoạn 2 — Kiểm tra và khắc phục encoding trên bản dẫn xuất

Đây là cổng bắt buộc trước phân loại nội dung hoặc chạy splitter. Dữ liệu v2 đã có dấu hiệu mojibake ở một phần bài mới; không được tiếp tục coi văn bản lỗi là nguồn để tách JD.

1. Quét riêng `article_title`, `raw_article_text` và `job_description_processed`; thống kê số bản ghi/ngưỡng nghi vấn theo từng trường, không chỉ dựa vào banner cảnh báo của editor.
2. Lấy mẫu các bài nghi lỗi và bài không nghi lỗi; so sánh với trang nguồn hoặc bản crawl/HTML còn lưu nếu có để xác định chuỗi byte bị giải mã sai ở bước nào.
3. Thử khôi phục encoding trên bản sao với quy tắc có thể giải thích và kiểm chứng. Không áp dụng chuyển mã hàng loạt chỉ vì regex phát hiện `Ã`, `á»`, `áº`.
4. Nếu không thể khôi phục chắc chắn từ chuỗi hiện có, đánh dấu bản ghi `ENCODING_UNRECOVERABLE` và đề xuất crawl lại có kiểm soát cho đúng URL; không bịa hoặc tự sửa chữ theo phỏng đoán.
5. Lưu kết quả đã hiệu chỉnh vào phiên bản mới, ví dụ `Data/processed/khoacntt_articles_encoding_v1.json`; kèm `encoding_status`, phương pháp, hash nguồn và trạng thái review. Raw v2 không bị ghi đè.
6. **Rà soát thủ công:** người dùng xác nhận đã tự kiểm tra các mẫu encoding đại diện. Phần rà thủ công này được xem là hoàn tất; không yêu cầu chạy lại. Nếu cần hồ sơ kiểm toán, ghi nhận phạm vi mẫu và kết luận vào báo cáo thực thi.

**Đầu ra dự kiến:** bản dẫn xuất có văn bản Unicode đọc được và báo cáo encoding theo từng bản ghi. Rà soát mẫu thủ công đã được người dùng xác nhận hoàn tất.

**Cổng đạt:** kiểm tra tự động không còn dấu hiệu mojibake đã biết; người dùng đã rà thủ công mẫu đại diện; không còn bản ghi `PENDING_ENCODING` được đưa sang giai đoạn 3. Bản ghi không khôi phục chắc chắn phải được cách ly. Tỷ lệ sửa thành công phải được báo cáo, không đặt mặc định 100%.

## Giai đoạn 3 — Phân loại cấu trúc toàn bộ 483 bài

Phân loại trên Article, không nhân bản theo JobCard. Một bài có thể sinh nhiều JD; quan hệ cha–con phải được giữ lại.

Nhãn phân loại tối thiểu:

- `SINGLE_DETAILED_JD`: một vị trí với mô tả/yêu cầu riêng.
- `MULTI_JD_SECTIONED`: nhiều vị trí, mỗi vị trí có section hoặc ranh giới và nội dung riêng.
- `MULTI_ROLE_LIST_ONLY`: chỉ liệt kê nhiều chức danh, không có mô tả/yêu cầu riêng.
- `GENERAL_RECRUITMENT`: nội dung tuyển dụng chung nhưng không đủ thông tin lập JD độc lập.
- `NON_RECRUITMENT`: tin sự kiện, hợp tác, giới thiệu hoặc nội dung không phải tuyển dụng.
- `ENCODING_UNRECOVERABLE` / `MANUAL_REVIEW`: không đủ căn cứ phân loại tự động.

1. Tạo đặc trưng kiểm kê: tiêu đề, độ dài văn bản sau encoding, số heading/chức danh, heading nhiệm vụ/yêu cầu/quyền lợi, tín hiệu tuyển dụng và tín hiệu sự kiện/hợp tác.
2. Dùng quy tắc/heuristic để đề xuất nhãn; lưu `classification_reason`, confidence và các đoạn bằng chứng. Heuristic chỉ tạo candidate, không tự phê duyệt.
3. Rà thủ công toàn bộ nhóm có thể tách và mẫu các nhóm còn lại; riêng nhóm dự kiến `MULTI_JD_SECTIONED` phải xác nhận ranh giới từng vị trí trước khi chạy splitter.
4. Tạo bảng tổng hợp số bài theo nhãn, kèm ID và lý do; giải thích các trường hợp một bài có nhiều nhãn/issue.

**Đầu ra dự kiến:** `Data/processed/khoacntt_article_classification_v1.json` và báo cáo thống kê.

**Cổng đạt:** tổng số phân loại đối soát đủ 483 bài; không nhầm tin sự kiện/hợp tác vào tập JD; các ứng viên tách được có bằng chứng section.

## Giai đoạn 4 — Thí điểm Section Splitter

1. Chọn bài có ranh giới rõ làm pilot, gồm CMC Telecom `KHOACNTT_009` nếu bản encoding và nội dung nguồn được xác minh. Pilot cần xét đủ các vị trí Cloud, System, Network, Security, Data & AI.
2. Xác định boundary bằng heading/định dạng nguồn; mỗi JD con chỉ nhận nội dung thuộc section đó. Cắt footer và nội dung chung khỏi phần mô tả riêng.
3. Nếu một phần quyền lợi/giới thiệu áp dụng chung, lưu riêng `shared_context` hoặc đánh dấu phạm vi dùng chung; không nhân bản thành yêu cầu kỹ thuật của từng vị trí.
4. Xử lý `Intern/Fresher` theo đúng cấu trúc nguồn: giữ như seniority/level hoặc biến thể nếu cùng một mô tả; chỉ sinh JD con riêng khi nguồn thực sự có mô tả/yêu cầu riêng cho từng cấp.
5. Ghi ID con ổn định cùng `parent_article_id`, URL/hash nguồn, `span_start`, `span_end` và văn bản trích xuất. Offset phải tính trên phiên bản văn bản Unicode đã chốt ở giai đoạn 2.
6. Xuất preview pilot riêng, chưa gộp vào 35 JD V1 và chưa tự chuyển sang trạng thái được duyệt.

**Đầu ra dự kiến:** `Data/processed/section_splitter_pilot_v1.json` cùng bảng review cha–con.

**Cổng đạt:** mọi section trích dẫn khớp đúng source span; không lẫn nội dung giữa các vị trí; không sinh JD từ danh sách suông; reviewer chấp thuận pilot trước khi mở rộng.

## Giai đoạn 5 — Review, chuẩn hóa và kiểm định JD con

1. Mở rộng splitter chỉ cho cấu trúc đã qua pilot; lưu riêng candidate, review-required và rejected.
2. Với từng JD con, trích `role_title_original`, responsibilities, requirements, preferred qualifications, experience, skills và benefits khi có căn cứ. Trường không rõ để trống/`null`, không suy diễn.
3. Áp dụng taxonomy đã duyệt có phiên bản; giữ nguyên nhãn gốc và bằng chứng source span. Quy tắc chưa duyệt chỉ tạo gợi ý, không ghi nhãn chuẩn cuối.
4. Mask email, phone, URL liên hệ và người liên hệ trên bản dẫn xuất; giữ provenance nguồn trong metadata nội bộ, không đưa vào trường nội dung dành cho mô hình. Gắn trạng thái audit trung thực.
5. Dùng quality gate để phân luồng chứ không ép đạt: có nội dung nhiệm vụ/yêu cầu cụ thể, section đủ độc lập, không lẫn nhiều vị trí, span truy được, PII xử lý được. Ngưỡng độ dài chỉ là tín hiệu review, không thay thế thẩm định nội dung.
6. Kiểm định tự động: ID con duy nhất; khóa cha hợp lệ; span và offset đúng; kỹ năng gốc xuất hiện trong evidence; phát hiện PII; không duplicate; trạng thái review nhất quán; `is_train_eligible: false`.
7. Review thủ công toàn bộ JD con đề xuất nghiệm thu; các mục mơ hồ giữ `REVIEW_REQUIRED` hoặc loại khỏi tập đạt.

**Đầu ra dự kiến:** candidate JD con đã cấu trúc, review queue và báo cáo validator; chưa phải train export.

## Giai đoạn 6 — Xuất phiên bản dữ liệu và báo cáo

1. Tạo file phiên bản mới, ví dụ `Data/normalized/jd_normalized_approved_v2.json`, chỉ sau khi hoàn tất review. Giữ nguyên `jd_normalized_approved_v1.json` 35 JD.
2. Báo cáo riêng số lượng: 483 bài theo loại; số bài đủ điều kiện tách; số section/JD con đề xuất; số được duyệt; số pending; số encoding không khôi phục; số loại do không tuyển dụng/không có mô tả riêng.
3. Nếu hợp nhất với 35 JD V1, dùng ID ổn định và kiểm tra trùng lặp; không cộng cơ học số lượng JD con vào 35 trước khi đối soát quan hệ/duplicate.
4. Lưu manifest gồm đầu vào/hash, phiên bản code/rules/schema, thời điểm chạy, số liệu validator và hash đầu ra.
5. Không xuất JSONL train/val/test, không mở `is_train_eligible`, không train/fine-tune. Việc đó thuộc kế hoạch riêng khi người dùng sẵn sàng dùng dữ liệu.

**Cổng nghiệm thu cuối:** raw v2 không đổi; mọi đầu ra truy được về nguồn; encoding có trạng thái rõ; PII audit minh bạch; không còn lỗi span/ID/schema; số liệu đầu ra đối soát được; các JD chưa review vẫn bị khóa.

## Thứ tự thực hiện đề xuất

1. Hoàn tất Giai đoạn 1–2 trước; không chạy splitter trên văn bản đang lỗi encoding.
2. Phân loại 483 bài ở Giai đoạn 3 và xem báo cáo nhóm ứng viên.
3. Chạy pilot Section Splitter ở Giai đoạn 4, review kết quả trước khi mở rộng.
4. Chỉ sau khi pilot đạt mới làm Giai đoạn 5–6.

**Ngoài phạm vi:** sửa crawler hoặc crawl lại toàn bộ, sửa schema database, ghi đè raw/normalized hiện có, công khai dữ liệu, tạo tập train hoặc huấn luyện mô hình.
