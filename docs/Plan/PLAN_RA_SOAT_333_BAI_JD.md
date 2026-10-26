# Kế hoạch rà soát và khai thác 333 bài viết tuyển dụng còn lại

**Trạng thái:** Đã thực hiện; kết quả và kiểm định được ghi tại `Data/normalized/backlog_333_audit_and_harvest_report_v2.md`.
**Mục tiêu:** Rà soát một lượt toàn bộ bài viết còn lại để tìm JD chi tiết bị bộ phân loại cũ bỏ sót; tách, chuẩn hóa, khử định danh và kiểm định các JD đủ căn cứ.  
**Phạm vi:** Kho 483 bài Khoa CNTT HUTECH đã thu thập; tập trung nhóm được báo cáo là 333 bài `LIST_OR_EVENT_ONLY` / `GENERAL_ANNOUNCEMENT`. Đây là kế hoạch xử lý dữ liệu, không phải kế hoạch cào lại website.

## 1. Kết quả cần đạt

Sau một lần chạy điều phối, cần có:

1. Kiểm kê chính xác nhóm bài còn lại theo dữ liệu hiện hành; phân biệt bài tuyển dụng, thông báo chung và bài sự kiện/phi tuyển dụng.
2. Danh sách bài có bằng chứng về một hoặc nhiều JD chi tiết, kèm lý do và độ tin cậy.
3. Candidate JD con được tách từ nội dung nguồn khi có ranh giới rõ; không biến danh sách chức danh thành JD.
4. Các candidate đủ điều kiện được chuẩn hóa theo schema V3, khử PII và tên doanh nghiệp ở bản export phù hợp, có provenance nội bộ để đối soát.
5. Báo cáo tổng kết số bài đã rà, số bài đủ điều kiện, số JD con tạo ra, số loại trừ/chờ review và số liệu kiểm định.

Không đặt trước số lượng JD sẽ thu được. Con số cuối cùng phụ thuộc nội dung thực tế; bài chỉ nêu tên vị trí hoặc thông tin tuyển dụng chung không được tính là JD đạt chuẩn.

## 2. Nguyên tắc và giới hạn

- Không cào lại trang web nếu văn bản Unicode đầy đủ trong kho hiện tại; chỉ ghi nhận thiếu nguồn và đề xuất cào bổ sung riêng khi cần.
- Không sửa hoặc ghi đè dữ liệu raw, baseline V1/V2/V3, runtime export hiện tại, candidate và batch đã nghiệm thu.
- Không suy diễn trách nhiệm, yêu cầu, kỹ năng, kinh nghiệm, địa điểm hoặc chức danh ngoài bằng chứng trong bài nguồn.
- Một bài có nhiều vị trí chỉ tách khi từng vị trí có heading/ranh giới nhận diện được và phần mô tả hoặc yêu cầu riêng. Phần dùng chung chỉ đưa vào `shared_context` nếu không gây hiểu nhầm.
- Lưu offsets/source spans theo đúng quy ước của pipeline hiện có; xác minh trích đoạn khớp nguồn sau chuẩn hóa Unicode đã thống nhất.
- Candidate mới mặc định `PENDING_REVIEW`, `is_train_eligible: false`, `access_control: INTERNAL_REVIEW_ONLY`. Không tự phê duyệt để nhập vào bản phát hành.
- Tách bản lưu nội bộ có provenance khỏi bản export đã giảm định danh. Không đưa mapping công ty, URL, raw text hoặc thông tin liên hệ vào export dùng cho ứng dụng.
- Bảo toàn mọi bài không đạt điều kiện trong danh sách loại trừ hoặc review queue để có thể truy vết; không xóa dữ liệu.

## 3. Đầu vào và đóng băng dữ liệu

Đọc và kiểm tra trước khi chạy:

- `Data/jobs_khoacntt_hutech_v2.json` — nguồn raw 483 bài.
- `Data/processed/khoacntt_articles_encoding_v1.json` — văn bản đã phục hồi/chuẩn hóa encoding dùng cho phân tích, nếu vẫn là nguồn được pipeline hiện tại tham chiếu.
- `Data/processed/khoacntt_article_classification_v1.json` — nhãn phân loại ban đầu.
- `Data/processed/section_splitter_expansion_queue_v1.json` — trạng thái các nhánh đã xử lý, dùng để loại trừ bài đã hoàn tất.
- `Data/normalized/jd_normalized_approved_v3.json` và manifest — baseline phát hành nội bộ hiện tại (188 JD theo báo cáo gần nhất).
- `Data/processed/v3_candidate_inventory_matrix_v1.json` cùng các batch candidate đã tạo — dùng để chống trùng với candidate cũ.

Trước xử lý, ghi SHA-256, kích thước, số bản ghi và phiên bản schema của từng đầu vào. Đối chiếu số bài theo `article_id` và URL chuẩn hóa. Nếu kho thực tế không còn đúng 483 bài hoặc phạm vi 333 không khớp, dừng bước chọn đối tượng, tạo bảng đối soát thực tế rồi tiếp tục với toàn bộ phần còn lại chưa xử lý; không ép số lượng theo báo cáo cũ.

### Đối soát số lượng bắt buộc

Các báo cáo trước có thể nêu 333 bài còn lại hoặc 336 bài loại trừ (206 `MULTI_ROLE_LIST_ONLY` + 127 `GENERAL_RECRUITMENT` + 3 `NON_RECRUITMENT`). Vì vậy, lượt chạy phải tính lại từ artifact và lập danh sách ID rõ ràng. Không coi 333 và 336 là cùng một nhóm: ba bài phi tuyển dụng cần được ghi riêng nếu vẫn tồn tại trong phân loại nguồn.

## 4. Quy trình một lượt chạy có checkpoint

“Một lần” nghĩa là một lệnh điều phối bao trùm toàn bộ phạm vi chưa xử lý. Bộ điều phối có thể chia nội bộ thành các phần nhỏ để giới hạn lỗi, lưu checkpoint và tiếp tục an toàn; không cần người dùng chọn batch thủ công. Mỗi phần phải có đầu ra độc lập và được xác nhận trước khi tiến sang phần kế tiếp. Lỗi kiểm định nghiêm trọng phải dừng an toàn, không phát hành một phần như kết quả hoàn tất.

### Giai đoạn A — Tạo manifest phạm vi

1. Nạp các đầu vào đã đóng băng, kiểm tra JSON/schema và uniqueness của `article_id`.
2. Loại khỏi phạm vi bài đã được xử lý trong queue, bài đã có candidate tương ứng, và bài `NON_RECRUITMENT`.
3. Tạo manifest mọi bài còn lại gồm ID, URL nội bộ, hash nội dung, nhãn cũ, độ dài, trạng thái xử lý và lý do đưa vào phạm vi.
4. Tính lại phân bố nhãn để giải thích chính xác chênh lệch 333/336.

**Cổng A:** Không thiếu ID, không trùng ID, hash nguồn ghi nhận đủ; mọi bài thuộc 483 bài được phân vào đúng một trạng thái xử lý.

### Giai đoạn B — Rà soát lại classifier và phát hiện ứng viên

Quét toàn văn các bài chưa xử lý bằng luật cấu trúc và bộ phát hiện heading/section hiện có. Có thể dùng mô hình ngôn ngữ để gợi ý phân đoạn, nhưng đầu ra chỉ là đề xuất cần đối chiếu với nguồn.

Gán một trong các kết quả:

- `SINGLE_DETAILED_JD`: một JD có mô tả/yêu cầu riêng.
- `MULTI_JD_SECTIONED`: nhiều JD có heading/ranh giới và nội dung riêng.
- `ROLE_LIST_ONLY`: chỉ liệt kê vị trí, không có nội dung riêng.
- `GENERAL_ANNOUNCEMENT`: thông báo chung, không có JD độc lập.
- `NON_RECRUITMENT`: sự kiện/hợp tác hoặc nội dung không tuyển dụng.
- `REVIEW_REQUIRED`: encoding, cấu trúc hoặc ngữ nghĩa chưa chắc chắn.

Ghi `classification_reason`, bằng chứng trích đoạn, `confidence` và các heading nhận diện được. Không dùng độ dài bài đơn lẻ làm bằng chứng đủ điều kiện.

**Cổng B:** Mọi bài trong phạm vi có đúng một kết quả và lý do. Mọi đề xuất confidence thấp chuyển `REVIEW_REQUIRED`, không tự tách.

### Giai đoạn C — Tách candidate và khử trùng sơ bộ

1. Tách mỗi vị trí độc lập thành candidate; tạo ID ổn định có quan hệ `parent_article_id`.
2. Lưu `span_start`, `span_end`, `span_text` và hash nguồn; kiểm tra không cắt lẫn giữa các vị trí.
3. Tách metadata đầu bài/footer khỏi nội dung JD; ghi shared context riêng nếu phù hợp.
4. So sánh URL, hash nội dung, tiêu đề và vị trí với baseline 188 JD cùng toàn bộ 176 candidate mở rộng đã có. Chú ý số candidate/baseline trong artifact phải được đối soát với trạng thái mới nhất trước khi chạy.
5. Gán `UNIQUE`, `POSSIBLE_DUPLICATE` hoặc `DUPLICATE`; không đưa bản trùng vào tập phát hành.

**Cổng C:** Candidate phải có bằng chứng nguồn chính xác, ID duy nhất và không có span chồng lấn trong cùng bài. Candidate mơ hồ hoặc trùng khả nghi chuyển review.

### Giai đoạn D — Chuẩn hóa, ẩn danh và kiểm định PII

Với candidate đủ nội dung:

- Chuẩn hóa theo schema V3 hiện hành: chức danh gốc/chuẩn, cấp bậc, kinh nghiệm, địa điểm, lịch làm việc, trách nhiệm, yêu cầu, quyền lợi, kỹ năng và trạng thái bằng chứng.
- Mỗi trường trích xuất phải có source span theo cấu trúc hiện tại; kỹ năng phải có bằng chứng và trường nguồn đúng (`requirements`, `responsibilities` hoặc `role_title`). Không trích kỹ năng từ benefits hay lộ trình đào tạo.
- Không gán `0` năm kinh nghiệm nếu nguồn không nêu; dùng `null` khi không có căn cứ.
- Mask email, điện thoại, tên/người liên hệ và URL liên hệ trong nội dung phù hợp. Không nhầm mức lương với số điện thoại.
- Gán mã công ty nhất quán trong export; giữ tên gốc/URL chỉ trong vùng provenance nội bộ được kiểm soát.
- Ghi rõ phạm vi audit PII. Chỉ dùng trạng thái đã audit khi thực sự kiểm tra đủ các loại PII đã khai báo.

Candidate thiếu nội dung riêng, có PII chưa xử lý chắc chắn, encoding lỗi hoặc chất lượng cấu trúc thấp phải nằm trong review/exclusion, không tự nâng trạng thái.

### Giai đoạn E — Đóng gói staging và kiểm định tổng thể

Xuất staging phiên bản mới, không ghi đè:

- Candidate thô tách section.
- Candidate normalized nội bộ.
- Review queue/exclusion manifest.
- Ma trận dedup với baseline và batch cũ.
- Báo cáo tổng hợp và manifest hash.

Validator bắt buộc:

1. Đối soát số bài: tổng các trạng thái bằng chính xác phạm vi đầu vào; không thất lạc hoặc nhân đôi.
2. Đối soát ID, `parent_article_id`, quan hệ nguồn và uniqueness.
3. Source spans khớp văn bản nguồn sau đúng quy tắc NFC/khoảng trắng; kỹ năng khớp bằng chứng tương ứng.
4. Không có heading/footer rác, trộn nội dung giữa các JD hoặc trường bị gán nhầm ngữ nghĩa.
5. Không có PII còn sót theo phạm vi audit; kiểm tra thủ công mẫu rủi ro cao và tất cả trường hợp cảnh báo.
6. Candidate mới mặc định không đủ điều kiện train; số lượng `APPROVED` không đổi nếu chưa có quyết định người dùng.
7. Hash đầu vào không đổi; baseline 188 JD và runtime export hiện tại không bị ghi đè.

Nếu validator lỗi, điều chỉnh staging và chạy lại validator. Không đánh dấu toàn đợt hoàn tất khi còn lỗi nghiêm trọng hoặc mismatch số lượng.

### Giai đoạn F — Báo cáo và cổng duyệt người dùng

Báo cáo phải trình bày riêng các cấp đếm:

- Bài viết cha đã rà soát.
- Bài cha có 0/1/nhiều JD độc lập.
- Candidate JD con tạo ra.
- Candidate unique, duplicate, pending review, excluded.
- JD mới đủ tiêu chí kỹ thuật; số được người dùng duyệt; số được phát hành.
- Số lượng theo lý do loại/chờ review và tỷ lệ kiểm định.

Chỉ sau khi người dùng xem danh sách candidate và xác nhận duyệt mới tạo bản phát hành kế tiếp, manifest và runtime export giảm định danh. Không tự cập nhật V3 hiện hành, không bật cờ train và không tạo train/validation/test JSONL trong kế hoạch này.

## 5. Tệp đầu ra dự kiến

Tên phiên bản cụ thể được chọn sau khi kiểm tra naming hiện có; không ghi đè artifact cũ. Dự kiến đặt trong `Data/processed/` và `Data/normalized/staging/`:

- Manifest phạm vi 333 bài và kết quả đối soát số lượng.
- Kết quả phân loại lại kèm lý do/bằng chứng.
- Candidate section split.
- Candidate normalized nội bộ.
- Review queue/exclusion manifest.
- Báo cáo audit, manifest SHA-256 và bảng thống kê.

Mọi dữ liệu cá nhân/nghề nghiệp vẫn theo `.gitignore`; không bỏ quy tắc ignore để đưa dữ liệu thô hoặc nội bộ lên GitHub.

## 6. Tiêu chí hoàn tất

Đợt rà soát hoàn tất khi:

- 100% bài trong phạm vi được phân loại lại và đối soát đủ trạng thái.
- Mọi JD con được tạo có nguồn, ranh giới và provenance kiểm chứng được.
- Các candidate đủ điều kiện đã qua chuẩn hóa, dedup và kiểm định PII theo phạm vi công bố.
- Không có lỗi validator chưa xử lý; baseline và raw giữ nguyên hash.
- Báo cáo phân biệt rõ candidate kỹ thuật với JD đã được người dùng duyệt/phát hành.
- Không còn trường hợp nào bị trình bày nhầm là đã chuẩn hóa/ẩn danh hoàn tất khi chỉ mới được phân loại hoặc tách.

## 7. Nhật ký triển khai

Khi thực hiện, ghi kết quả vào một mục ngày hiện có trong `CHANGELOG.md` và `AI_USAGE_LOG.md`; cập nhật manifest/checkpoint sau mỗi phần. Tệp kế hoạch này chỉ mô tả công việc dự kiến, chưa thực thi pipeline hay thay đổi dữ liệu.
