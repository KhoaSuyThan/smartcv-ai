# Kế hoạch nghiên cứu và đánh giá SMARTCV-17 / SMARTCV-18

**Trạng thái:** Kế hoạch đề xuất  
**Phạm vi:** Đánh giá chất lượng xếp hạng việc làm và benchmark hiệu năng pipeline AI SmartCV  
**Nguyên tắc:** Không sửa schema CSDL; kết quả đo phải phản ánh đúng cấu hình và môi trường thực nghiệm, không đặt trước kết quả mong muốn.

## Mục tiêu chung

Tổ chức hai thực nghiệm có thể tái lập: (1) so sánh thứ tự xếp hạng CV-to-Job Matching trên cùng tập query và JD có nhãn liên quan độc lập; (2) đo độ trễ, thông lượng và tài nguyên của các pipeline AI trong môi trường ghi nhận rõ cấu hình. Báo cáo phải nêu cả kết quả, giới hạn dữ liệu và sai khác môi trường; không diễn giải tập pilot thành đại diện cho toàn thị trường.

## SMARTCV-17 — Thực nghiệm đối chứng xếp hạng

### Câu hỏi nghiên cứu

Trên một tập query CV và danh sách JD ứng viên được cố định, Semantic Hybrid có xếp các JD liên quan lên cao hơn các baseline từ khóa và embedding thuần hay không? Phân tích thêm trường hợp nào hybrid cải thiện hoặc suy giảm, đặc biệt ở query thiếu bằng chứng kinh nghiệm, chuyển ngành và keyword stuffing.

### Dataset và nhãn

- Trước khi mở rộng dữ liệu, kiểm kê `tests/ranking_evaluation_dataset.json`, `tests/ANNOTATION_GUIDELINES_RANKING.md`, `tests/annotation_audit_log_pilot.json` và báo cáo SMARTCV-13 hiện có. Ghi hash/phiên bản dataset được dùng trong mỗi lượt chạy.
- Mỗi CV là một query; mọi phương pháp xếp cùng danh sách JD của query đó. Mỗi cặp CV–JD có nhãn liên quan 0/1/2 do người chấm gán độc lập, không xem điểm hay thứ hạng thuật toán.
- Duy trì quy trình ít nhất hai người chấm, đối soát bất đồng và lưu lý do vào audit log theo hướng dẫn hiện có. Khóa nhãn trước khi chạy các phương pháp. Không chỉnh nhãn sau khi xem kết quả.
- Tập hiện có được mô tả là pilot có chủ đích (6 query × 6 JD theo hướng dẫn SMARTCV-13). Bổ sung các nhóm Backend, Frontend, Fullstack, DevOps/Cloud, QA/QC và Data/AI chỉ khi có thể gán nhãn và đối soát; báo cáo rõ số query thực tế. Không tuyên bố tính đại diện thống kê cho thị trường.

### Phương pháp đối chứng

Tất cả phương pháp nhận cùng văn bản đầu vào và cùng danh sách JD cho mỗi query:

1. **Exact Keyword:** khớp từ khóa kỹ năng chính xác, đếm/chuẩn hóa theo quy tắc được ghi rõ.
2. **Synonym-Expanded Keyword:** mở rộng bằng `SKILL_SYNONYMS`; ghi rõ phiên bản từ điển và cách tránh đếm trùng.
3. **BM25 hoặc TF-IDF:** chọn và mô tả cấu hình/tokenizer; nếu báo cáo cả hai, xem chúng là hai baseline riêng.
4. **Pure Dense Embedding:** cosine similarity bằng `paraphrase-multilingual-MiniLM-L12-v2`, không áp dụng luật hybrid.
5. **Semantic Hybrid:** dùng đúng pipeline production tại commit được ghi nhận; mô tả trọng số dense similarity, bằng chứng kỹ năng thực chiến, title/seniority và knockout heuristics theo cấu hình thực chạy.

Không thay đổi trọng số hybrid dựa trên tập kiểm thử cuối. Nếu cần tuning, phải tách tập phát triển khỏi tập đánh giá hoặc ghi rõ đây chỉ là phân tích khám phá trên pilot.

### Chỉ số và phân tích

- Tính NDCG@3, NDCG@5, MRR, MAP, Precision@3 và Recall@3 trên cùng query; báo Macro-average và kết quả theo query. Nêu rõ quy ước gain/discount và cách xử lý query không có nhãn liên quan.
- Báo chênh lệch tuyệt đối giữa các phương pháp và bảng trường hợp tiêu biểu; với tập nhỏ, ưu tiên mô tả kết quả thay vì khẳng định tổng quát.
- Chỉ dùng paired t-test/Wilcoxon khi số đơn vị query độc lập và giả định của phép kiểm định phù hợp. Báo số query, thống kê, p-value, kích thước hiệu ứng và giới hạn công suất kiểm định. Với pilot 6 query, ghi kết quả suy luận thống kê là thăm dò/không đủ cơ sở kết luận xác nhận; không dùng p<0.05 như bằng chứng duy nhất.
- Ngưỡng như NDCG@3 ≥ 0.95 hay cải thiện ≥5% không phải điều kiện nghiệm thu định trước. Ghi nhận giá trị đo được, kể cả khi không đạt kỳ vọng hoặc hybrid kém hơn baseline.

### Triển khai và đầu ra

1. Rà soát và đóng băng dataset/nhãn; bổ sung nguồn gốc, phiên bản và audit log còn thiếu.
2. Mở rộng `tests/evaluate_ranking_metrics.py` để chạy từng phương pháp cùng dữ liệu, xuất cấu hình và mode engine (neural/portable). Mặc định không được âm thầm dùng portable engine thay neural model; ghi rõ mọi chế độ chạy.
3. Chạy thực nghiệm trên môi trường đã ghi nhận; lưu dữ liệu thô và kết quả ở `tests/ranking_metrics_report.json` (hoặc tên phiên bản hóa phù hợp), không ghi đè mất báo cáo gốc nếu không kiểm tra lịch sử trước.
4. Tạo biểu đồ và báo cáo `docs/SMARTCV_17_RANKING_EXPERIMENT_REPORT.md`, gồm phương pháp, dataset, cấu hình, metric, query-level breakdown, ca lỗi/thành công, giới hạn và khả năng tái lập.

### Tiêu chí hoàn tất

- Có thể tái chạy script trên dataset đóng băng và kết quả JSON chứa phiên bản dữ liệu, cấu hình phương pháp, engine, thời điểm chạy và các metric.
- Mọi phương pháp được so sánh trên cùng query/JD và nhãn gán độc lập; có kiểm tra dữ liệu thiếu/không hợp lệ.
- Báo cáo trình bày số liệu quan sát được, không đặt ngưỡng thắng trước và không tuyên bố ý nghĩa thống kê vượt quá sức mạnh của mẫu.

## SMARTCV-18 — Benchmark hiệu năng và tài nguyên

### Phạm vi đo

1. **Semantic Job Matcher (FastAPI/PyTorch):** parsing, nạp/khởi tạo model (cold start), embedding CV/JD, scoring/rules và tổng thời gian endpoint. Đo CPU/GPU theo thiết bị thực tế.
2. **AI rewrite bullet:** đo endpoint thực tế theo từng provider được cấu hình (Ollama local và Gemini nếu được bật/ủy quyền). Ghi model/provider, cấu hình sinh, kích thước input/output và trạng thái fallback. Không gửi dữ liệu CV cá nhân thật; dùng dữ liệu tổng hợp/đã ẩn danh.
3. **Concurrency:** mức N=1, 5, 10, 20; ghi số request phát ra, hoàn tất, lỗi, timeout và concurrency thực tế. Nêu giới hạn client, server, model và rate limit.

### Quy trình đo

- Tạo script độc lập `tests/benchmark_ai_pipeline.py` với `time.perf_counter_ns`; dùng `psutil` nếu có. Ghi rõ phụ thuộc và cách cài.
- Tách cold start khỏi warm run; thực hiện warm-up có số lượt cố định trước khi lấy mẫu ổn định. Không gộp thời gian tải model vào latency suy luận nếu báo cáo một chỉ số duy nhất.
- Đo các kích thước CV/JD đã chuẩn hóa (ví dụ CV 300/500/1000 từ và tối đa 10 JD) cùng bộ bullet mẫu. Lưu seed/dataset để tái lập.
- Với mỗi kịch bản, ghi số lần chạy, thời gian chờ/timeout, máy, hệ điều hành, CPU, RAM, GPU/VRAM, phiên bản Python/.NET, model/version, cài đặt mạng và cấu hình dịch vụ. Giám sát RSS tiến trình; phân biệt RAM nền và RAM đỉnh.
- Báo P50/P90/P95/P99, trung bình và độ lệch chuẩn khi số mẫu đủ; TPS chỉ cho model sinh token và phải ghi cách lấy số token. Tính RPS từ request hoàn tất trong khoảng đo xác định.
- Không đặt tỷ lệ lỗi/timeout ≤0% làm điều kiện chung cho tải cao. Báo tỷ lệ quan sát theo mức N; định nghĩa trước timeout và SLO nếu có mục tiêu vận hành.
- Thực hiện cloud benchmark chỉ khi cấu hình API/quota được cung cấp hợp lệ. Báo model, khu vực/độ trễ mạng, thời điểm và chi phí theo dữ liệu thực tế; không mặc định chi phí bằng 0.

### An toàn và tính lặp lại

- Không đưa API key vào mã nguồn, log hoặc JSON kết quả; lấy cấu hình từ biến môi trường và không lưu nội dung nhạy cảm.
- Benchmark không được tự khởi chạy dịch vụ hoặc tải model lớn ngoài ý muốn. Ghi rõ lệnh chạy, endpoint đích và điều kiện dừng; giải phóng tiến trình/cổng do lượt đo khởi chạy.
- Khi chạy tải đồng thời, xác minh server/model thực sự xử lý song song hay tuần tự hóa; không diễn giải số worker phía client thành concurrency phía model.
- Chạy ở môi trường phát triển với giới hạn request/time; bắt ngoại lệ và lưu trạng thái lỗi để một timeout không làm mất toàn bộ kết quả.

### Đầu ra và tiêu chí hoàn tất

1. `tests/benchmark_ai_pipeline.py` xuất `tests/benchmark_results.json` gồm metadata môi trường, kịch bản, mẫu đo, percentile, tài nguyên, throughput, lỗi/timeout và provider/model.
2. `docs/SMARTCV_18_PERFORMANCE_BENCHMARK_REPORT.md` trình bày latency theo tầng, cold/warm, tải N=1/5/10/20, Local/Cloud (nếu chạy được), giới hạn phép đo và điểm nghẽn quan sát được.
3. Khuyến nghị phần cứng chỉ suy ra trong phạm vi máy/cấu hình đã đo; phân biệt rõ kết quả đo với ngoại suy.
4. Script hoàn tất và xuất JSON hợp lệ kể cả khi một kịch bản lỗi; báo cáo nêu đầy đủ kịch bản chưa chạy và lý do. Không yêu cầu bằng không lỗi ở mức quá tải.

## Thứ tự triển khai đề xuất

1. **SMARTCV-17 trước:** kiểm kê và khóa nhãn benchmark, sau đó hoàn thiện các baseline và báo cáo xếp hạng. Nếu chưa đủ nhãn độc lập, dừng ở kiểm kê/gán nhãn và ghi rõ giới hạn trước khi đưa ra so sánh.
2. **SMARTCV-18 tiếp theo:** chốt môi trường và kịch bản đo; sau đó xây benchmark runner, chạy từng pipeline và tổng hợp báo cáo.
3. Giữ hai báo cáo tách biệt để không trộn chất lượng xếp hạng với hiệu năng vận hành; tài liệu này là kế hoạch điều phối chung.

## Ngoài phạm vi

- Không thay đổi schema CSDL hoặc logic production chỉ để làm benchmark.
- Không điều chỉnh mô hình/trọng số nhằm đạt trước một ngưỡng metric.
- Không công bố kết quả pilot nhỏ như bằng chứng đại diện cho thị trường việc làm.
- Không xem kết quả đo trên một máy phát triển là cam kết hiệu năng cho mọi hạ tầng triển khai.
