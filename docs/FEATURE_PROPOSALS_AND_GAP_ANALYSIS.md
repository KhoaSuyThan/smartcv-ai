# 📊 PHÂN TÍCH KHOẢNG TRỐNG TÍNH NĂNG & ĐỀ XUẤT NÂNG CẤP SMARTCV AI
## (BENCHMARKING & FEATURE GAP ANALYSIS REPORT)

> **Mã tài liệu:** `DOC-SMARTCV-GAP-ANALYSIS-2026`  
> **Ngày khởi tạo:** 08/11/2026  
> **Mục tiêu:** Đối chiếu hệ thống **SmartCV AI** với các nền tảng tuyển dụng và công cụ AI CV hàng đầu (TopCV, VietnamWorks, Jobscan, Rezi, Teal, Google Interview Warmup), tổng hợp danh mục tính năng còn thiếu, phân tích giá trị thực tế và đề xuất các gói nâng cấp ưu tiên phục vụ bảo vệ khóa luận / thương mại hóa.

---

## 🧭 I. ĐỐI CHIẾU NĂNG LỰC CỐT LÕI (CURRENT VS. INDUSTRY LEADERS)

### 1. Năng lực hiện có cần kiểm chứng theo cấu hình triển khai
- **Local Multi-Model AI Framework (có thể giảm phụ thuộc API và hạn chế gửi dữ liệu ra ngoài):**
  - Vòng 1: Phễu lọc vector dùng `paraphrase-multilingual-MiniLM-L12-v2` và `CV_Vector_Cache_384d.npy`; tốc độ **`< 0.05 giây`** cần ghi rõ cách đo, môi trường và điều kiện cache trước khi xem là benchmark.
  - Vòng 2: Động cơ ATS chấm điểm ngữ cảnh sâu, phân biệt Proven Skills vs Declared Skills (chống nhồi từ khóa), cơ chế Knockout và độ hao mòn thời gian.
  - Phỏng vấn ảo: Tích hợp Qwen qua Ollama; tốc độ ~35 tokens/s chỉ nên nêu cùng cấu hình máy và cách đo cụ thể.
- **Ẩn danh hóa dữ liệu (PII Protection):** Có pipeline Regex + Entity Extraction; cần đánh giá độ bao phủ với CV nhiều định dạng, metadata và log. Đây là biện pháp giảm rủi ro, không phải bảo đảm loại bỏ mọi dữ liệu định danh.
- **Chấm điểm STAR định lượng:** Tách độc lập 4 điểm số $S - T - A - R$ ra các cột CSDL (`StarSituationScore`, `StarTaskScore`, `StarActionScore`, `StarResultScore`) kèm trợ lý viết lại tiếng Anh (English Polishing).
- **Bộ dữ liệu phục vụ nghiên cứu:** Tài liệu dự án ghi nhận 325 JD và 3.320 CV; cần trích nguồn dữ liệu, quy trình làm sạch/ẩn danh và phân biệt tập benchmark với dữ liệu vận hành.
- **Trình tạo CV Vue 3 hiện đại:** Kéo thả linh hoạt, hơn 30 mẫu CV chuyên nghiệp, xuất PDF A4 chuẩn in ấn.

---

## 🔍 II. BẢNG SO SÁNH HIỆN TRẠNG VÀ KHOẢNG TRỐNG (ĐÃ ĐỐI CHIẾU MÃ NGUỒN)

### 1. Phân hệ Ứng viên (Candidate Experience)

| STT | Tính năng | Chuẩn thị trường (TopCV / Jobscan / Rezi) | Hiện trạng SmartCV | Đánh giá & Khoảng trống |
| :---: | :--- | :--- | :--- | :--- |
| **1.1** | **Bóc tách CV vào Editor (AI Resume Import)** | Tải CV PDF/DOCX, xem trước trường đã nhận diện, sửa lỗi và xác nhận trước khi điền vào editor. | Đã có tải PDF, trích xuất/ẩn danh văn bản và lưu hồ sơ phục vụ matching; `ResumeDataExtractor.cs` hỗ trợ trích xuất hồ sơ. Chưa thấy luồng xác nhận dữ liệu có cấu trúc rồi đổ vào Vue CV Builder. | Khoảng trống là ánh xạ dữ liệu có cấu trúc, kiểm tra độ tin cậy và trải nghiệm xác nhận; không phải chức năng tải PDF/trích xuất văn bản từ đầu. Tránh cam kết thời gian/độ chính xác chưa đo. |
| **1.2** | **Gợi ý tối ưu CV theo JD trong Editor** | Gợi ý từ khóa/bullet theo JD và cho ứng viên duyệt từng thay đổi trước khi áp dụng. | Đã có matching ở trang việc làm/SmartMatch và công cụ so khớp trong CV Builder; chưa thấy luồng gợi ý ATS có thể áp dụng trực tiếp, có kiểm soát vào từng mục CV. | Tích hợp insight vào editor; bảo đảm nội dung đề xuất dựa trên kinh nghiệm thật và người dùng chủ động chấp thuận. |
| **1.3** | **Nâng cấp Thư xin việc AI (AI Cover Letter)** | Sinh thư cá nhân hóa theo CV, JD và vị trí ứng tuyển; cho phép chỉnh sửa, lưu lại và xuất bản. | **Đã có** trong Vue CV Builder: lấy dữ liệu CV và JD/công ty để gọi AI; có sao chép/tải văn bản. | Không còn là khoảng trống cơ bản. Nên cải thiện kiểm soát nội dung bịa đặt, lưu phiên bản và xuất định dạng chuyên nghiệp. |
| **1.4** | **Phỏng vấn mô phỏng bằng giọng nói** | Cho phép ứng viên chọn nhập văn bản hoặc dùng micro/đọc câu hỏi bằng giọng nói, kèm trạng thái quyền micro và phương án dự phòng. | Đã có chat và trắc nghiệm; chưa thấy tích hợp STT/TTS trong `PracticeChat.cshtml`. | Có thể nâng trải nghiệm, nhưng cần xử lý hỗ trợ trình duyệt, quyền riêng tư ghi âm và chất lượng nhận dạng tiếng Việt. |

---

### 2. Phân hệ Nhà tuyển dụng (Recruiter Experience)

| STT | Tính năng | Chuẩn thị trường (TopCV ATS / Greenhouse) | Hiện trạng SmartCV | Đánh giá & Khoảng trống |
| :---: | :--- | :--- | :--- | :--- |
| **2.1** | **Kanban quản lý ứng viên** | Kéo thả ứng viên giữa các trạng thái tuyển dụng, có lọc theo tin và lưu trạng thái phía máy chủ. | Có trang quản lý danh sách ứng viên/trạng thái; chưa thấy Kanban kéo thả trong phần mã đã rà soát. | Cải thiện khả năng quan sát pipeline; cần giữ phân quyền theo nhà tuyển dụng và lịch sử thay đổi trạng thái. |
| **2.2** | **So sánh ứng viên song song** | So sánh 2–3 hồ sơ theo kỹ năng có bằng chứng, kinh nghiệm và điểm matching cùng nguồn giải thích. | Có lưu ứng viên và kết quả SmartMatch; chưa thấy màn hình so sánh đa ứng viên. | Nên thiết kế để hỗ trợ quyết định, không tự động xếp hạng tuyệt đối; tránh biểu đồ gây cảm giác chính xác hơn dữ liệu. |
| **2.3** | **Hoàn thiện lịch phỏng vấn và tích hợp lịch** | Đặt lịch, thông báo hai bên, hỗ trợ liên kết họp và tệp lịch `.ics`; đồng bộ lịch bên ngoài là năng lực nâng cao. | **Đã có một phần:** nhà tuyển dụng đặt lịch; ứng viên xem lịch trong khu vực đơn ứng tuyển. Chưa xác minh có `.ics`, tích hợp lịch hoặc gửi email kèm liên kết họp. | Hoàn thiện thông báo email, múi giờ, hủy/đổi lịch và tệp `.ics` trước khi cân nhắc tích hợp Google/Microsoft Calendar. |
| **2.4** | **Xuất báo cáo đánh giá ứng viên/phỏng vấn** | Xuất báo cáo có nguồn dữ liệu, điểm khớp, bằng chứng kỹ năng và đánh giá STAR để chia sẻ nội bộ. | Điểm STAR và tổng kết hiện có trên màn hình chat; chưa xác nhận chức năng xuất PDF báo cáo ứng viên. CV Builder có xuất PDF CV riêng. | Xây dựng báo cáo tải xuống có phạm vi quyền truy cập rõ ràng; phân biệt báo cáo đánh giá với PDF CV. |

---

### 3. Phân hệ Kỹ thuật, Hạ tầng & Realtime

| STT | Tiêu chí | Chuẩn thị trường | Hiện trạng SmartCV | Đánh giá & Khoảng trống |
| :---: | :--- | :--- | :--- | :--- |
| **3.1** | **Độ tin cậy thông báo realtime** | Đẩy sự kiện nghiệp vụ qua kết nối realtime, đồng thời bảo đảm người dùng vẫn nhận được thông báo khi mất kết nối. | **Đã có:** chuông/API thông báo và sự kiện `ReceiveNotification` qua `UserSessionHub`; không cần tạo hub riêng chỉ vì tên gọi. | Kiểm thử reconnect, thông báo trùng/mất và tải lại trạng thái; bổ sung cơ chế fallback/polling nếu cần. |
| **3.2** | **Đóng gói Docker và khả năng chạy offline** | Khởi chạy có hướng dẫn, health check, dữ liệu bền vững và tài liệu tài nguyên phần cứng; offline cần xác minh riêng toàn bộ model/phụ thuộc đã được nạp sẵn. | `docker-compose.yml` hiện có App, SQL Server và dịch vụ AI Python. Chưa thấy Ollama trong Compose. | Không khẳng định offline 100% chỉ từ cấu hình hiện tại. Cần lập quy trình nạp model, kiểm tra GPU/CPU, lưu trữ và chạy khi ngắt mạng. |
| **3.3** | **Báo cáo thực nghiệm tái lập được** | Báo cáo Precision@K/Recall@K, latency phân vị, tài nguyên, tập dữ liệu và cấu hình phần cứng; công bố cách tạo nhãn chuẩn và giới hạn đo. | Có kiểm thử matching và tệp baseline/comparison; chưa xác nhận báo cáo tổng hợp đủ phương pháp, phần cứng và kết quả tái lập. | Bổ sung protocol, ground truth, cách chia tập và kết quả đo thực tế. Không xem số liệu nêu ở phần I là benchmark đã xác minh nếu thiếu nguồn đo. |

---

## 🛡️ III. KHOẢNG TRỐNG SẢN PHẨM CẦN BỔ SUNG KHI SO VỚI NỀN TẢNG LỚN

Các điểm dưới đây là năng lực cần đánh giá và xác minh thêm; không khẳng định rằng toàn bộ đều chưa tồn tại nếu chưa rà soát đầy đủ từng luồng.

1. **Quyền riêng tư và quản trị dữ liệu:** làm rõ mục đích thu thập, cơ sở đồng ý, thời hạn lưu, xóa/tải dữ liệu cá nhân, quyền truy cập theo vai trò và xử lý sự cố lộ dữ liệu. Kiểm tra PII scrub trên PDF nhiều cột, metadata và log; ẩn danh không đồng nghĩa bảo mật tuyệt đối.
2. **AI có thể giải thích và có kiểm soát:** mỗi gợi ý matching cần nêu bằng chứng từ CV/JD, dữ liệu thiếu và độ bất định. Điểm AI chỉ hỗ trợ đánh giá; cần người tuyển dụng xem xét, tránh tự động loại ứng viên và kiểm tra sai lệch theo nhóm.
3. **Độ tin cậy và vận hành:** kiểm tra phân quyền chéo giữa nhà tuyển dụng, CSRF/XSS, rate limiting, xử lý lỗi AI, timeout, tác vụ dài, retry/idempotency, backup/restore, log/metrics và health check trong kịch bản tải thực tế.
4. **Khả năng mở rộng và chất lượng dữ liệu:** đo phân trang/tìm kiếm và matching ở quy mô tăng; tách dữ liệu benchmark/demo khỏi dữ liệu tuyển dụng thật; theo dõi nguồn, chất lượng và cập nhật JD/CV.
5. **Khả năng tiếp cận và trải nghiệm đa thiết bị:** kiểm thử trên điện thoại, bàn phím, trình đọc màn hình, tương phản màu; cung cấp trạng thái dễ hiểu khi trích xuất hoặc AI thất bại.
6. **Kỷ luật benchmark:** các con số 3.320 CV, 325 JD, `<0.05 giây` và `~35 tokens/s` là tuyên bố trong tài liệu/ghi chú; chưa đủ để kết luận benchmark tái lập nếu chưa kèm phần cứng, phiên bản model, batch, warm/cold cache, số lần chạy, phân vị latency và ground truth. Dẫn tới báo cáo thực nghiệm hoặc ghi rõ là số đo sơ bộ.

---

## 🎯 IV. ĐỀ XUẤT CÁC GÓI NÂNG CẤP THEO MỤC TIÊU TRIỂN KHAI

### 🟢 GÓI 1: TÍNH NĂNG "GÂY ẤN TƯỢNG MẠNH NHẤT" (HIGH IMPACT - WOW FACTOR)
> *Mục tiêu: Đạt điểm xuất sắc khi bảo vệ đồ án/khóa luận, tạo hiệu ứng thị giác và tính thực chiến cao nhất khi demo.*

1. **AI CV Import (Upload PDF CV cũ $\rightarrow$ Đổ dữ liệu vào Vue Editor):**
   - **Mô tả:** Mở rộng luồng upload/trích xuất hiện có thành parser dữ liệu có cấu trúc; hiển thị bản xem trước và cho ứng viên sửa, xác nhận trước khi điền vào Vue CV Builder.
   - **Demo:** Dùng một nhóm CV đại diện, báo cáo trường nhận diện đúng/sai và cho thấy người dùng có thể sửa trước khi lưu; không cam kết tốc độ/độ chính xác trước khi đo.
2. **Dashboard Radar Chart & Xuất Báo cáo PDF Đánh giá Phỏng vấn STAR:**
   - **Mô tả:** Sau khi kết thúc buổi phỏng vấn STAR (5–10 câu hỏi), hiển thị Dashboard tổng kết: Biểu đồ Radar 4 cánh ($S - T - A - R$), điểm trung bình, phân tích điểm mạnh/yếu, gợi ý cải thiện tiếng Anh và nút "Xuất báo cáo PDF".
   - **Demo:** Tóm tắt kết quả phiên STAR trên màn hình, biểu đồ 4 trụ cột và PDF tải xuống; chỉ hiển thị chứng nhận khi có tiêu chí cấp và dữ liệu xác thực.
3. **So sánh Đối đầu Ứng viên (Side-by-Side Comparison) trong SmartMatch:**
   - **Mô tả:** Thêm checkbox chọn 2–3 ứng viên trong Top kết quả SmartMatch $\rightarrow$ Bấm nút "So sánh" để mở Modal đối soát song song theo cột: Điểm tổng, Ma trận kỹ năng khớp/thiếu, Số năm kinh nghiệm thực chiến.

---

### 🟡 GÓI 2: TRẢI NGHIỆM TƯƠNG TÁC CAO (ENHANCED USER EXPERIENCE)
> *Mục tiêu: Nâng cao trải nghiệm người dùng, giúp hệ thống sinh động và hiện đại.*

4. **Tích hợp giọng nói vào Phòng Phỏng vấn:**
   - **Mô tả:** Tích hợp STT/TTS nếu trình duyệt và chính sách quyền riêng tư phù hợp; không giả định Web Speech API luôn offline hoặc được hỗ trợ đồng nhất:
     - Bấm micro để nói tiếng Việt/tiếng Anh $\rightarrow$ Tự động chuyển thành văn bản câu trả lời.
     - Nút "Phát âm câu hỏi" $\rightarrow$ Giọng đọc AI đọc to câu hỏi phỏng vấn.
5. **Bảng Kanban Quản lý Tuyển dụng cho Nhà tuyển dụng:**
   - **Mô tả:** Chuyển đổi giao diện danh sách ứng tuyển thành bảng kéo-thả Kanban với 4 cột trạng thái: *Đã nộp $\rightarrow$ Đang xem xét $\rightarrow$ Mời phỏng vấn $\rightarrow$ Tuyển dụng/Từ chối*.
   - **Kỹ thuật:** Sử dụng `SortableJS` hoặc HTML5 Drag & Drop kết hợp AJAX cập nhật trạng thái tức thì.
6. **Gợi ý Nâng cấp CV theo JD trực tiếp trong Trình tạo CV (In-Editor ATS Suggestions):**
   - **Mô tả:** Thêm tab "Gợi ý ATS" ngay trên thanh công cụ của Vue CVBuilder. Chọn 1 JD $\rightarrow$ AI hiển thị danh sách từ khóa nên bổ sung vào mục Kinh nghiệm/Kỹ năng kèm nút "Áp dụng vào CV".

---

### 🔵 GÓI 3: HOÀN THIỆN HẠ TẦNG & TÍNH THƯƠNG MẠI (PRODUCTION-READY)
> *Mục tiêu: Vận hành bền bỉ, khép kín quy trình và đảm bảo tài liệu NCKH đầy đủ.*

7. **Hoàn thiện đóng gói Docker và kiểm chứng offline:**
   - **Mô tả:** Xác định model Ollama thực sự được ứng dụng sử dụng, dung lượng lưu trữ và yêu cầu GPU/CPU; chuẩn bị quy trình nạp model trước, health check và kiểm thử khởi chạy khi ngắt mạng. Không mặc định cấu hình hiện tại đã offline hoàn toàn.
8. **Kiểm thử độ bền thông báo realtime:**
   - **Mô tả:** Kiểm thử reconnect, bảo đảm thông báo không mất/trùng và đồng bộ số chưa đọc sau khi tải lại; hệ thống đã có API thông báo và sự kiện SignalR `ReceiveNotification` qua `UserSessionHub`.
9. **Nâng cấp AI Cover Letter hiện có:**
   - **Mô tả:** Tính năng sinh thư đã có trong CV Builder. Nâng cấp bằng lưu phiên bản, kiểm soát nội dung không bịa kinh nghiệm và xuất định dạng chuyên nghiệp.
10. **Báo cáo Đo lường Thực nghiệm Khoa học (Benchmark Report):**
    - **Mô tả:** Chạy kiểm thử tự động trên 3.320 CV và 325 JD, xuất bảng biểu thống kê: Độ trễ trung bình Vòng 1 vs Vòng 2, tỷ lệ nhận diện Proven Skills, mức tiêu thụ tài nguyên phần cứng để đưa vào báo cáo khóa luận.

---

## 📌 V. BẢNG PHÂN LOẠI ƯU TIÊN VÀ ĐỘ PHỨC TẠP KỸ THUẬT

| STT | Tính năng đề xuất | Mức độ ưu tiên | Độ phức tạp kỹ thuật | Thời gian ước tính |
| :---: | :--- | :---: | :---: | :---: |
| **1** | Import CV có cấu trúc vào Vue Editor | ⭐⭐⭐⭐⭐ (Cao nhất) | Trung bình - Cao | Cần đánh giá parser/dữ liệu |
| **2** | Báo cáo tổng kết STAR và PDF tải xuống | ⭐⭐⭐⭐⭐ (Cao nhất) | Trung bình | Cần chốt nội dung và nguồn dữ liệu |
| **3** | So sánh Đối đầu Ứng viên (Side-by-Side Comparison) | ⭐⭐⭐⭐ (Rất cao) | Thấp - Trung bình | 0.5 - 1 ngày |
| **4** | Phỏng vấn mô phỏng bằng giọng nói | ⭐⭐⭐⭐ (Rất cao) | Trung bình | Cần kiểm tra trình duyệt/quyền riêng tư |
| **5** | Docker và kiểm chứng triển khai offline | ⭐⭐⭐⭐ (Rất cao) | Trung bình - Cao | Cần kiểm tra model/phần cứng |
| **6** | Bảng Kanban Tuyển dụng kéo thả | ⭐⭐⭐ (Cao) | Trung bình | 1 ngày |
| **7** | Gợi ý ATS trực tiếp trong Vue CVBuilder | ⭐⭐⭐ (Cao) | Trung bình - Khá | 1 - 2 ngày |
| **8** | Nâng độ tin cậy thông báo realtime | ⭐⭐⭐ (Cao) | Thấp - Trung bình | Cần đo theo kịch bản |
| **9** | Nâng cấp thư ứng tuyển AI hiện có | ⭐⭐⭐ (Cao) | Thấp - Trung bình | Cần xác định phạm vi |
| **10** | Báo cáo thực nghiệm matching tái lập được | ⭐⭐⭐⭐⭐ (Ưu tiên khóa luận) | Trung bình | Cần chạy và phân tích số liệu |

---

> 💡 **Ghi chú:** Ưu tiên dựa trên khoảng trống đã đối chiếu mã nguồn. Các ước lượng thời gian cũ chỉ là sơ bộ, cần được lập lại sau khi chốt phạm vi và tiêu chí nghiệm thu.
