# Kế hoạch mở rộng Section Splitter và tăng tập JD chuẩn hóa

**Ngày lập:** 25/10/2026  
**Baseline hiện tại:** `Data/normalized/jd_normalized_approved_v2.json` gồm 40 JD (35 V1 + 5 JD con CMC). Người dùng đã rà soát nội dung 40 JD này; kế hoạch không yêu cầu rà lại baseline.  
**Nguồn mở rộng:** 483 bài Khoa CNTT đã qua kiểm tra encoding và phân loại. Trong đó có 127 `MULTI_JD_SECTIONED`, 20 `SINGLE_DETAILED_JD`, 206 `MULTI_ROLE_LIST_ONLY`, 127 `GENERAL_RECRUITMENT`, 3 `NON_RECRUITMENT`.  
**Mục tiêu:** xử lý các bài có khả năng tạo JD riêng, theo lô có kiểm soát; không xem nhãn phân loại tự động là nghiệm thu cuối.

## Nguyên tắc làm việc

1. Giữ nguyên raw V1/V2, baseline approved V1/V2 và pilot đã rà. Mọi kết quả mới là tệp phiên bản mới.
2. Không cộng bài viết, thẻ tuyển dụng và JD con thành một tổng không cùng đơn vị. Báo cáo riêng số parent articles, candidate roles, JD con sinh ra, JD được người dùng duyệt, JD trùng và JD bị loại.
3. Coi 40 JD hiện tại là baseline đã được người dùng rà; chỉ kiểm tra tính toàn vẹn khi dùng làm đầu vào, không yêu cầu người dùng rà lại. Không tự đổi trạng thái PII nếu phạm vi rà soát chưa xác nhận rõ.
4. Giữ cờ huấn luyện theo quyết định hiện tại. `is_train_eligible` là cờ điều khiển riêng; không tự bật hoặc tắt hàng loạt trong quy trình mở rộng dữ liệu.
5. Chỉ áp dụng taxonomy đã duyệt. Giữ chức danh/kỹ năng gốc, bằng chứng và provenance; không suy diễn phần thiếu.
6. Mỗi JD con phải gắn về bài cha, URL và hash nguồn; offsets tính trên bản Unicode đã chốt ở Giai đoạn 2.

## Quy mô và cách tính phạm vi

- Có **127 bài** được phân loại `MULTI_JD_SECTIONED`; trong đó 1 bài CMC đã qua pilot, còn **126 bài chưa chạy Section Splitter trong đợt pilot**.
- Một số bài trong 127 có thể cùng URL với JD baseline hoặc có JD đã được xử lý theo đường khác. Do đó, 126 là số bài cha cần sàng lọc tiếp, **không phải cam kết sẽ sinh 126 × N JD mới**.
- Có **20 bài** `SINGLE_DETAILED_JD` là luồng xử lý riêng: kiểm tra trùng với baseline và phân đoạn thành một JD candidate nếu bài đủ chi tiết.
- Các nhóm `MULTI_ROLE_LIST_ONLY`, `GENERAL_RECRUITMENT`, `NON_RECRUITMENT` được giữ trong thống kê/queue; không ép thành JD nếu không có mô tả riêng.

## Giai đoạn 0 — Đóng băng baseline và lập danh sách xử lý

1. Ghi hash và số lượng của raw Khoa CNTT V2, encoding derivative, classification, approved V2 và pilot CMC vào manifest lượt chạy.
2. Đối chiếu approved V2 có 40 ID duy nhất; 35 bản ghi baseline trùng nội dung với V1; 5 con CMC vẫn có parent hash khớp.
3. Lập danh sách 126 parent articles còn lại trong `MULTI_JD_SECTIONED`, loại bài CMC pilot khỏi hàng đợi chạy mới.
4. So sánh URL/hash/title của mỗi parent với 35 JD V1 và 5 con CMC để gắn cờ `POSSIBLE_EXISTING_JD`; không xóa khỏi queue nếu bài còn section/vị trí khác chưa có trong baseline.
5. Lập danh sách riêng 20 `SINGLE_DETAILED_JD` và kiểm tra giao nhau với các parent đã approved.

**Đầu ra:** input manifest và queue xử lý có `article_id`, URL, classification, existing-match flag, batch và trạng thái.

**Cổng đạt:** đủ 126 + 20 ID theo hai nhánh, không trùng parent; raw và baseline hash chưa đổi.

## Giai đoạn 1 — Batch pilot mở rộng (5–10 bài cha)

### Chọn batch

Chọn 5–10 bài có tiêu đề vị trí rõ, nhiều section, nội dung Unicode tốt và ít trùng baseline. Bao gồm cả cấu trúc khác CMC để thử độ khái quát. Tránh chỉ chọn bài dài hoặc cùng một mẫu HTML.

### Thực hiện splitter

Với mỗi bài cha:

1. Nhận diện tiêu đề vai trò và ranh giới giữa các vị trí; ghi lý do boundary và mức tin cậy.
2. Tách responsibilities, requirements, preferred qualifications, benefits và shared context theo đúng phạm vi nguồn.
3. Cắt menu/footer, tin liên quan, nội dung điều hướng và phần quảng bá không thuộc JD.
4. Nếu Intern/Fresher dùng chung mô tả nhưng có các yêu cầu riêng trong cùng section, lưu một role với các level/requirement phân cấp; chỉ sinh hai JD khi nguồn thể hiện hai mô tả độc lập.
5. Không tách bài liệt kê suông; đánh dấu `NO_INDEPENDENT_JD` hoặc `REVIEW_REQUIRED`.
6. Tạo child ID ổn định theo parent và thứ tự section; giữ span start/end, span text, parent URL, content hash, raw-text SHA-256.
7. Xuất candidate riêng, chưa nhập vào approved V2.

### Review batch

Người dùng review preview theo parent–child: tiêu đề, boundary, nội dung section, phần dùng chung, các JD trùng baseline và trạng thái chấp nhận/loại/chờ xử lý. Chỉ mở rộng sau khi batch này đạt.

**Đầu ra:** `section_splitter_batch_01_candidates.json`, preview review và audit batch.

**Cổng đạt:** 100% spans kiểm tra được; không overlap hoặc lẫn vị trí; PII được xử lý/đánh dấu; mọi candidate có trạng thái review; mọi duplicate có quyết định rõ.

## Giai đoạn 2 — Chuẩn hóa và nghiệm thu batch

1. Chuyển candidate được giữ sang schema tương thích với JD V1/V2: role gốc/chuẩn, seniority, kinh nghiệm, địa điểm, responsibilities, requirements, benefits, skills.
2. Kỹ năng dùng một nhãn canonical duy nhất trong mỗi JD; gộp alias trùng nhưng giữ `skill_original`, `occurrences_in_text`, `all_evidence_spans` và loại bằng chứng theo từng span khi cần.
3. Gán `required`, `preferred`, `unspecified` dựa trên ngữ cảnh trong đúng mục. Kỹ năng trong nhiệm vụ có thể để `unspecified`; không biến định hướng nghề nghiệp, benefit hoặc lộ trình đào tạo thành điều kiện tuyển dụng.
4. Chỉ áp dụng chuẩn hóa khi có bằng chứng; trường không rõ để null hoặc review, không bịa số năm kinh nghiệm/địa điểm/lương.
5. Mask liên hệ trong nội dung candidate. Giữ tên công ty/URL nguồn trong provenance nội bộ nếu cần truy vết; ghi access-control theo từng record hoặc theo manifest rõ ràng.
6. Ghi trạng thái duyệt nội dung và trạng thái PII riêng biệt. Không suy ra `PII_AUDITED_VERIFIED` chỉ từ việc người dùng duyệt chức danh/kỹ năng.
7. Kiểm tra source span, hash cha, ID, canonical duplicates, PII, taxonomy, `is_train_eligible` theo chính sách đã chọn.

**Đầu ra:** normalized batch, review decision log và audit report.

## Giai đoạn 3 — Mở rộng theo đợt

Sau khi batch đầu đạt, xử lý các parent còn lại theo nhóm 10–20 bài. Mỗi đợt có manifest, preview, review, validator và số liệu riêng. Bài khó chuyển sang queue thủ công; không chặn cả batch vì một bài mơ hồ.

Cho nhánh `SINGLE_DETAILED_JD`, dùng parser một vị trí để tạo candidate, nhưng áp dụng cùng quy tắc provenance, taxonomy, PII và review. Báo cáo riêng số bài được đưa qua nhánh này.

Các nhánh dừng an toàn:

- `MULTI_ROLE_LIST_ONLY`: giữ loại không đủ mô tả, trừ khi kiểm tra thủ công thấy có section riêng bị classifier bỏ sót.
- `GENERAL_RECRUITMENT`: không tạo JD chỉ từ poster/tin chung.
- `NON_RECRUITMENT`: lưu phân loại để kiểm toán, loại khỏi đầu ra JD.

## Giai đoạn 4 — Khử trùng và hợp nhất phiên bản

1. So JD con mới với baseline V1/V2 và với các JD con cùng/khác parent bằng URL, role, company alias, content hash và nội dung normalized.
2. Nếu cùng một JD đã có trong baseline, không nhân đôi; lưu kết quả đối chiếu và chỉ thêm section/field mới khi có bằng chứng rõ và có kiểm soát phiên bản.
3. Nếu cùng công ty/chức danh nhưng nội dung hoặc thời điểm khác, giữ bản ghi riêng có provenance/date thay vì gộp tự động.
4. Cấp version ID cho batch và ghi quan hệ parent–child, duplicate resolution, accepted/rejected/pending.

## Giai đoạn 5 — Phát hành tập mở rộng

1. Giữ nguyên `jd_normalized_approved_v2.json`; xuất phiên bản mới, ví dụ `jd_normalized_approved_v3.json`, chỉ gồm baseline 40 cùng các JD mới đã được review và không trùng.
2. Tạo manifest cho toàn bộ inputs/outputs, hashes, schema/taxonomy version, thời điểm, số lượng và validator status.
3. Báo cáo riêng: bài cha đã xử lý; bài có thể tách; số candidate child; số user-approved; duplicate; rejected; pending; single-JD được chuẩn hóa; PII audit status.
4. Tạo bản internal provenance và bản export đã giảm định danh thành hai phạm vi riêng nếu cần chia sẻ. Không gắn nhãn public/anonymized cho file còn `company_name`, canonical URL hoặc nội dung chưa audit.
5. Không thay đổi training lock hàng loạt. Khi bắt đầu chuẩn bị train, lập bước riêng để người dùng chọn record, xác nhận quyền sử dụng/PII và bật cờ một cách tường minh.

**Cổng nghiệm thu:** ID duy nhất; baseline bất biến; source spans/hash đúng; duplicates có quyết định; mọi candidate có trạng thái; PII/access scope minh bạch; số liệu manifest đối soát với file; không có thay đổi train flag ngoài yêu cầu.

## Thứ tự ưu tiên thực tế

1. Lập queue 126 bài multi-section còn lại và queue 20 single-detailed; đối chiếu parent với baseline 40 trước.
2. Chạy batch đầu 5–10 bài multi-section có cấu trúc đa dạng; review kết quả rồi mới chốt splitter rules.
3. Xử lý batch còn lại 10–20 bài/lượt; đồng thời chạy nhánh 20 single-detailed theo parser phù hợp.
4. Hợp nhất các JD mới đã duyệt vào V3 và xuất audit/manifest.

**Ngoài phạm vi kế hoạch:** crawl thêm website; sửa raw hoặc ghi đè V1/V2; thay schema database; mở khóa train hoặc huấn luyện mô hình.
