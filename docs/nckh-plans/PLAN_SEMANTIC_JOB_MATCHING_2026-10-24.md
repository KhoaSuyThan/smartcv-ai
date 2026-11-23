# Kế hoạch coding: Nâng cấp so khớp CV – Việc làm bằng AI ngữ nghĩa

**Ngày dự kiến thực hiện:** 24/10/2026  
**Phạm vi:** Trang ứng viên `/Home/Jobs` — chọn CV và xếp hạng tin việc làm theo mức độ phù hợp.  
**Mục tiêu trong ngày:** Làm prototype chạy được, so sánh được với cách hiện tại và có ca kiểm chứng chống lỗi một từ khóa trùng dẫn tới 100%. Chỉ chuyển thành mặc định nếu đạt tiêu chí nghiệm thu.

---

## 1. Mục tiêu sản phẩm

Thay cách tính hiện tại dựa chủ yếu trên `Contains` bằng quy trình kết hợp:

1. Mô hình Sentence-Transformers biểu diễn nội dung CV và JD thành vector để tìm mức liên quan về ngữ nghĩa, kể cả khi diễn đạt khác từ.
2. Bộ chấm tiêu chí kiểm tra kỹ năng/yêu cầu có bằng chứng trong CV, kinh nghiệm và các trường thông tin có sẵn.
3. Kết quả giải thích được: nội dung liên quan, yêu cầu có bằng chứng, yêu cầu chưa thấy bằng chứng và dữ liệu còn thiếu.

**Không diễn giải điểm thành xác suất được tuyển dụng.** Điểm tương đồng ngữ nghĩa không tự nó chứng minh ứng viên có kỹ năng. Nếu tập đánh giá chưa đủ để hiệu chỉnh điểm, giao diện dùng nhãn mức phù hợp và ghi rõ đây là ước lượng.

## 2. Hiện trạng đã xác minh trong repo

- `Controllers/HomeController.cs` action `Jobs` lấy CV người dùng, trích kỹ năng rồi tính điểm cho từng tin bằng `CalculateMatchScore`. Hàm này đang so khớp chuỗi với title/description/requirements; điểm cho phép 100%.
- `AiMatchService/main.py` đã khởi tạo Sentence-Transformers `paraphrase-multilingual-MiniLM-L12-v2`, có vector cache và endpoint SmartMatch hai vòng.
- `/SmartMatch` đang dùng embedding để lấy Top-K CV, sau đó ATS scorer tính kỹ năng, bằng chứng, kinh nghiệm và học vấn. Phần ATS hiện vẫn dùng từ khóa/từ đồng nghĩa và heuristic; không phải mô hình hiểu biết hoàn hảo.
- `Views/Home/Jobs.cshtml` đang hiển thị badge phù hợp và tooltip giải thích từ khóa; đây là nơi cần hiển thị kết quả mới.
- Docker Compose hiện có SQL Server, app và AI service; môi trường dev cần AI FastAPI khả dụng tại URL cấu hình.

## 3. Phạm vi trong ngày

### Làm trong MVP

- Tạo đường xử lý matching ngữ nghĩa cho **một CV đã chọn với các tin việc làm hiện ra sau bộ lọc**.
- Dùng chung mô hình embedding hiện có; không tải mô hình mới và không thêm gói ngoài.
- Giữ bộ lọc vị trí, công ty, từ khóa, phân trang và sắp xếp hiện tại.
- Có fallback dễ hiểu nếu AI service mất kết nối hoặc CV không đủ dữ liệu.
- Giữ thuật toán hiện tại làm đường đối chiếu cho đánh giá; không xóa trước khi kết quả mới được kiểm chứng.

### Chưa làm trong ngày

- Không sửa schema, thêm bảng/cột/index hoặc migration.
- Không gọi LLM đám mây; không đưa CV chứa PII ra dịch vụ ngoài.
- Không triển khai cross-encoder, fine-tuning hoặc học từ lịch sử tuyển dụng.
- Không tuyên bố “chuẩn ATS”, “độ chính xác X%” hoặc “AI hiểu hoàn toàn CV” nếu chưa có benchmark đủ nhãn.
- Không đồng nhất hai luồng: trang Việc làm xếp hạng **job cho một candidate**; SmartMatch xếp hạng **candidate cho một job**. Có thể tái sử dụng model/ý tưởng, không bê nguyên endpoint và scoring logic.

## 4. Thiết kế kỹ thuật đề xuất

### 4.1 Chuẩn bị dữ liệu

Tạo DTO request/response riêng cho job matching; truyền dữ liệu tối thiểu:

- CV: chức danh, kỹ năng, tóm tắt, kinh nghiệm/dự án đã trích được từ `JsonContent` và/hoặc phần text sẵn có.
- Job: ID, title, description, requirements, location, salary/deadline nếu có.
- Không gửi tên, email, điện thoại, địa chỉ cá nhân hay avatar cho mô hình.

Nếu CV là PDF upload nhưng repo chưa có text parse dùng lại được ở luồng này, đánh dấu CV là “chưa hỗ trợ phân tích nội dung” thay vì giả lập điểm.

### 4.2 Matching theo nhiều tín hiệu

- **Semantic relevance:** embedding CV và JD với model sẵn có; cosine similarity dùng để xếp hạng tương đối.
- **Evidence coverage:** kiểm tra yêu cầu JD có bằng chứng trong phần kỹ năng/kinh nghiệm/dự án. Từ đồng nghĩa chỉ là một nguồn hỗ trợ, không được làm toàn bộ điểm.
- **Role alignment:** liên quan giữa chức danh CV và vị trí tuyển dụng.
- **Known constraints:** địa điểm/hình thức/kinh nghiệm chỉ tham gia khi có dữ liệu đáng tin cậy ở cả hai phía; thiếu dữ liệu là “chưa rõ”, không tự phạt ứng viên.

Với thời lượng một ngày, bắt đầu bằng semantic ranking + evidence coverage rõ ràng. Không đưa thêm các chiều có dữ liệu chất lượng thấp chỉ để tạo cảm giác nhiều tiêu chí.

### 4.3 Điểm số và giải thích

- Không để một kỹ năng đơn lẻ tạo điểm 100%.
- Trả kèm các trường `matchedEvidence`, `missingEvidence`, `semanticRelevance`, `dataCompleteness` và phiên bản thuật toán để dễ debug.
- Điểm tổng hợp/nhãn phải được đối chiếu với tập ví dụ gán nhãn. Không chuyển cosine thẳng thành “phần trăm phù hợp” như thể là xác suất.
- UI nêu đây là gợi ý tham khảo, cho phép mở phần “Vì sao phù hợp?” để xem căn cứ và phần chưa có bằng chứng.

### 4.4 Tương thích và fallback

- AI API lỗi/timeout: giữ trang việc làm dùng được, báo rõ không tính được gợi ý AI; có thể fallback sang sắp xếp mới nhất, không âm thầm coi keyword score cũ là điểm AI.
- Chưa đăng nhập/chưa có CV/CV rỗng: không gửi request matching; hiển thị hướng dẫn tạo/chọn CV.
- Giới hạn batch theo các job trong trang hiện tại để giữ latency. Không tải tất cả job vào RAM chỉ để sort nếu dữ liệu tăng lớn; nếu muốn sort toàn bộ thì cần thiết kế API/phân trang riêng.

## 5. Các bước triển khai trong ngày

### Bước 1 — Chốt bộ ví dụ và baseline (45–60 phút)

1. Chọn 10–20 cặp CV–JD có thể dùng hợp pháp; ẩn danh nếu cần.
2. Gán nhãn thủ công: phù hợp cao / một phần / thấp và ghi lý do.
3. Thêm ca cố ý gây lỗi: CV chỉ nhắc Vue một lần nhưng JD Backend .NET yêu cầu C#, ASP.NET Core, SQL/EF; CV có kinh nghiệm triển khai hệ thống .NET nhưng dùng câu chữ khác; CV rỗng/thiếu phần kinh nghiệm.
4. Ghi kết quả thuật toán hiện tại để làm baseline.

**Điều kiện dừng:** Nếu chưa có dữ liệu/nhãn, chỉ làm prototype nội bộ và không bật làm mặc định.

### Bước 2 — Rà soát dữ liệu CV có thể trích xuất (45 phút)

1. Kiểm tra các cấu trúc `JsonContent` thực tế: general, skills, experience, project.
2. Xác định luồng CV upload PDF có text sẵn hay không.
3. Viết hàm dựng text sạch có giới hạn kích thước; loại PII không cần thiết.
4. Ghi nhận CV không parse được thay vì trả điểm 0 giả.

### Bước 3 — Tạo endpoint thử nghiệm trong AI service (1.5–2 giờ)

1. Thêm request model chứa text CV và danh sách job đã lọc; response giữ job ID, similarity và phần metadata phục vụ explanation.
2. Reuse `model.encode`; encode CV/JD theo batch khi hợp lý; chuẩn hóa embedding và tính cosine.
3. Giữ phần evidence/skill coverage tách riêng khỏi cosine để kiểm tra được tác động từng thành phần.
4. Thêm kiểm tra input rỗng, giới hạn số job/độ dài text, xử lý lỗi payload.
5. Ghi latency và model ID/version vào log, không log nguyên CV/PII.

### Bước 4 — Nối backend C# (1.5–2 giờ)

1. Tạo DTO có kiểu rõ ràng và HTTP client có timeout/serialization thống nhất.
2. Trong `HomeController.Jobs`, chỉ gọi matching khi user có CV hợp lệ và có danh sách job của trang hiện tại.
3. Giữ bộ lọc server-side và phân trang. Xử lý sort theo match trong phạm vi trang; nếu yêu cầu sort toàn bộ kết quả, dừng và thiết kế lại để không tải toàn bộ tập job tùy tiện.
4. Bắt lỗi service và trả trạng thái không có AI score; không làm hỏng trang danh sách.
5. Không đổi database.

### Bước 5 — Hiển thị kết quả (1–1.5 giờ)

1. Thay badge “Phù hợp 100%” dễ gây hiểu nhầm bằng mức phù hợp có giải thích.
2. Thêm popover/details: “Bằng chứng tìm thấy”, “Chưa thấy bằng chứng”, “Thông tin CV còn thiếu”.
3. Phân biệt rõ “chưa đủ dữ liệu” với “mức liên quan thấp”.
4. Kiểm tra light/dark, mobile và keyboard accessibility.

### Bước 6 — Đánh giá, sửa và quyết định bật/tắt (1.5–2 giờ)

1. Chạy bộ ca thủ công/automated theo dữ liệu đã chọn và cùng điều kiện baseline.
2. Kiểm tra false positive: một từ/công nghệ trong CV không được làm kết quả thành phù hợp cao.
3. Kiểm tra semantic positive: kinh nghiệm phù hợp dùng cách diễn đạt khác vẫn được xếp gần hơn kết quả không liên quan.
4. Đo latency median và p95 trên máy dev; thử AI service down và CV không đủ dữ liệu.
5. Nếu tiêu chí chưa đạt, để sau feature flag/không bật mặc định và ghi nhận lỗi cần xử lý.

## 6. Ca kiểm thử và tiêu chí nghiệm thu

| Ca | Đầu vào | Kết quả mong đợi |
|---|---|---|
| Từ khóa đơn lẻ gây dương tính giả | CV chỉ có “Vue”; JD Backend .NET với nhiều kỹ năng bắt buộc khác | Không xếp vào mức phù hợp cao; UI nói rõ thiếu bằng chứng cho yêu cầu chính. |
| Ngữ nghĩa tương đương | CV mô tả xây API, thiết kế service và tối ưu SQL; JD dùng cụm từ khác nhưng vai trò tương ứng | Kết quả có liên quan được xếp trên CV không liên quan; explanation trích đúng đoạn/bằng chứng hiện có. |
| Chỉ liệt kê công nghệ | CV liệt kê .NET/SQL nhưng không có mô tả ứng dụng thực tế | Không coi tương đương mức đã chứng minh qua dự án; phân biệt “đã nêu” với “có bằng chứng thực hành”. |
| Thiếu dữ liệu | CV rỗng hoặc parse thất bại | Hiện “chưa đủ dữ liệu”, không phát sinh 0% giả hay lỗi trang. |
| AI service lỗi | FastAPI dừng/timeout | Trang vẫn tải danh sách và bộ lọc; không gắn nhãn AI hoặc điểm cũ gây nhầm. |
| Bộ lọc/phân trang | Chọn công ty/vị trí/địa điểm rồi sang trang tiếp | Tham số bộ lọc được giữ; kết quả matching chỉ áp dụng cho đúng danh sách job tương ứng. |
| Quyền riêng tư | Tạo payload/log | Không gửi tên, email, điện thoại, địa chỉ cá nhân; không log nguyên nội dung CV. |

**Điều kiện để bật điểm số mới:** ca dương tính giả chủ chốt đạt; không có lỗi trang khi service down; nhãn/xếp hạng trên bộ ví dụ không kém baseline; có latency đo được. Bộ 10–20 cặp chỉ là sanity check, chưa đủ để tuyên bố độ chính xác tổng quát.

## 7. Rủi ro/điểm cần quyết định

- **Model multilingual MiniLM** hiện có có thể hoạt động kém với CV/JD tiếng Việt dài hoặc câu kỹ thuật trộn Việt–Anh. Cần đo trước khi kết luận; không thay model ngay trong ngày.
- **Cosine similarity không phải xác suất phù hợp.** Chọn threshold bằng dữ liệu gán nhãn, không chọn ngưỡng theo cảm giác.
- **Heuristic trích kỹ năng hiện tại** có thể bỏ sót tên kỹ năng và quan hệ phụ thuộc; cần tách việc cải thiện extraction khỏi semantic retrieval để biết lỗi nằm ở đâu.
- **Cỡ tập đánh giá nhỏ** chỉ xác nhận được các ca cơ bản, chưa đại diện thị trường lao động.
- **Endpoint SmartMatch hiện tại** là chiều recruiter → ranking CV; không tái sử dụng nguyên API hay score trực tiếp cho chiều candidate → ranking job.
- Nếu muốn thêm bảng lưu skill/feedback hoặc thay schema, lập plan database riêng và xin xác nhận theo quy tắc dự án trước khi sửa.

## 8. Kết quả cần có cuối ngày

- Prototype matching ngữ nghĩa chạy trên một CV và danh sách job đã lọc, hoặc ghi rõ blocker kỹ thuật nếu dữ liệu CV không trích xuất được.
- Bảng đối chiếu kết quả mới và baseline trên bộ ca nhỏ có nhãn.
- UI giải thích được tín hiệu và không hiển thị 100% do một từ trùng.
- Kết quả kiểm tra build và kịch bản lỗi AI service.
- Cập nhật `CHANGELOG.md` và `AI_USAGE_LOG.md` theo quy định repo nếu đã chỉnh sửa.

## 9. Tham khảo

- Indeed mô tả matching dựa trên kỹ năng, kinh nghiệm, sở thích, yêu cầu việc làm và học từ kết quả ứng tuyển/tuyển dụng: https://www.indeed.com/news/releases/how-indeed-job-matching-works
- LinkedIn mô tả đối chiếu hồ sơ/CV với tiêu chí bắt buộc và ưu tiên, kèm tóm tắt insight: https://www.linkedin.com/help/linkedin/answer/a7120158
- Google Cloud Talent Solution mô tả ML search, dữ liệu job có cấu trúc, suy luận title/seniority/industry và hỗ trợ đa ngôn ngữ: https://docs.cloud.google.com/talent-solution/job-search/v4beta1/docs
- ESCO Handbook mô tả taxonomy nghề nghiệp/kỹ năng và quan hệ giữa concept với nhiều term: https://esco.ec.europa.eu/system/files/2021-07/Handbook.pdf

> Các nguồn trên mô tả khả năng/tính năng công khai, không tiết lộ đầy đủ thuật toán nội bộ. Kế hoạch SmartCV là thiết kế tham khảo có kiểm chứng riêng, không khẳng định tái tạo công nghệ của các nền tảng đó.
