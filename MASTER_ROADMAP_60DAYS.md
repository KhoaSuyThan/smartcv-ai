# Lộ trình SmartCV 60 ngày: ưu tiên bản bàn giao khả thi

> **Mục tiêu:** Trong 60 ngày, hoàn thiện một luồng tuyển dụng đầu-cuối có thể trình diễn ổn định, bổ sung một điểm nhấn AI có đo lường, và xác minh khả năng triển khai trên máy mục tiêu. Đây là lộ trình cho đồ án/demo có kiểm soát, không phải cam kết đạt chuẩn production.
>
> **Cách tính thời gian:** 8 tuần thực hiện = 56 ngày; 4 ngày còn lại là dự phòng tích hợp, sửa lỗi và nghiệm thu. Mốc tuần có thể dịch chuyển theo lịch học và năng lực nhóm.

## Phạm vi và nguyên tắc ưu tiên

### Bắt buộc bàn giao (MVP)
- Một luồng ứng tuyển khép kín: ứng viên nộp hồ sơ cho tin tuyển dụng; nhà tuyển dụng xem và cập nhật trạng thái; ứng viên theo dõi được trạng thái.
- Giao diện nhất quán trên các trang nằm trong luồng MVP, có kiểm tra light/dark mode và các kích thước màn hình đã chọn.
- Một điểm nhấn AI được chọn sau tuần 1: **ATS gợi ý cải thiện nội dung CV** hoặc **phỏng vấn giọng nói**. Không cam kết làm cả hai trong 60 ngày.
- Kịch bản demo có thể chạy lặp lại trên máy mục tiêu; ghi rõ dữ liệu, cấu hình, model và điều kiện mạng cần có.
- Báo cáo benchmark có tập dữ liệu, nhãn, cách tính và giới hạn được mô tả; không đưa số liệu chưa đo vào báo cáo.

### Để sau MVP nếu còn thời gian
Kanban đầy đủ, so sánh nhiều ứng viên, gửi email nhiều loại, xuất PDF báo cáo, STT/TTS đồng thời, ATS realtime khi gõ, CI/CD hoàn chỉnh và triển khai air-gapped trên nhiều cấu hình.

### Điều kiện cần chốt trong tuần 1
- Chốt số thành viên, số giờ mỗi tuần và một người chịu trách nhiệm tích hợp.
- Chọn một điểm nhấn AI và một máy demo cụ thể (hệ điều hành, RAM, GPU/VRAM, dung lượng đĩa).
- Xác minh dữ liệu có thể dùng trong demo/benchmark và gán nhãn; loại bỏ hoặc ẩn danh dữ liệu cá nhân không cần thiết.
- Không thêm hoặc sửa bảng/cột/index/schema trong phạm vi roadmap nếu chưa có kế hoạch riêng được người dùng xác nhận.

## Lộ trình 8 tuần

| Tuần | Trọng tâm | Đầu ra và tiêu chí nghiệm thu |
|---|---|---|
| 1 | Khảo sát, chốt MVP và thiết kế kiểm chứng | Sơ đồ luồng ứng tuyển hiện tại; danh sách phần đã có/chưa có; chọn điểm nhấn AI; checklist demo; backlog có người phụ trách và ước lượng. Mỗi tiêu chí phải kiểm tra được trên môi trường mục tiêu. |
| 2 | Hoàn thiện UI cho luồng MVP | Các trang thuộc luồng ứng tuyển dùng chung quy tắc màu, trạng thái tải/lỗi/rỗng; kiểm tra light/dark; hiển thị không vỡ ở 3 kích thước đã chọn (mobile, laptop, màn lớn). Không đặt mục tiêu “mọi thiết bị/zoom”. |
| 3 | Nộp đơn và theo dõi trạng thái | Ứng viên nộp được một hồ sơ hợp lệ; dữ liệu gắn đúng tin và tài khoản; chống nộp trùng theo quy tắc đã chốt; trạng thái hiển thị đúng sau khi tải lại trang. Kiểm tra cả quyền truy cập hai vai trò. |
| 4 | Recruiter xử lý hồ sơ và thông báo | Nhà tuyển dụng chỉ xem hồ sơ thuộc tin của mình và đổi trạng thái qua các bước MVP đã thống nhất. Tích hợp thông báo realtime cho sự kiện đổi trạng thái nếu nền tảng hiện có đáp ứng; nếu không, dùng thông báo trong ứng dụng/tải lại và ghi rõ giới hạn. Email chỉ làm khi cấu hình SMTP và luồng gửi được xác minh. |
| 5 | Điểm nhấn AI — phần 1 | Làm lát cắt chức năng đã chọn, với input/output, trạng thái lỗi và fallback rõ ràng. ATS: gợi ý nội dung, không tự ghi đè CV. Voice: bắt đầu bằng ghi âm/nhận dạng theo trình duyệt được hỗ trợ; chưa cam kết Whisper cục bộ. |
| 6 | Điểm nhấn AI — phần 2 và tích hợp | Hoàn thiện luồng AI cùng giao diện, kiểm tra ít nhất các tình huống thành công, input rỗng/sai, service không sẵn sàng và người dùng từ chối quyền micro (nếu dùng voice). Đo latency trên máy mục tiêu; không mô tả “realtime” nếu chưa đo. |
| 7 | Đóng gói và chạy thử trên máy demo | Kiểm tra cấu hình Docker hiện hữu và bổ sung phần còn thiếu cần thiết cho demo. Xác nhận app, SQL Server, AI service và Ollama nếu được chọn khởi động được, kết nối đúng, dữ liệu/model tồn tại. Nếu cần tải model/image trước thì ghi rõ; chỉ gọi là offline sau khi ngắt mạng và chạy lại toàn bộ kịch bản thành công. |
| 8 | Benchmark, sửa lỗi và nghiệm thu | Chạy bộ kịch bản demo từ đầu đến cuối; lưu kết quả, lỗi và thời gian phản hồi. Benchmark chỉ dùng tập CV–JD có nhãn và quy tắc chia tập rõ ràng; báo cáo Precision@K/Recall@K/MRR phù hợp bài toán xếp hạng. Nếu chưa đủ nhãn, báo cáo latency và mô tả đánh giá định tính, không tuyên bố độ chính xác tổng quát. Hoàn thiện tài liệu, ảnh chụp và kịch bản bảo vệ. |

## Dự phòng 4 ngày (ngày 57–60)

Dành cho lỗi tích hợp, môi trường khác máy phát triển, thiếu model/dữ liệu, chỉnh tài liệu và diễn tập. Không thêm tính năng mới trong khoảng này trừ khi toàn bộ tiêu chí MVP đã đạt.

## Các cổng nghiệm thu

1. **Cuối tuần 1 — chốt phạm vi:** Nếu chưa có người phụ trách tích hợp, máy demo hoặc tập dữ liệu dùng được, giảm phạm vi; không kéo dài danh sách tính năng.
2. **Cuối tuần 4 — luồng nghiệp vụ:** Nếu nộp đơn và đổi trạng thái chưa chạy ổn định, tạm dừng tính năng AI mới để hoàn tất luồng cốt lõi.
3. **Cuối tuần 6 — chọn điểm nhấn:** Chỉ giữ một tính năng AI có thể trình diễn lặp lại; chuyển phần còn lại sang hướng phát triển tiếp theo.
4. **Cuối tuần 7 — triển khai:** Nếu cần Internet/model chưa chuẩn bị, mô tả đúng điều kiện chạy. Không tuyên bố air-gapped hoặc “1-click” khi chưa kiểm chứng.
5. **Cuối tuần 8 — bằng chứng:** Mọi chỉ số đưa vào thuyết minh phải truy xuất được về dữ liệu, lệnh chạy, cấu hình máy và kết quả đo.

## Rủi ro và cách kiểm soát

- **Phạm vi quá rộng:** Ưu tiên luồng ứng tuyển và một điểm nhấn AI; các phần còn lại là tùy chọn.
- **Phụ thuộc model/dịch vụ ngoài:** Tải trước image/model nếu cần demo offline; ghi dung lượng, thời gian khởi động và yêu cầu phần cứng. Không giả định Docker Compose tự đóng gói trọng số model.
- **Realtime/email phụ thuộc cấu hình:** SignalR đã được đăng ký trong ứng dụng nhưng phải xác minh hub, quyền và sự kiện cụ thể. Email cần cấu hình gửi thực tế; không coi đăng ký service là bằng chứng gửi thành công.
- **Benchmark thiếu nhãn:** Chuẩn bị tập kiểm thử và tiêu chí relevance trước khi tính metric; nêu rõ giới hạn cỡ mẫu và tính đại diện.
- **Dữ liệu ứng viên:** Chỉ dùng dữ liệu được phép; ẩn danh, giới hạn quyền truy cập và tránh đưa dữ liệu cá nhân vào log hoặc ảnh demo.
- **Môi trường máy đích:** Kiểm tra trên đúng máy trình diễn; ghi rõ phiên bản .NET, Node, Python, Docker, SQL Server và model cần dùng.

## Kết quả bàn giao mục tiêu

| Hạng mục | Bằng chứng nghiệm thu |
|---|---|
| Luồng ứng tuyển MVP | Video/biên bản chạy qua các vai trò ứng viên và nhà tuyển dụng; dữ liệu và trạng thái còn đúng sau tải lại. |
| UI các trang trọng tâm | Checklist light/dark và 3 kích thước màn hình đã chọn; danh sách lỗi còn tồn tại nếu có. |
| Một điểm nhấn AI | Kịch bản đầu vào/đầu ra, giới hạn, fallback và latency đo trên máy demo. |
| Khả năng khởi chạy | Hướng dẫn chạy tái lập; danh sách image/model/dữ liệu cần có và yêu cầu mạng được nói rõ. |
| Đánh giá thực nghiệm | Tập dữ liệu/nhãn, phương pháp, kết quả thô và giới hạn; không dùng số liệu ước lượng như kết quả thực nghiệm. |
| Hồ sơ bảo vệ | Báo cáo và demo walkthrough khớp với trạng thái thực tế của hệ thống. |

> **Lưu ý:** “Production-ready”, “100% offline”, “mọi thiết bị” và “sẵn sàng đăng báo” không phải tiêu chí nghiệm thu mặc định. Chỉ sử dụng các mô tả đó khi đã có yêu cầu, phạm vi và bằng chứng kiểm chứng tương ứng.
