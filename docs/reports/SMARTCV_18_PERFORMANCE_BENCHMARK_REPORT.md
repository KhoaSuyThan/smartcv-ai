# BÁO CÁO THỰC NGHIỆM ĐO KIỂM HIỆU NĂNG VÀ TÀI NGUYÊN PIPELINE AI (SMARTCV-18)
## AI PIPELINE LATENCY, THROUGHPUT & RESOURCE PROFILING REPORT

* **Mã nhiệm vụ Jira:** `SMARTCV-18` (Nghiên cứu khoa học & Đo kiểm hiệu năng)
* **Ngày thực nghiệm:** 20/11/2026
* **Môi trường thực thi:** Python 3.13.9, PyTorch 2.15.0+cpu, Sentence-Transformers, Ollama 0.5+
* **Hệ điều hành:** Windows 11 Pro (Build 26300, 64-bit)
* **Phần cứng máy đo:** AMD Ryzen (8 nhân vật lý / 16 luồng logic), 15.42 GB RAM, suy luận trên CPU
* **Mô hình nhúng:** `paraphrase-multilingual-MiniLM-L12-v2` (Vector 384 chiều)
* **Mô hình sinh cục bộ:** `qwen2.5:3b` (Định dạng `GGUF`, Quantization `Q4_K_M`, dung lượng tệp $1.80\text{ GiB}$ / $1.93\text{ GB}$ được đọc từ Ollama API `/api/tags` và lưu trực tiếp trong trường `model_metadata` của tệp dữ liệu thô [tests/benchmark_results.json](../../tests/benchmark_results.json))
* **Tệp dữ liệu thô xuất bản:** [tests/benchmark_results.json](../../tests/benchmark_results.json)
* **Script thực thi tự động:** [tests/benchmark_ai_pipeline.py](../../tests/benchmark_ai_pipeline.py)

---

## 1. MỤC TIÊU & PHẠM VI ĐO KIỂM

Thực nghiệm nhằm đo đạc định lượng thực tế trong môi trường phát triển cục bộ, cung cấp các số liệu sơ bộ về:
1. **Độ trễ và phân rã thời gian:** Thời gian nạp mô hình tổng thể, thời gian vector hóa và so khớp 1 CV với 10 tin tuyển dụng trong điều kiện vi mô.
2. **Hiệu năng sinh văn bản cục bộ:** Độ trễ và tốc độ sinh token (Tokens Per Second - TPS) của Ollama Local theo các độ dài văn bản khác nhau.
3. **Năng lực tính toán in-memory đa luồng:** Đo lường thông lượng (RPS) và độ trễ của hàm tính toán so khớp trong tiến trình Python khi nhận nhiều yêu cầu đồng thời.

---

## 2. KẾT QUẢ ĐO LƯỜNG SEMANTIC JOB MATCHER (PyTorch MiniLM)

Kịch bản đo: 1 hồ sơ ứng viên chuẩn hóa (4 năm kinh nghiệm, 10 kỹ năng cốt lõi) đối sánh với danh sách gồm 10 tin tuyển dụng ($10\text{ JDs}$).

### 2.1. Thời gian khởi động tổng thể & Chiếm dụng bộ nhớ RAM
* **Thời gian khởi động & nạp mô hình tổng thể (Cold Start):** **$32,083.9\text{ ms}$** ($\approx 32.1\text{ giây}$). Con số này bao gồm toàn bộ thời gian import thư viện PyTorch, Sentence-Transformers và nạp các trọng số của `paraphrase-multilingual-MiniLM-L12-v2` từ ổ đĩa lên bộ nhớ RAM.
* **Mức chiếm dụng bộ nhớ RAM tiến trình (RSS):**
  * RAM tiến trình đo được sau khi import và nạp model: $1,146.95\text{ MB}$ ($\approx 1.12\text{ GB}$).
  * **RAM đỉnh quan sát được qua các lượt chạy (Observed Peak RSS):** **$1,194.84\text{ MB}$** ($\approx 1.17\text{ GB}$).
  * *Lưu ý:* Giá trị RAM ban đầu ($51.16\text{ MB}$) được lấy sau khi tiến trình đã nạp sẵn một số thư viện cơ sở (`psutil`, `requests`, `numpy`); giá trị đỉnh là mẫu đọc lại sau mỗi lượt chạy trong tiến trình, không phản ánh high-water mark tuyệt đối của hệ điều hành.

### 2.2. Độ trễ suy luận ổn định (Warm Latency) qua 10 lượt lấy mẫu
Hệ thống chạy 2 lượt warm-up trước khi lấy 10 mẫu đo liên tiếp:

| Phân vị độ trễ (Percentile) | Thời gian xử lý ($1\text{ CV} \times 10\text{ JDs}$) | Nhận xét |
|:---|:---:|:---|
| **P50 (Median)** | **$383.27\text{ ms}$** | $50\%$ số mẫu hoàn tất dưới $0.38$ giây trong kịch bản đo |
| **P90** | **$438.99\text{ ms}$** | $90\%$ số mẫu hoàn tất dưới $0.44$ giây |
| **P95** | **$453.56\text{ ms}$** | Độ trễ ở phân vị cao |
| **Mean (Trung bình)** | **$394.81\text{ ms} \pm 34.03\text{ ms}$** | Giá trị trung bình của 10 lượt đo vi mô |
| **Min / Max** | $361.70\text{ ms}$ / $468.13\text{ ms}$ | Khoảng biến thiên ghi nhận được |

### 2.3. Phân rã độ trễ vi mô (Micro-benchmark Latency Breakdown)
* **Text Cleaning & Chuẩn bị chuỗi:** $0.01\text{ ms}$
* **Thao tác Vector Embedding riêng lẻ (11 văn bản):** **$339.44\text{ ms}$ ($86.0\%$)**
* **Lượt gọi Matcher khi JD cache đã nóng:** **$55.37\text{ ms}$ ($14.0\%$)** — Bao gồm việc mã hóa vector cho 1 CV (`cv_vector = model.encode`), tra cứu cache các vector JD (`cache lookup`), tính toán ma trận độ tương đồng và áp dụng các luật Knockout.

> [!NOTE]
> **Giải thích kỹ thuật về phép đo phân rã:**
> Trong script kiểm thử, bước đo phân rã thực hiện việc encode riêng 1 CV và 10 JD (~$339\text{ ms}$), sau đó gọi hàm `match_candidate_with_jobs` (~$55\text{ ms}$). Do hàm matcher có cơ chế LRU cache và các JD đã được làm nóng từ bước warm-up, lượt gọi matcher chỉ mất khoảng $55\text{ ms}$ để mã hóa 1 CV, tra cứu vector JD trong cache và chấm điểm. Con số $383\text{ ms}$ (P50) phản ánh thời gian tính toán vi mô tổng hợp giữa việc sinh vector embedding và gọi matcher với cache nóng, không đại diện cho một lượt gọi tuần tự độc lập từ đầu của toàn bộ pipeline khi chưa có cache.

---

## 3. KẾT QUẢ ĐO LƯỜNG AI REWRITE BULLET (Ollama Local `qwen2.5:3b`)

Kịch bản đo: Gửi prompt viết lại câu mô tả kinh nghiệm theo chuẩn STAR tới mô hình `qwen2.5:3b` qua Ollama API cục bộ (`127.0.0.1:11434`, Temperature = 0.3, num_predict = 120 tokens).

Thông số kỹ thuật của mô hình được trích xuất trực tiếp từ API Ollama (`/api/tags`) và lưu trữ trong artifact [tests/benchmark_results.json](../../tests/benchmark_results.json) (`ollama_local_rewrite_benchmark.model_metadata`) bao gồm:
* **Kiến trúc & Định dạng:** `format = "gguf"`, `parameter_size = "3.1B"`
* **Mức lượng tử hóa (Quantization):** `quantization_level = "Q4_K_M"`
* **Dung lượng tệp trọng số:** `1,929,912,432 bytes` ($\approx 1.80\text{ GiB}$ hay $\approx 1.93\text{ GB}$)

Dữ liệu đo đạc thực nghiệm trích xuất từ [tests/benchmark_results.json](../../tests/benchmark_results.json):

| Kích thước đầu vào | Độ dài ký tự | Số token sinh ra (Mean) | Độ trễ trung bình (Mean Latency) | Phân vị P50 (P50 Latency) | Tốc độ sinh token (TPS Mean) |
|:---|:---:|:---:|:---:|:---:|:---:|
| **Ngắn (Short)** | $85\text{ ký tự}$ | **$45.0\text{ tokens}$** | **$4,045.94\text{ ms}$** | **$3,958.71\text{ ms}$** | **$11.50\text{ tokens/s}$** |
| **Trung bình (Medium)** | $178\text{ ký tự}$ | **$59.0\text{ tokens}$** | **$6,193.94\text{ ms}$** | **$6,845.98\text{ ms}$** | **$10.53\text{ tokens/s}$** |
| **Dài (Long)** | $287\text{ ký tự}$ | **$94.7\text{ tokens}$** | **$8,700.29\text{ ms}$** | **$8,407.92\text{ ms}$** | **$11.86\text{ tokens/s}$** |

### Nhận xét về hiệu năng & Giới hạn đánh giá chất lượng (Grounding Notice):
1. **Về hiệu năng vận hành:** Mô hình 3B parameters đạt tốc độ sinh token ổn định trong khoảng **$10.5 - 11.9\text{ tokens/giây}$** khi thực thi trên CPU máy cá nhân. Độ trễ từ $4.0\text{s}$ đến $8.7\text{s}$ phản ánh thời gian sinh token tuần tự của LLM cục bộ.
2. **Cảnh báo về chất lượng Grounding:** 
   - Thử nghiệm này **thuần túy đo đạc về mặt hiệu năng (Latency & Throughput)**, hoàn toàn không phải bằng chứng đánh giá tính đúng đắn về mặt Strict Grounding.
   - Minh chứng cụ thể: Ở mẫu câu ngắn ($85$ ký tự), mô hình sinh ra câu: *"Thực hiện phát triển các module quản lý người dùng và sản phẩm bằng ngôn ngữ C# và cơ sở dữ liệu SQL Server, **đảm bảo hiệu suất và khả năng tương tác của hệ thống**."* Cụm từ in đậm là nội dung do mô hình tự ngoại suy thêm mà câu gốc không hề có. Điều này khẳng định cần duy trì các cơ chế giám định và cảnh báo người dùng (như đã thiết kế ở SMARTCV-15) khi đưa vào sử dụng thực tế.

---

## 4. KIỂM THỬ NĂNG LỰC ĐA LUỒNG TRONG TIẾN TRÌNH (IN-PROCESS CONCURRENCY)

Thực hiện kiểm thử năng lực xử lý đa luồng nội bộ của hàm Python `match_candidate_with_jobs` bằng `ThreadPoolExecutor` trên cùng một CV và 10 JD trong điều kiện cache vector đã được làm nóng, với tổng cộng **$72\text{ requests}$** ($2 \times 1 + 2 \times 5 + 2 \times 10 + 2 \times 20$):

| Mức worker ($N$) | Tổng số Request | Thông lượng đo được (Throughput) | Độ trễ trung bình (Mean Latency) | Độ trễ P95 (P95 Latency) | Số lượng lỗi |
|:---:|:---:|:---:|:---:|:---:|:---:|
| **$N = 1$** | $2\text{ reqs}$ | **$14.92\text{ RPS}$** | $65.98\text{ ms}$ | $73.64\text{ ms}$ | $0$ |
| **$N = 5$** | $10\text{ reqs}$ | **$16.95\text{ RPS}$** | $270.18\text{ ms}$ | $317.63\text{ ms}$ | $0$ |
| **$N = 10$** | $20\text{ reqs}$ | **$19.62\text{ RPS}$** | $452.14\text{ ms}$ | $631.19\text{ ms}$ | $0$ |
| **$N = 20$** | $40\text{ reqs}$ | **$17.38\text{ RPS}$** | $1,072.97\text{ ms}$ | $1,211.43\text{ ms}$ | $0$ |

### Giới hạn và bản chất kỹ thuật của phép đo:
* **Bản chất phép đo:** Đây là kết quả đo lường năng lực tính toán in-memory của hàm Python khi vector của các JD đã nằm sẵn trong bộ nhớ đệm (hot cache) và không chịu chi phí mạng hay overhead tuần tự hóa của Web API (FastAPI / ASGI server). Số liệu này **không đại diện cho khả năng chịu tải của hệ thống Web production** khi có nhiều người dùng đồng thời truy vấn các tập dữ liệu khác nhau.
* **Hiện tượng gia tăng độ trễ:** Khi tăng số lượng worker từ $10$ lên $20$, thông lượng đo được không tăng thêm ($19.62 \rightarrow 17.38\text{ RPS}$) trong khi độ trễ trung bình tăng đáng kể ($452.1\text{ ms} \rightarrow 1,072.9\text{ ms}$). Do script đo kiểm không thu thập trực tiếp bộ đếm CPU utilization, sự gia tăng độ trễ này được xem là một khả năng giải thích lý thuyết về việc cạnh tranh tài nguyên luồng tính toán trong tiến trình Python khi số worker vượt quá số luồng xử lý vật lý, chưa phải nguyên nhân được xác nhận bằng số liệu đo trực tiếp.
* **Độ ổn định:** Không phát sinh ngoại lệ hoặc lỗi tiến trình trong $72$ lượt gọi kiểm thử.

---

## 5. ƯỚC TÍNH YÊU CẦU PHẦN CỨNG THAM KHẢO (ESTIMATED HARDWARE GUIDELINES)

Dựa trên mức tiêu thụ tài nguyên thực tế quan sát được trong phiên đo đạc (PyTorch MiniLM chiếm $\approx 1.15\text{ GB}$ RAM trong tiến trình; mức ước tính $\approx 2.5\text{ GB}$ RAM cho Ollama là thông tin cấu hình tham khảo dựa trên dung lượng tệp GGUF $1.93\text{ GB}$ và bộ nhớ ngữ cảnh context window khi nạp mô hình, không phải số liệu đo bộ nhớ tiến trình độc lập), nhóm nghiên cứu đưa ra bảng ước tính cấu hình tham khảo phục vụ vận hành đồ án như sau:

| Thành phần phần cứng | Cấu hình Thử nghiệm Cục bộ (Minimum Guideline) | Cấu hình Khuyến nghị Vận hành (Recommended Guideline) | Cơ sở thực tế |
|:---|:---|:---|:---|
| **Bộ xử lý (CPU)** | 4 Cores / 8 Threads | 8 Cores / 16 Threads | Đảm bảo đủ luồng xử lý đồng thời giữa Web Server, PyTorch và Ollama |
| **Bộ nhớ RAM** | **$8.0\text{ GB}$** | **$16.0\text{ GB}$** | Đủ dung lượng chứa đồng thời OS, PyTorch runtime (~1.2GB) và Ollama model (~2.5GB) |
| **Card đồ họa (GPU)** | Không bắt buộc (Chạy trên CPU) | Card đồ họa có VRAM $\ge 4\text{GB}$ (Hỗ trợ CUDA) | Giúp giảm tải CPU khi sinh token mô hình ngôn ngữ lớn |
| **Ổ cứng lưu trữ** | Ổ cứng thể rắn SSD | Ổ cứng thể rắn tốc độ cao (NVMe SSD) | Hỗ trợ nạp nhanh các tệp trọng số mô hình lúc khởi động |
| **Hệ điều hành** | Windows 10/11 hoặc Linux 64-bit | Ubuntu 22.04 LTS / Linux | Môi trường máy chủ tiêu chuẩn cho triển khai dịch vụ |

*Lưu ý:* Bảng trên là ước tính kỹ thuật mang tính tham khảo được suy ra từ môi trường đo đạc đơn lẻ, không phải cam kết hiệu năng cho mọi hạ tầng triển khai thực tế.

---

## 6. KẾT LUẬN

1. **Tính khả thi vận hành:** Pipeline AI của SmartCV có thể khởi chạy và hoạt động ổn định trên phần cứng máy tính thông thường chạy chế độ CPU mà không yêu cầu trang bị GPU rời.
2. **Đặc tính thời gian:** 
   - Thời gian khởi động tổng thể mất khoảng $32$ giây (chỉ diễn ra một lần duy nhất lúc bật dịch vụ).
   - Khi cache vector đã được kích hoạt, các lượt tính toán so khớp in-memory diễn ra trong khoảng dưới $100\text{ ms}$.
   - Tác vụ sinh văn bản cục bộ bằng mô hình 3B mất từ $4 - 9$ giây tùy theo độ dài câu.
3. **Giá trị phục vụ Khóa luận tốt nghiệp:** Toàn bộ dữ liệu thô tại `tests/benchmark_results.json` và phân tích trong báo cáo này cung cấp minh chứng định lượng thực nghiệm trung thực, có thể tái lập, phân định rõ ràng giữa kết quả đo được và các giả thuyết kỹ thuật.
