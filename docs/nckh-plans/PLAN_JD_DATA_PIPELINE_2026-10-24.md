# Kế hoạch xử lý dữ liệu raw JD từ HUTECH

**Ngày cập nhật:** 24/10/2026  
**Phạm vi:** Xử lý hậu kỳ hai tệp crawl hiện có; chưa viết hoặc chạy pipeline.  
**Nguyên tắc:** Coi toàn bộ JSON hiện tại là dữ liệu raw chưa nghiệm thu. Tên trường/cờ trạng thái do crawler tạo ra không được xem là bằng chứng đã chuẩn hóa hoặc ẩn danh.

## 1. Hiện trạng dữ liệu đầu vào

Kiểm kê nhanh các tệp hiện có:

| Tệp | Số bản ghi | Ghi chú |
|---|---:|---|
| `Data/jobs_itopenday_hutech.json` | 182 thẻ việc làm | 36 URL bài chi tiết; 128 bản ghi đang dùng toàn bài hoặc chưa ghép chắc với JD; nội dung bài lặp theo các thẻ cùng URL |
| `Data/jobs_khoacntt_hutech.json` | 120 bài | 120 URL riêng; bài có từ 1 đến 24 phần; chưa có chức danh JD chuẩn cho từng phần |

Hai nguồn trùng 34 URL/hash bài viết. Ngày bài trong dữ liệu trải từ 04/10/2021 đến 31/03/2026. Đây là số liệu kiểm kê sơ bộ; xác nhận lại trước mỗi lượt xử lý. `AUTO_APPROVED`, `AUDITED_PII_MINIMIZED`, `job_description_processed` và các chỉ số masking hiện có chỉ là metadata đầu ra của crawler, chưa phải kết quả nghiệm thu.

## 2. Sơ đồ luồng xử lý

```mermaid
flowchart LR
    R["Raw crawl hiện có<br/>IT Open Day + Khoa CNTT"] --> F["0. Đóng băng & kiểm kê<br/>Hash, schema, nguồn, thời điểm"]
    F --> D["1. Chuẩn hóa định danh nguồn<br/>Canonical URL + content hash"]
    D --> A["2. Tách bảng Article và Job Card<br/>Khử lặp bài, giữ quan hệ nhiều thẻ–một bài"]
    A --> S["3. Tách JD theo vị trí<br/>Exact / Alias đã duyệt / Cần review"]
    S --> P["4. Tạo bản processed riêng<br/>Giảm thiểu PII, tùy chọn ẩn danh thương hiệu"]
    P --> Q{"5. Kiểm định<br/>schema, PII, JD, duplicate, ngày tin"}
    Q -- "Không đạt" --> H["Cách ly / sửa rule / review thủ công"] --> S
    Q -- "Đạt" --> X["6. Xuất dữ liệu theo mục tiêu<br/>JSONL + manifest + split chống leakage"]
    R -. "Giữ nguyên, hạn chế truy cập" .-> V["Raw archive bất biến"]
```

## 3. Kế hoạch theo giai đoạn

### Giai đoạn 0 — Đóng băng raw và kiểm kê

1. Sao lưu hai tệp đầu vào ở chế độ chỉ đọc; không ghi kết quả xử lý đè lên raw.
2. Tính hash tệp, ghi `source_file`, `fetched_at`, số bản ghi, số URL/hash riêng, trường thiếu và kích thước văn bản.
3. Giữ raw trong vùng hạn chế truy cập. Vì raw có thể chứa email, tên liên hệ và liên kết ngoài, không dùng trực tiếp để train hoặc chia sẻ công khai.
4. Không tin các trường trạng thái sẵn có; pipeline mới phải tự tạo trạng thái kiểm định và lưu phiên bản xử lý.

**Đầu ra:** manifest kiểm kê và bản raw bất biến.

### Giai đoạn 1 — Tạo mô hình dữ liệu hợp nhất

Tách thành hai thực thể để tránh lặp toàn văn bài viết:

- **Article:** `article_id`, `canonical_url`, `content_hash`, `source_site`, `published_date`, `raw_text`, `fetched_at`.
- **JobCard:** `card_id`, `article_id`, `job_title_original`, `company_original`, `company_id`, `job_title_id`, `source_site`.

Chuẩn hóa URL bằng cách bỏ query/hash theo quy tắc an toàn; chuẩn hóa hostname/giao thức; giữ URL gốc riêng trong provenance. Khử trùng bài theo URL chuẩn và hash nội dung. Không gộp các thẻ vị trí: nhiều JobCard có thể cùng trỏ tới một Article.

Đối chiếu 34 URL chung giữa hai nguồn để hợp nhất bản bài viết, nhưng giữ provenance của cả hai nguồn. Nếu cùng URL mà hash khác, giữ các phiên bản và ghi nhận thay đổi thay vì ghi đè.

**Đầu ra:** bảng Article đã khử trùng và bảng JobCard liên kết.

### Giai đoạn 2 — Tách cấu trúc JD

1. Làm sạch kỹ thuật HTML, Unicode, khoảng trắng và dấu đầu dòng trên bản sao; không xóa nội dung khỏi raw.
2. Phân đoạn bài theo tiêu đề/vị trí và các mục nhiệm vụ, yêu cầu, quyền lợi, địa điểm, lịch làm việc.
3. Ghép JobCard với phân đoạn bằng thứ tự ưu tiên:
   - `EXACT_MATCH`: tiêu đề khớp chính xác sau chuẩn hóa chữ hoa/thường và dấu câu.
   - `TITLE_ALIAS_MATCH`: chỉ dùng alias có trong từ điển được duyệt; lưu alias và phiên bản từ điển.
   - `REVIEW_REQUIRED`: khác ngôn ngữ, thiếu tiêu đề, nhiều phân đoạn cùng khớp hoặc không tìm được section.
4. Không dùng toàn văn/fallback làm JD riêng. Các bản ghi fallback hiện có phải quay lại hàng đợi review hoặc loại khỏi bản train.
5. Tách các trường: `role_title_original`, `role_title_normalized`, `responsibilities`, `requirements`, `preferred_qualifications`, `experience`, `skills_original`, `location`, `salary`, `work_schedule`, `benefits`, `common_context`.
6. Giữ nguyên phúc lợi/lịch làm ở trường riêng; chỉ bỏ khỏi một tác vụ huấn luyện khi có lý do và lưu rule loại bỏ.

Với 182 JobCard, hiện 128 bản ghi chưa có căn cứ đủ chắc để coi là JD đã ghép đúng. Với 120 bài Khoa CNTT, phải tách từng vị trí trước; trạng thái tải thành công không đồng nghĩa với đã có JD chuẩn.

**Đầu ra:** bản ghi một JD cho mỗi vị trí được xác nhận; bản mơ hồ nằm riêng trong `review_required`.

### Giai đoạn 3 — Ẩn danh hóa và giảm thiểu dữ liệu

Thực hiện trên bản processed, không sửa raw:

- Che email, điện thoại, URL liên hệ cá nhân, tên HR/người liên hệ và định danh cá nhân; dùng `[EMAIL]`, `[PHONE]`, `[URL]`, `[RECRUITER]`.
- Phân biệt URL nguồn dùng cho provenance với URL liên hệ nằm trong nội dung JD. URL nguồn được giữ ở metadata có kiểm soát; không đưa vào trường model input.
- Nếu mục tiêu là giảm thiên lệch thương hiệu, tạo alias công ty ổn định như `[COMPANY_001]` và thay tên công ty trong cả metadata dành cho mô hình lẫn phần nội dung. Giữ bảng ánh xạ riêng, hạn chế quyền truy cập. Nếu chưa chốt mục tiêu này, giữ tên công ty trong provenance nhưng không đưa vào input train.
- Chạy kiểm tra sau masking trên toàn bộ trường sẽ xuất; `pii_audit_metrics` phải được tính thực tế từ trước/sau thay thế. Không đặt cờ sạch cố định khi chưa kiểm chứng.
- Rà soát thủ công mẫu đã che và các trường hợp regex không chắc chắn. Chỉ gọi trạng thái `PII_REVIEWED` khi có kết quả audit; `PII_MINIMIZED` không đồng nghĩa ẩn danh tuyệt đối.

**Đầu ra:** bản processed tách riêng, kèm audit, trạng thái và phiên bản rule.

### Giai đoạn 4 — Chuẩn hóa nhãn và chất lượng

- Chuẩn hóa chức danh về taxonomy có phiên bản; giữ chức danh gốc để truy vết.
- Chuẩn hóa kỹ năng theo ID/tên chuẩn nhưng giữ `skill_text_original`; không gộp công nghệ khác nhau chỉ vì tên gần nhau.
- Trích số năm kinh nghiệm, cấp bậc và kỹ năng bắt buộc/ưu tiên; lưu giá trị, nguồn trích và confidence. Giá trị không rõ để `null`, không tự suy diễn.
- Gắn `job_freshness`: `UNKNOWN`, `RECENT`, `STALE`; không kết luận tin đã hết hạn chỉ từ ngày đăng.
- Kiểm tra bản ghi rỗng, văn bản bất thường quá ngắn/dài, section lẫn nhiều vị trí, title mismatch, exact/fuzzy duplicate và dữ liệu còn URL/PII.

**Đầu ra:** processed dataset có schema version, provenance, confidence và review status.

### Giai đoạn 5 — Xuất bộ dữ liệu theo tác vụ

- **Trích xuất JD:** chỉ xuất bản ghi được review, instruction/input/output JSON; nhãn output cần người kiểm tra.
- **Embedding hoặc ranker CV–JD:** chưa thể tạo từ hai nguồn JD này. Cần CV được phép sử dụng và cặp/nhãn tương thích có quy trình gán nhãn riêng; không tự coi JD khác là negative.
- Tạo train/validation/test theo nhóm bài/hash, công ty hoặc nguồn và thời gian để tránh cùng bài/biến thể rơi vào nhiều split.
- Đưa metadata provenance ra khỏi input model; dataset train không chứa raw, email, phone, liên hệ hoặc mapping alias.

**Đầu ra:** JSONL theo mục tiêu và manifest thống kê/hash/phiên bản/split.

## 4. Cổng nghiệm thu

Chỉ phát hành processed dataset khi đạt tất cả điều kiện:

1. Raw không bị thay đổi; mỗi JD processed truy ngược được tới JobCard và Article.
2. Không có bản ghi `FALLBACK_FULL_ARTICLE` trong tập train; mọi alias đã được duyệt, các trường hợp mơ hồ bị loại khỏi tập train.
3. Mỗi bản ghi train tương ứng một vị trí; các bài nhiều vị trí đã được tách đúng.
4. Kiểm tra PII chạy trên đúng các trường export, có thống kê thực và review thủ công; raw không nằm trong export.
5. Schema/JSONL hợp lệ, duplicate/leakage giữa split bằng 0 theo hash và nhóm nguồn đã xác định.
6. Các tin cũ được đánh dấu stale/unknown; không gán nhãn active nếu chưa kiểm tra nguồn.

## 5. Thứ tự công việc tiếp theo

1. Kiểm kê và bảo vệ hai tệp raw; xác nhận raw có PII trước khi chia sẻ/lưu Git.
2. Dựng bảng Article và JobCard; hợp nhất trùng 34 URL liên nguồn.
3. Tách và review 128 JobCard chưa chắc chắn; phân đoạn 120 bài cấp Article thành từng JD.
4. Chạy masking trên bản processed, bao gồm kiểm tra URL còn sót và lựa chọn chính sách ẩn thương hiệu.
5. Chuẩn hóa taxonomy/chất lượng, xuất JSONL theo tác vụ đã chọn và nghiệm thu.

**Chưa nằm trong phạm vi plan này:** sửa schema database, thay đổi crawler, chạy xử lý hàng loạt hoặc huấn luyện mô hình.
