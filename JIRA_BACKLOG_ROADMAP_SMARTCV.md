# KẾ HOẠCH TỔNG HỢP PRODUCT BACKLOG & LỘ TRÌNH NCKH (SMARTCV - AI)

Tài liệu này là backlog tham khảo để nhập và cập nhật dần trong Jira. Các mã `SMARTCV-*` dưới đây chỉ là mã tham chiếu của tài liệu; Jira sẽ tự cấp Issue Key khi tạo issue.

Kế hoạch mẫu gồm 6 sprint sản phẩm và một luồng NCKH dự kiến 4 tuần. Đây là khung lập kế hoạch, không phải cam kết hoàn thành trong 6 tuần: trước khi chốt lịch cần xác định ngày bắt đầu, số thành viên, năng lực (velocity), hạn bảo vệ và các phụ thuộc. Ưu tiên hoàn thành luồng cốt lõi, kiểm thử và bảo mật trước các tính năng mở rộng.

1. **Đồ án tốt nghiệp:** hoàn thiện nền tảng quản trị nghề nghiệp và các luồng ứng viên/nhà tuyển dụng.
2. **Nghiên cứu khoa học:** thiết kế thực nghiệm có thể lặp lại, đánh giá đúng chỉ số và báo cáo trung thực cả kết quả thuận lợi lẫn hạn chế.

---

## I. DANH SÁCH EPIC QUẢN LÝ TRÊN JIRA

| Mã tham chiếu | Tên Epic trên Jira | Mô tả tóm tắt |
| :---: | :--- | :--- |
| **EPIC-1** | `AI Cover Letter & Documents` | Sinh thư xin việc theo CV/JD, chỉnh sửa và xuất PDF nhất quán với hồ sơ. |
| **EPIC-2** | `Live ATS Tailor & Optimization` | Phân tích khoảng trống từ khóa CV-JD và hỗ trợ viết lại nội dung có kiểm chứng. |
| **EPIC-3** | `Job Application Kanban Tracker` | Theo dõi hồ sơ ứng tuyển, trạng thái, lịch phỏng vấn và ghi chú. |
| **EPIC-4** | `Advanced Mock Interview (Voice & Vision)` | Cải thiện luyện phỏng vấn; các tính năng giọng nói/hình ảnh phải có kiểm soát riêng tư và phương án không dùng camera. |
| **EPIC-5** | `Public Portfolio & CV Analytics` | Quản lý CV công khai, liên kết chia sẻ và số liệu lượt xem với quyền riêng tư phù hợp. |
| **EPIC-6** | `Deployment & Architecture Finalization` | Đóng gói, cấu hình, sao lưu và triển khai có thể lặp lại; nêu rõ thành phần cần Internet. |
| **EPIC-NCKH** | `Nghiên cứu khoa học & thực nghiệm` | Dataset, baseline, benchmark, phân tích kết quả và tài liệu bảo vệ. |

---

## II. CHI TIẾT ISSUE THAM KHẢO THEO SPRINT

Story Point là ước lượng tương đối ban đầu, cần đội dự án hiệu chỉnh theo velocity thực tế. Các đầu việc NCKH chạy song song với phát triển nhưng phải có người phụ trách và thời gian riêng.

### 🏃 SPRINT 1 (Tuần 1): AI Cover Letter & Chuẩn bị thực nghiệm

*Mục tiêu sản phẩm: tạo và chỉnh sửa thư xin việc từ CV/JD.*  
*Mục tiêu NCKH: chốt câu hỏi nghiên cứu, protocol và tập dữ liệu đánh giá ban đầu.*

| Mã tham chiếu | Issue Type | Summary | Description & Acceptance Criteria | Story Points | Labels |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **SMARTCV-1** | Story | Thiết kế Schema CSDL & Entity CoverLetter | Đề xuất các trường, quan hệ, chỉ mục và chính sách xóa dữ liệu. Trước khi sửa schema phải trình kế hoạch xin xác nhận; sau khi duyệt cập nhật migration/script SQL trong `DtbDoAnCS/` và logic khởi tạo cần thiết trong `Program.cs`. Có kiểm thử nâng cấp trên DB thử nghiệm và đường lui. | 3 | `Product`, `Backend`, `Database` |
| **SMARTCV-2** | Story | Sinh Cover Letter theo CV, JD và giọng văn | Nhận CV/JD và một trong các phong cách được định nghĩa; sinh thư có cấu trúc, không tự bịa thành tích/số liệu. Có giới hạn đầu vào, xử lý lỗi model, cho người dùng xem và sửa trước khi lưu. Xác định rõ dữ liệu nào được gửi tới model cloud; mặc định không gửi PII lên cloud nếu chưa có chính sách/đồng ý phù hợp. | 5 | `Product`, `AI`, `Privacy` |
| **SMARTCV-3** | Story | Giao diện soạn thảo & xem trước Cover Letter | Form nhập/chọn phong cách và preview responsive; trạng thái loading/lỗi/rỗng; nội dung có thể sửa trước khi lưu. Kiểm tra Light/Dark mode và accessibility cơ bản. | 5 | `Product`, `Frontend` |
| **SMARTCV-4** | Task | Xuất Cover Letter ra PDF | Chọn thư viện sau bước thử nghiệm tương thích với stack hiện có; xuất khổ A4, kiểm tra font tiếng Việt, xuống trang, lề thiết kế 15 mm và nội dung dài. Chữ ký nếu có chỉ là khối chữ ký/ảnh người dùng, không gọi là chữ ký số chứng thư nếu chưa tích hợp PKI. | 3 | `Product`, `PDF` |
| **SMARTCV-NCKH-1** | Task | Xây dựng tập dữ liệu đánh giá CV-JD | Chọn cặp CV-JD đại diện theo nhóm nghề; ghi nguồn, quyền sử dụng và cách ẩn danh. Xây dựng hướng dẫn gán nhãn relevance theo thang 0–2; có ít nhất hai người gán nhãn cho một phần tập dữ liệu, đo/ghi nhận mức đồng thuận và quy trình xử lý bất đồng. 50 cặp là tập pilot; chỉ chốt quy mô đánh giá sau khi rà soát độ bao phủ. | 5 | `NCKH`, `Dataset`, `Privacy` |
| **SMARTCV-NCKH-2** | Task | Xây dựng script đo chỉ số xếp hạng | Tính MRR, NDCG@K, Precision@K và Recall@K cho relevance ranking; định nghĩa K, xử lý nhãn 0–2 và kiểm thử bằng ví dụ nhỏ có kết quả kỳ vọng. Chỉ dùng F1 khi có bài toán phân loại/ngưỡng nhãn được định nghĩa riêng. | 3 | `NCKH`, `Metrics` |

---

### 🏃 SPRINT 2 (Tuần 2): ATS Tailor & So sánh thuật toán

*Mục tiêu sản phẩm: đưa ra gợi ý tối ưu CV có thể kiểm tra và chỉnh sửa.*  
*Mục tiêu NCKH: cố định baseline, protocol và chạy thử nghiệm pilot.*

| Mã tham chiếu | Issue Type | Summary | Description & Acceptance Criteria | Story Points | Labels |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **SMARTCV-5** | Story | Phân tích Keyword Gap giữa CV và JD | Tận dụng kết quả skills/missing skills sẵn có khi phù hợp; phân biệt kỹ năng bắt buộc, kỹ năng ưu tiên và từ khóa chưa xác minh. Hiển thị bằng chứng/đoạn CV liên quan, không biến thiếu từ khóa thành kết luận tự động về năng lực ứng viên. | 5 | `Product`, `AI`, `ATS` |
| **SMARTCV-6** | Story | AI hỗ trợ viết lại bullet kinh nghiệm | Đề xuất viết lại theo cấu trúc hành động–phạm vi–kết quả (XYZ); không tự thêm số liệu hay thành tích không có trong CV. Người dùng phải xem, sửa và xác nhận trước khi áp dụng; lưu/khôi phục nội dung gốc. | 8 | `Product`, `AI`, `Vue` |
| **SMARTCV-7** | Story | Quản lý phiên bản CV theo vị trí ứng tuyển | Cho phép tạo bản sao gắn với Job/nhà tuyển dụng, đặt tên, xem thời điểm cập nhật và mở lại bản gốc. Nếu cần thay schema thì phải qua quy trình phê duyệt DB ở SMARTCV-1; xác định giới hạn số phiên bản và quyền xóa. | 3 | `Product`, `Database` |
| **SMARTCV-NCKH-3** | Task | Thực nghiệm đối chứng các phương pháp xếp hạng | So sánh baseline từ khóa (TF-IDF/BM25), bi-encoder và hybrid trên cùng tập dữ liệu, cùng cách tiền xử lý và protocol. Báo cáo MRR/NDCG@K/Precision@K/Recall@K; báo F1 riêng nếu đánh giá phân loại. Chia tập hoặc dùng cross-validation phù hợp quy mô, không tinh chỉnh trên tập test. | 5 | `NCKH`, `Experiment` |
| **SMARTCV-NCKH-4** | Task | Benchmark tài nguyên và độ trễ | Ghi rõ CPU, GPU thực tế (nếu có), RAM, hệ điều hành, model/version, quantization, batch size và cấu hình. Báo cold-start/warm latency P50/P95, throughput phù hợp từng tác vụ, RAM/VRAM và thời gian xử lý audio theo thời lượng audio. Không dùng tokens/s làm chỉ số chung cho Whisper/TTS. Lặp đủ lần và lưu script/raw result để tái lập. | 3 | `NCKH`, `Benchmark` |

---

### 🏃 SPRINT 3 (Tuần 3): Job Application Tracker & Báo cáo NCKH

*Mục tiêu sản phẩm: theo dõi tiến trình ứng tuyển và lịch hẹn.*  
*Mục tiêu NCKH: hoàn thiện phương pháp, kết quả sơ bộ và giới hạn nghiên cứu.*

| Mã tham chiếu | Issue Type | Summary | Description & Acceptance Criteria | Story Points | Labels |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **SMARTCV-8** | Story | Bảng Kanban theo dõi ứng tuyển | Các trạng thái dự kiến: Đang quan tâm → Đã nộp → Phỏng vấn → Offer/Đã nhận → Từ chối/Đã đóng. Cho phép cấu hình chuyển trạng thái, kéo thả có keyboard alternative, lọc theo CV/Job và chống cập nhật sai quyền. Lịch sử trạng thái được lưu hoặc có cách khôi phục khi request lỗi. | 5 | `Product`, `Kanban`, `Accessibility` |
| **SMARTCV-9** | Story | Thêm Job vào danh sách theo dõi | Từ trang Jobs có thể tạo/cập nhật application tracker, ngăn tạo trùng cho cùng người dùng và job; cho phép liên kết CV đã chọn nhưng không tự tuyên bố đã nộp nếu người dùng chưa xác nhận. | 3 | `Product`, `UI` |
| **SMARTCV-10** | Story | Lịch phỏng vấn & ghi chú tuyển dụng | Lưu múi giờ/ngày giờ, ghi chú và nhắc hẹn có thể bật/tắt; có quyền riêng tư và xóa/sửa; liên kết tới phiên luyện tập theo đúng Job/CV. Không gửi thông báo ngoài ứng dụng nếu chưa cấu hình kênh và consent. | 3 | `Product`, `Interview` |
| **SMARTCV-NCKH-5** | Task | Viết tổng quan và phương pháp nghiên cứu | Trình bày câu hỏi nghiên cứu, giả thuyết, baseline, dataset, tiêu chí loại trừ, protocol, thiết lập phần cứng/phần mềm và rủi ro thiên lệch. Sơ đồ kiến trúc khớp với mã nguồn đã triển khai. | 5 | `NCKH`, `Paper` |
| **SMARTCV-NCKH-6** | Task | Phân tích và viết kết quả thực nghiệm | Báo cáo số liệu thực đo, số lần chạy, độ phân tán/khoảng tin cậy phù hợp; giải thích trường hợp không cải thiện và giới hạn dataset. Không điền số liệu giả định; mỗi bảng/biểu đồ truy được về raw result. | 5 | `NCKH`, `Paper` |

---

### 🏃 SPRINT 4 (Tuần 4): Voice AI & Mốc báo cáo NCKH

*Mục tiêu sản phẩm: cung cấp phản hồi luyện nói có thể hiểu và không đánh giá quá mức từ dữ liệu nhiễu.*  
*Mục tiêu NCKH: hoàn thành bản báo cáo/slide theo hạn thực tế; việc bảo vệ phụ thuộc lịch của đơn vị.*

| Mã tham chiếu | Issue Type | Summary | Description & Acceptance Criteria | Story Points | Labels |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **SMARTCV-11** | Story | Đo tốc độ nói (WPM) trong phiên luyện tập | Tính WPM từ transcript và thời lượng nói thực, loại khoảng dừng dài theo quy tắc công bố; phân biệt chỉ số ước lượng với đo âm học. Ngưỡng chậm/vừa/nhanh phải cấu hình và được ghi là gợi ý luyện tập, không phải đánh giá năng lực tuyệt đối. Xử lý transcript rỗng/lỗi STT. | 5 | `Product`, `Voice` |
| **SMARTCV-12** | Story | Phân tích từ ngập ngừng | Đếm từ đệm tiếng Việt/Anh sau khi có transcript cuối; xử lý biến thể, từ nằm trong từ khác và lặp do STT. Cho người dùng xem/sửa transcript; hiển thị số liệu theo phiên và nêu rõ sai số nhận dạng có thể ảnh hưởng kết quả. | 3 | `Product`, `Voice` |
| **SMARTCV-13** | Story | Webcam mock interview (tùy chọn, cần consent) | Camera mặc định tắt; chỉ bật sau khi người dùng chủ động cho phép; xử lý trên thiết bị nếu khả thi, không lưu/gửi video mặc định. Nếu phân tích hướng nhìn, mô tả đây là tín hiệu gần đúng, không suy luận tính cách/trung thực. Có luồng luyện tập đầy đủ khi từ chối camera và nút dừng/xóa dữ liệu phiên. | 5 | `Product`, `AI-Vision`, `Privacy` |
| **SMARTCV-NCKH-7** | Task | Thiết kế slide báo cáo NCKH | Chuẩn bị slide theo thời lượng và mẫu của đơn vị; sơ đồ, số liệu, trích dẫn và kết luận khớp báo cáo. Dành thời gian cho demo/backup video và kiểm tra font/hiển thị. | 5 | `NCKH`, `Slide` |
| **SMARTCV-NCKH-8** | Task | Tổng duyệt Q&A và kiểm tra báo cáo | Lập câu hỏi phản biện về dataset, metric, latency, privacy, bias và giới hạn; chạy lại các số liệu quan trọng, kiểm tra nguồn trích dẫn và chuẩn bị phương án nếu demo lỗi. Không dùng “bảo vệ thành công” làm acceptance criteria vì kết quả phụ thuộc hội đồng. | 3 | `NCKH`, `Defense` |

---

### 🏃 SPRINT 5 (Tuần 5): Public Portfolio, QR vCard & Analytics

*Mục tiêu sản phẩm: chia sẻ hồ sơ có kiểm soát và đo hiệu quả sử dụng.*

| Mã tham chiếu | Issue Type | Summary | Description & Acceptance Criteria | Story Points | Labels |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **SMARTCV-14** | Story | Portfolio/CV công khai có slug | Tái sử dụng cơ chế public CV hiện có nếu phù hợp; bổ sung slug dễ chia sẻ, responsive, quyền bật/tắt công khai, thu hồi link và tùy chọn passcode. Không để lộ CV riêng tư qua ID đoán được; robots/noindex là thiết lập rõ ràng, không thay thế authorization. | 5 | `Product`, `Web`, `Privacy` |
| **SMARTCV-15** | Story | Mã QR vCard | Sinh QR chứa thông tin người dùng chủ động chọn chia sẻ; preview dữ liệu trước khi tải/lưu danh bạ; không mặc định nhúng email/điện thoại riêng tư. Kiểm thử quét trên iOS/Android và bản in. | 3 | `Product`, `QR`, `Privacy` |
| **SMARTCV-16** | Story | Analytics lượt xem CV | Tận dụng bộ đếm lượt xem hiện có nếu phù hợp; định nghĩa unique/total view, lọc bot và lượt xem của chính chủ. Không thu thập vị trí địa lý chính xác mặc định; nếu cần thống kê vùng thì dùng dữ liệu tổng hợp, nêu mục đích/thời hạn lưu và tuân thủ consent/chính sách riêng tư. | 5 | `Product`, `Analytics`, `Privacy` |

---

### 🏃 SPRINT 6 (Tuần 6): Salary Insights, triển khai & tổng duyệt đồ án

*Mục tiêu sản phẩm: đóng gói bản demo có tài liệu vận hành và giới hạn rõ.*

| Mã tham chiếu | Issue Type | Summary | Description & Acceptance Criteria | Story Points | Labels |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **SMARTCV-17** | Story | Salary Insights theo dữ liệu có nguồn | Chỉ đưa ra khoảng tham khảo khi có dataset/nguồn lương được phép sử dụng, có thời điểm và khu vực; giải thích yếu tố đầu vào, cỡ mẫu và khoảng bất định. Không gọi là dự đoán thị trường nếu chỉ dùng LLM suy diễn từ CV; cho phép không hiển thị khi dữ liệu không đủ. | 5 | `Product`, `AI-Salary`, `Data` |
| **SMARTCV-18** | Task | Đóng gói Docker Compose | Xác định container, health check, volume, secrets, migration, giới hạn tài nguyên và hướng dẫn khởi động/dừng/backup. Ghi rõ Edge TTS/Gemini và tải model có thể cần Internet. Chỉ tuyên bố chạy offline nếu mọi dịch vụ cloud được thay bằng lựa chọn local, model đã có sẵn và đã kiểm thử trên máy đích; kiểm tra license/redistribution của từng thành phần. | 5 | `DevOps`, `Docker` |
| **SMARTCV-19** | Task | E2E, bảo mật và nghiệm thu đồ án | Chạy checklist các luồng chính, phân quyền, CSRF, upload, quyền riêng tư, lỗi dịch vụ AI, migration/backup/restore và responsive. Lưu kết quả test, danh sách lỗi còn mở, hướng dẫn demo và tài liệu cài đặt. Nghiệm thu theo checklist, không dùng việc “bảo vệ thành công” làm tiêu chí kỹ thuật. | 3 | `Testing`, `Security`, `Defense` |

---

### Luồng bổ sung xuyên suốt: Bảo mật và vận hành AI

| Mã tham chiếu | Issue Type | Summary | Description & Acceptance Criteria | Story Points | Labels |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **SMARTCV-20** | Task | Chính sách dữ liệu và consent cho AI | Lập sơ đồ dữ liệu cho CV import, Gemini/Ollama, Edge TTS, STT và camera; xác định dữ liệu rời thiết bị, nơi xử lý/lưu, thời hạn xóa và cách người dùng rút consent. Kiểm tra log không chứa audio/PII; cung cấp thông báo phù hợp tại điểm sử dụng. Chặn phát hành tính năng có dữ liệu nhạy cảm khi chưa xác định chính sách. | 5 | `Security`, `Privacy`, `AI` |
| **SMARTCV-21** | Task | Quản lý cấu hình, health check và khôi phục | Tách secrets khỏi cấu hình được commit; kiểm tra readiness của Web/Python/DB/Ollama, timeout và degraded mode; tài liệu backup/restore, phiên bản model và quy trình nâng cấp. Có hướng dẫn kiểm tra môi trường mới từ đầu. | 5 | `DevOps`, `Security`, `Operations` |

---

## III. PHƯƠNG PHÁP VÀ TIÊU CHÍ NGHIỆM THU NCKH

1. **Chốt câu hỏi nghiên cứu trước khi chạy:** ví dụ hybrid matcher có cải thiện chất lượng xếp hạng CV-JD so với baseline từ khóa/bi-encoder hay không, và chi phí latency/tài nguyên là bao nhiêu.
2. **Khóa protocol:** phiên bản code/model, tiền xử lý, tập dữ liệu, split, tham số và phần cứng phải được ghi lại; không điều chỉnh theo kết quả test cuối.
3. **Chọn metric theo mục tiêu:** ranking dùng MRR, NDCG@K, Precision@K, Recall@K; classification dùng Precision/Recall/F1 với ngưỡng và confusion matrix đã định nghĩa. Không gộp các loại metric thành một điểm nếu không có lý do rõ.
4. **Benchmark hiệu năng:** đo cold/warm latency P50/P95, throughput phù hợp tác vụ, RAM/VRAM, thời gian xử lý theo độ dài audio; tách thời gian mạng, model và proxy khi có thể.
5. **Tái lập:** lưu script, raw results, cấu hình và seed; báo cáo số lần lặp, cách tổng hợp và sai số. Không ghi nhận số đo ước tính như kết quả thực nghiệm.
6. **Đạo đức và quyền dữ liệu:** chỉ dùng CV/JD có quyền xử lý; ẩn danh dữ liệu trước khi đưa vào phụ lục/chia sẻ; hạn chế truy cập và quy định xóa dữ liệu.

---

## IV. HƯỚNG DẪN QUẢN LÝ TRÊN JIRA

1. Tạo project và các Epic; Jira tự cấp Epic Key/Issue Key. Mã `EPIC-*` và `SMARTCV-*` trong tài liệu chỉ để đối chiếu khi nhập, không phải key Jira được đảm bảo.
2. Khi nhập backlog, map các trường Summary, Issue Type, Description/Acceptance Criteria, Story Points, Labels, Epic/Parent, Priority, Assignee và Sprint. Có thể dùng CSV import; kiểm tra mapping và encoding tiếng Việt trước khi tạo hàng loạt.
3. Tạo sprint theo ngày/hạn thực tế và velocity của nhóm; không ép toàn bộ 116 điểm vào sáu tuần nếu capacity không đáp ứng. Chốt dependency, người phụ trách và mục tiêu sprint trước khi start.
4. Dùng trạng thái phù hợp với quy trình nhóm, ví dụ `To Do → In Progress → Code Review/QA → Done`; thống nhất Definition of Done gồm review, test, bảo mật cần thiết, tài liệu và cập nhật nhật ký.
5. Burndown chỉ phản ánh tiến độ khi issue, estimate và sprint được cập nhật nhất quán; không xem biểu đồ là bằng chứng duy nhất cho chất lượng hoặc kết quả NCKH.

---

## V. NGUYÊN TẮC CẬP NHẬT BACKLOG

- Khi rà soát hoặc triển khai phát hiện trạng thái, đổi mới hoặc phụ thuộc khác thực tế, cập nhật issue tương ứng và ghi ngày/trạng thái trong Jira; không nhân đôi issue chỉ vì một phần tính năng đã có.
- Giữ issue hoàn thành trong backlog với trạng thái/Resolution phù hợp để truy vết; không xóa lịch sử.
- Nếu thay đổi schema, tích hợp cloud, camera, lưu audio/PII hoặc license dịch vụ, phải bổ sung dependency, rủi ro, yêu cầu phê duyệt và tiêu chí kiểm thử trước khi triển khai.
- Mỗi issue cần có người phụ trách, mức ưu tiên, tiêu chí nghiệm thu đo được và estimate được nhóm xác nhận trước khi đưa vào sprint.
