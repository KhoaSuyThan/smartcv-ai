# Báo cáo thống kê kho dữ liệu tuyển dụng

**Ngày chốt số liệu:** 25/10/2026  
**Phạm vi:** Hai nguồn HUTECH, tập candidate 182 thẻ, kho 483 bài Khoa CNTT, và tập chuẩn hóa V2.

## Tóm tắt nhanh

- Đã crawl **182 thẻ việc làm IT Open Day** và **483 bài viết Khoa CNTT**. Con số 483 gồm 120 bài cũ và 363 bài mới.
- Hai nguồn có **485 URL bài viết duy nhất** theo `detail_url` (36 URL được tham chiếu từ IT Open Day, 483 URL Khoa CNTT, trong đó 34 URL trùng nhau). Đây là số trang/bài viết nguồn, **không phải số JD**.
- Pipeline ban đầu tạo **182 JD candidate** từ 182 thẻ. Trong nhóm này, **35 JD có trong approved V1**; **147 candidate còn lại** thuộc nhóm không ghép chắc, thiếu dữ liệu hoặc chờ review.
- Tập chuẩn hóa V2 hiện có **40 JD**: 35 baseline V1 và 5 JD con tách từ một bài CMC Telecom.
- **40/40 JD vẫn khóa huấn luyện** (`is_train_eligible: false`). Có 7 JD mang trạng thái `PII_AUDITED_VERIFIED`; 33 JD còn `MASK_APPLIED_UNAUDITED`.

## 1. Đã thu thập bao nhiêu?

| Nguồn / đơn vị đếm | Số lượng | Diễn giải |
|---|---:|---|
| IT Open Day | 182 thẻ việc làm | 182 bản ghi card; trỏ tới 36 URL bài chi tiết. Không đồng nghĩa 182 JD đã được xác minh độc lập. |
| Khoa CNTT raw V1 | 120 bài | Tập Khoa CNTT ban đầu. |
| Khoa CNTT raw V2 | 483 bài | Tổng cộng 120 bài cũ + 363 bài mới; 483 URL duy nhất. |
| URL bài viết duy nhất giữa hai nguồn | 485 | 483 URL Khoa CNTT + 36 URL từ card − 34 URL giao nhau. |
| Candidate từ 182 thẻ | 182 | Đã tạo ở pipeline ban đầu; đây là ứng viên JD để đối soát, không phải 182 JD đều đạt. |

Không cộng 182 thẻ với 483 bài để gọi là 665 JD: đây là hai loại bản ghi khác nhau, và nhiều thẻ cùng tham chiếu một bài viết.

## 2. Kết quả phân loại 483 bài Khoa CNTT

| Nhãn phân loại | Số bài | Ý nghĩa |
|---|---:|---|
| `SINGLE_DETAILED_JD` | 20 | Bài có một vị trí và nội dung chi tiết. |
| `MULTI_JD_SECTIONED` | 127 | Bài có nhiều vị trí/section, là ứng viên cho splitter; cần xử lý và review từng bài. |
| `MULTI_ROLE_LIST_ONLY` | 206 | Liệt kê nhiều chức danh nhưng không có mô tả riêng đủ căn cứ. |
| `GENERAL_RECRUITMENT` | 127 | Thông báo tuyển dụng chung, chưa đủ cấu trúc cho JD độc lập. |
| `NON_RECRUITMENT` | 3 | Tin sự kiện/hợp tác, không tính là bài tuyển dụng. |
| **Tổng** | **483** | Đủ toàn bộ bài trong kho Khoa CNTT V2. |

Section Splitter đã thí điểm trên **1 bài CMC Telecom** thuộc nhóm `MULTI_JD_SECTIONED` và tạo **5 JD con**. Còn **126 bài** trong nhóm này chưa được splitter xử lý trong đợt hiện tại. Các nhãn phân loại là thống kê ở cấp bài viết, không phải số JD đã tách.

## 3. Bao nhiêu JD đã đạt chuẩn?

| Mốc dữ liệu | Số lượng | Trạng thái |
|---|---:|---|
| JD candidate ban đầu | 182 | 35 được đưa vào approved V1; 147 còn lại nằm trong nhóm chưa duyệt/không đủ căn cứ. |
| Approved V1 | 35 | Baseline đã nghiệm thu trước Section Splitter. |
| JD con CMC được thêm | 5 | Tách từ một bài nguồn; giữ trạng thái review nội bộ. |
| **Approved V2** | **40** | 35 baseline V1 + 5 JD con CMC; ID không trùng nhau. |
| Đủ điều kiện huấn luyện | **0** | Tất cả 40 vẫn có `is_train_eligible: false`. |

Phân rã 147 candidate chưa vào approved V1 theo review queue: 133 `UNALIGNED_MULTI_JOB`, 6 `INSUFFICIENT_DATA`, và 8 JD alias/song ngữ bổ sung. Đây là phân nhóm của 182 candidate ban đầu, không cộng trực tiếp với 483 bài Khoa CNTT.

## 4. Mức độ kiểm tra PII và quyền sử dụng

- Trong 40 bản ghi V2, **7** có `PII_AUDITED_VERIFIED` và **33** còn `MASK_APPLIED_UNAUDITED`.
- Cả 5 JD con CMC được gắn `INTERNAL_REVIEW_ONLY`.
- 35 baseline V1 vẫn giữ trường `company_name`, `provenance` và `job_description_candidate`; chúng có `company_anonymized`, nhưng không phải bản public ẩn danh hoàn toàn. Các bản ghi này chưa có trường `access_control` riêng ở từng dòng; phân loại phạm vi nằm trong manifest.
- Vì vậy, “40 JD trong approved V2” nghĩa là đã được cấu trúc/chuẩn hóa đưa vào tập V2; **không có nghĩa 40 JD đã sẵn sàng train hoặc chia sẻ công khai**.

## 5. Kết luận hiện tại

Hiện có **40 JD trong tập chuẩn hóa V2**, từ đó **35 là baseline đã nghiệm thu trước đó** và **5 là JD con mới của bài CMC Telecom**. Kho 483 bài Khoa CNTT đã được phân loại, nhưng phần lớn chưa được tách và nghiệm thu thành JD riêng. Còn 126 bài `MULTI_JD_SECTIONED` chưa qua Section Splitter; 20 bài `SINGLE_DETAILED_JD` cũng cần được rà soát/xử lý riêng nếu muốn mở rộng tập.

Trước khi dùng hoặc chia sẻ V2, cần hoàn tất audit PII cho 33 JD còn `MASK_APPLIED_UNAUDITED` và tạo bản export bỏ metadata nguồn/công ty nếu mục tiêu là chia sẻ bên ngoài. Hiện chưa có JD nào được mở khóa để huấn luyện.

## Nguồn số liệu

- Raw: `Data/jobs_itopenday_hutech.json`, `Data/jobs_khoacntt_hutech_v2.json`.
- Candidate/processed: `Data/processed/job_cards.json`, `Data/processed/jd_candidates.json`, `Data/processed/khoacntt_article_classification_v1.json`.
- Approved: `Data/normalized/jd_normalized_approved_v1.json`, `Data/normalized/jd_normalized_approved_v2.json`.
- Phân loại và review: `Data/processed/khoacntt_article_classification_report_v1.md`, `Data/normalized/history/reports/approved_dataset_audit_v1.md`.
