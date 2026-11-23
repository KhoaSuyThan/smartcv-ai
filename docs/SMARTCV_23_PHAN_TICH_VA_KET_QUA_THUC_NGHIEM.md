# PHÂN TÍCH VÀ KẾT QUẢ THỰC NGHIỆM (SMARTCV-23)

> **Tên đề tài NCKH:** *Nghiên cứu và phát triển khung AI đa mô hình chạy cục bộ (Local Multi-Model AI Framework) hỗ trợ lọc, đánh giá hồ sơ ứng viên và mô phỏng phỏng vấn tuyển dụng thông minh*  
> **Mã nhiệm vụ Jira:** `SMARTCV-23` (Epic: Nghiên cứu khoa học & Thực nghiệm)  
> **Ngày tổng hợp:** 23/11/2026  
> **Nguyên tắc học thuật:** Mọi số liệu, bảng biểu và đồ thị trong tài liệu này đều được trích xuất trực tiếp từ tệp kết quả thô có thể tái lập ([ranking_metrics_report.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ranking_metrics_report.json), [benchmark_results.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_results.json)), tuyệt đối không sử dụng số liệu ước lượng hoặc giả định.

---

## CHƯƠNG 3. KẾT QUẢ THỰC NGHIỆM VÀ THẢO LUẬN (RESULTS & DISCUSSION)

### 3.1. Kết quả thực nghiệm chất lượng xếp hạng việc làm (Trả lời RQ1)

#### 3.1.1. Tổng hợp chỉ số xếp hạng trung bình (Macro-Average Metrics)

Thực nghiệm đối chứng 4 thuật toán trên tập dữ liệu `1.0-pilot` ($N = 6$ truy vấn CV $\times 6$ candidate JDs = 36 cặp, SHA-256: `1d818bfa6502edac1e1a5447e72a391e9359104d15ad28c4731749c538718800`), thực thi bằng script độc lập [evaluate_ranking_metrics.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/evaluate_ranking_metrics.py) với quy tắc tie-breaking cố định (`score DESC`, `job_id ASC`).

![So sánh hiệu quả xếp hạng giữa 4 thuật toán](nckh_charts/chart_1_ranking_comparison.png)

*Hình 3.1: So sánh 5 chỉ số xếp hạng trung bình (NDCG@3, NDCG@5, MAP, Precision@3, Recall@3) giữa 4 thuật toán. Nguồn: [ranking_metrics_report.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ranking_metrics_report.json), sinh bằng [generate_nckh_charts.ps1](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/generate_nckh_charts.ps1).*

| Chỉ số xếp hạng | Exact Keyword (BL1) | Synonym Keyword (BL2) | Pure Dense Embedding (BL3) | SmartCV Semantic Hybrid (Đề xuất) | Chênh lệch vs Từ khóa (BL1/BL2) | Chênh lệch vs Pure Embedding (BL3) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **MRR** | 1.0000 | 1.0000 | 1.0000 | **1.0000** | $+0.0000$ | $+0.0000$ |
| **NDCG@3** | 0.8905 | 0.8905 | 0.9342 | **0.9597** | **$+0.0692$ ($+7.8\%$)** | **$+0.0255$ ($+2.7\%$)** |
| **NDCG@5** | 0.9107 | 0.9107 | 0.9847 | **0.9944** | **$+0.0837$ ($+9.2\%$)** | **$+0.0097$ ($+1.0\%$)** |
| **MAP** | **0.9861** | **0.9861** | 0.9315 | 0.9722 | $-0.0139$ ($-1.4\%$) | $+0.0407$ ($+4.4\%$) |
| **Precision@3** | **94.44%** | **94.44%** | 83.33% | 88.89% | $-5.55$ điểm % | $+5.56$ điểm % |
| **Recall@3** | **90.28%** | **90.28%** | 79.17% | 84.72% | $-5.56$ điểm % | $+5.55$ điểm % |

*Nguồn truy xuất:* Trường `macro_average_summary` trong [ranking_metrics_report.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ranking_metrics_report.json#L24-L85).

#### 3.1.2. Phân tích chi tiết theo từng truy vấn (Query-Level Breakdown)

| Mã Q | Nhóm nghề | NDCG@3 (BL1/BL2) | NDCG@3 (BL3) | NDCG@3 (Hybrid) | NDCG@5 (Hybrid) | P@3 (Hybrid) | Nhận xét hành vi xếp hạng |
| :---: | :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| **Q-01** | Backend .NET | **1.000** | 0.847 | 0.879 | 0.983 | 66.7% | Ca biên trade-off: `JD-NET-04` (L0) đạt 41đ đứng trên `JD-NET-02` (L1, bị cap 38đ) |
| **Q-02** | Frontend Web | 1.000 | 1.000 | **1.000** | 1.000 | 100.0% | Cả 4 phương pháp đạt xếp hạng lý tưởng |
| **Q-03** | DevOps & Cloud | 0.821 | 1.000 | **1.000** | 1.000 | 100.0% | Khắc phục đảo ngược L1/L2 của từ khóa (`JD-DO-01` lên hạng 1) |
| **Q-04** | QA Automation | 0.879 | 0.879 | 0.879 | 0.983 | 66.7% | Cả 4 phương pháp có thứ tự biên tương đồng |
| **Q-05** | AI / Data Science | 0.821 | 0.879 | **1.000** | 1.000 | 100.0% | Vượt cả Keyword (đảo L1/L2) và Pure Embedding (đẩy L0 vào Top 3) |
| **Q-06** | Fullstack Web | 0.821 | 1.000 | **1.000** | 1.000 | 100.0% | Nhận diện đồng thời năng lực Frontend + Backend, đưa `JD-FS-01` (L2) lên hạng 1 |

#### 3.1.3. Giải thích cơ chế cải thiện và phân tích trường hợp không cải thiện (Trade-off)

1. **Vì sao Semantic Hybrid vượt trội về `NDCG@3` ($+7.8\%$) và `NDCG@5` ($+9.2\%$)?**
   * Tại **Q-03 (DevOps)**, **Q-05 (AI/Data)** và **Q-06 (Fullstack)**, các baseline từ khóa (BL1/BL2) chỉ đo tỷ lệ bao phủ từ khóa trên tập kỹ năng của JD. Các vị trí phù hợp một phần (`L1`) có danh sách yêu cầu ngắn và phổ biến (như *Linux, Git, SQL, Python*) nên dễ đạt $100\%$ bao phủ, đẩy các vị trí rất phù hợp thực chiến (`L2`, vốn yêu cầu nhiều kỹ năng chuyên sâu hơn nên chỉ khớp $85.7\%–90.0\%$) xuống vị trí thứ 2.
   * Semantic Hybrid kết hợp ngữ nghĩa vector ($45\%$) và bằng chứng dự án thực chiến ($45\%$), đưa đúng vị trí `L2` lên hạng 1 ở **6/6 truy vấn**, giúp `NDCG@3` đạt $1.000$ ở 4/6 truy vấn và `NDCG@5` trung bình đạt $0.9944$.
2. **Đóng góp của Knockout Heuristics (Ablation: Hybrid vs Pure Dense Embedding):**
   * Khi bỏ toàn bộ luật nghiệp vụ (BL3 — Pure Dense Embedding), mô hình nơ-ron bị nhiễu bởi văn phong kỹ thuật chung: tại Q-01 và Q-05, các JD lệch mảng (`L0`) lọt vào Top 3 khiến `Precision@3` tụt xuống $83.33\%$ và `MAP` tụt xuống $0.9315$.
   * Khi bổ sung Evidence Scorer và Knockout Heuristics, Semantic Hybrid phục hồi `Precision@3` lên $88.89\%$ ($+5.56$ điểm %) và `MAP` lên $0.9722$ ($+0.0407$).
3. **Phân tích trung thực ca không cải thiện tại Q-01 (Root Cause Analysis):**
   * Tại **Q-01 (Backend .NET)**, BL1/BL2 đạt `NDCG@3 = 1.000` và `P@3 = 100%`, trong khi Semantic Hybrid chỉ đạt `NDCG@3 = 0.879` và `P@3 = 66.7%`.
   * **Nguyên nhân gốc trong mã nguồn ([candidate_job_matcher.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/candidate_job_matcher.py)):**
     * `JD-NET-02` (Senior .NET Architect — nhãn `L1`) yêu cầu 5 kỹ năng (*Microservices, Kubernetes, Redis, Clean Architecture, .NET*), CV ứng viên 2 năm kinh nghiệm chỉ khớp 1 kỹ năng (`.NET`) $\Rightarrow$ kích hoạt **Quy tắc 1 (1-Evidence Cap)** nên bị chặn trần ở **38 điểm**.
     * Ngược lại, `JD-NET-04` (Frontend Vue/React — nhãn `L0`) có cụm *"tương tác với các REST API backend"*. Bộ trích xuất tách `REST` và `API` thành **2 token riêng biệt** (`|M| = 2`), giúp `JD-NET-04` thoát khỏi Quy tắc 1; đồng thời CV có nhắc đến *"xây dựng API"* trong phần kinh nghiệm nên thoát cả Quy tắc 2 (Spam Cap). Dù bị gắn cờ `role_mismatch = True`, `JD-NET-04` vẫn đi vào Quy tắc 4 và đạt **41 điểm**, đứng trên `JD-NET-02` (38 điểm) và chiếm vị trí thứ 3.
   * **Ý nghĩa khoa học:** Thực nghiệm phơi bày rõ lỗi biên của bộ tokenizer từ khóa khi tách cụm danh từ ghép (`REST API` $\rightarrow$ `REST`, `API`), là cơ sở kỹ thuật trực tiếp để cải tiến danh mục từ khóa ở giai đoạn tiếp theo.
4. **Vì sao `MAP` và `P@3` của Keyword nhỉnh hơn Hybrid?**
   * Các chỉ số nhị phân (`MAP`, `P@3`, `R@3`) gộp chung nhãn `L1` và `L2` là "liên quan như nhau", nên **không phạt** lỗi đảo vị trí L1 lên trước L2 của Keyword ở Q-03, Q-05, Q-06; trong khi lại phạt mạnh ca biên Q-01 của Hybrid. Do đó, trong bài toán xếp hạng gợi ý việc làm phân tầng, `NDCG@K` phản ánh sát mục tiêu ưu tiên việc làm khớp nhất hơn so với `P@3` nhị phân.

#### 3.1.4. Kiểm định ý nghĩa thống kê thăm dò (Paired t-test, $N = 6$)

| Cặp so sánh đối chứng | Chỉ số | $t$-statistic | $p$-value (2-tailed) | Nhận định thận trọng |
| :--- | :---: | :---: | :---: | :--- |
| **Hybrid vs Exact / Synonym Keyword** | NDCG@3 | $+1.3252$ | $0.2424$ | Chiều cải thiện dương, chưa đạt ý nghĩa thống kê ở $N=6$ |
| **Hybrid vs Exact / Synonym Keyword** | NDCG@5 | $+2.0878$ | $0.0912$ | Xu hướng tích cực tiệm cận ngưỡng thăm dò ($p < 0.10$) |
| **Hybrid vs Pure Dense Embedding** | NDCG@3 | $+1.2853$ | $0.2550$ | Chiều cải thiện dương, chưa đạt ý nghĩa thống kê ở $N=6$ |
| **Hybrid vs Pure Dense Embedding** | NDCG@5 | $+1.8559$ | $0.1226$ | Ổn định ở Top 5 |
| **Hybrid vs Pure Dense Embedding** | MAP | $+2.0515$ | $0.0955$ | Xu hướng cải thiện tiệm cận ngưỡng thăm dò ($p < 0.10$) |
| **Hybrid vs Exact / Synonym Keyword** | MAP | $-1.0000$ | $0.3632$ | Chênh lệch âm nhỏ do ca biên Q-01, không có ý nghĩa thống kê |

> [!IMPORTANT]
> Với cỡ mẫu pilot $N = 6$ truy vấn và chưa hiệu chỉnh kiểm định bội (multiple testing correction), các giá trị $p$-value trên **chỉ mang tính chất phân tích thăm dò (Exploratory Analysis)**, không sử dụng để tuyên bố ý nghĩa thống kê xác nhận trên toàn bộ thị trường tuyển dụng.

---

### 3.2. Kết quả đo kiểm hiệu năng và tài nguyên cục bộ (Trả lời RQ2)

Toàn bộ phép đo được thực thi tự động qua [benchmark_ai_pipeline.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_ai_pipeline.py) trên máy cá nhân chạy CPU thuần túy (**AMD Ryzen 8C/16T, 15.42 GB RAM, Windows 11 Pro, Python 3.13.9, PyTorch 2.15.0+cpu, Ollama 0.5+**), lưu dữ liệu thô tại [benchmark_results.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_results.json).

![Phân tích độ trễ Pipeline AI cục bộ](nckh_charts/chart_2_latency_profiling.png)

*Hình 3.2: (A) Phân rã độ trễ Warm Latency của Semantic Matcher MiniLM cho 1 CV × 10 JDs; (B) Độ trễ Mean/P50/P90 và tốc độ sinh token (TPS) của Ollama Local `qwen2.5:3b` (Q4_K_M) theo độ dài đầu vào. Nguồn: [benchmark_results.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_results.json).*

#### 3.2.1. Hiệu năng Semantic Job Matcher (`paraphrase-multilingual-MiniLM-L12-v2`)

* **Khởi động nguội (Cold Start):** **$32,083.90\text{ ms}$** ($\approx 32.1\text{ s}$) — bao gồm toàn bộ thời gian nạp thư viện PyTorch, Sentence-Transformers và trọng số mô hình từ ổ đĩa lên RAM. Điều này cho thấy dịch vụ AI cần chạy dạng tiến trình nền thường trực (long-running FastAPI service), không khởi tạo lại theo từng request.
* **Mức chiếm dụng bộ nhớ RAM (RSS):** Ban đầu (sau khi nạp các thư viện cơ sở) $51.16\text{ MB}$ $\rightarrow$ sau nạp model **$1,146.95\text{ MB}$** $\rightarrow$ đỉnh quan sát được (Observed Peak RSS) **$1,194.84\text{ MB}$** ($\approx 1.17\text{ GB}$).
* **Độ trễ ổn định (Warm Latency — 10 lượt sau 2 lượt warm-up, 1 CV × 10 JDs):**

| Thống kê độ trễ | Giá trị đo được (ms) | Ghi chú kỹ thuật |
| :--- | :---: | :--- |
| **Mean $\pm$ Std** | **$394.81 \pm 34.03$** | Độ phân tán thấp ($CV \approx 8.6\%$) qua 10 lượt liên tiếp |
| **P50 (Median)** | **$383.27$** | $50\%$ số lượt hoàn tất dưới $0.38\text{ s}$ |
| **P90 / P95** | **$438.99$ / $453.56$** | Độ trễ phân vị cao dưới $0.46\text{ s}$ |
| **Min / Max** | $361.70$ / $468.13$ | Khoảng biến thiên thực đo |
| *Phân rã: Text Cleaning* | $0.01$ ($< 0.01\%$) | Không đáng kể |
| *Phân rã: Vector Embedding (11 văn bản)* | **$339.44$ ($86.0\%$)** | Nút thắt tính toán chính trên CPU |
| *Phân rã: Matcher với hot JD cache* | **$55.37$ ($14.0\%$)** | Gồm encode 1 CV + tra cứu LRU cache + chấm điểm & Knockout |

*Nhận xét quan trọng:* Khi JD vector đã nằm trong bộ nhớ đệm LRU (`hot cache`), thời gian thực thi của toàn bộ hàm `match_candidate_with_jobs` cho 1 CV với 10 JD chỉ còn **$\approx 55.4\text{ ms}$**, tức trung bình **$\approx 5.5\text{ ms/JD}$** — chứng minh hiệu quả rõ rệt của cơ chế `In-Memory LRU Vector Cache` trong việc giảm tải bước Vector Embedding ($86\%$ chi phí CPU).

#### 3.2.2. Hiệu năng mô hình sinh cục bộ (Ollama Local `qwen2.5:3b` — GGUF `Q4_K_M`)

Kịch bản đo: Viết lại bullet kinh nghiệm theo chuẩn STAR qua `127.0.0.1:11434` (`Temperature = 0.3`, `num_predict = 120`, dung lượng tệp GGUF $1.80\text{ GiB} / 1.93\text{ GB}$).

| Nhóm đầu vào | Độ dài input | Token sinh ra (Mean) | Mean Latency (ms) | P50 Latency (ms) | P90 Latency (ms) | Tốc độ sinh (TPS Mean) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **Ngắn (Short)** | 85 ký tự | 45.0 tokens | $4,045.94$ | $3,958.71$ | $4,445.27$ | **$11.50\text{ tok/s}$** |
| **Trung bình (Medium)** | 178 ký tự | 59.0 tokens | $6,193.94$ | $6,845.98$ | $7,135.88$ | **$10.53\text{ tok/s}$** |
| **Dài (Long)** | 287 ký tự | 94.7 tokens | $8,700.29$ | $8,407.92$ | $9,660.01$ | **$11.86\text{ tok/s}$** |

*Phân tích tốc độ và cảnh báo Grounding:*
* Mô hình duy trì tốc độ sinh ổn định **$10.53–11.86\text{ tokens/s}$** hoàn toàn trên CPU, với độ trễ $4.0\text{ s}–8.7\text{ s}$ tùy số token sinh ra — phù hợp cho tác vụ gợi ý biên tập CV bất đồng bộ (người dùng bấm nút chờ vài giây), nhưng **chưa đạt ngưỡng phản xạ hội thoại thời gian thực dưới 1.5 giây** nếu không có GPU rời hoặc cơ chế streaming token.
* **Cảnh báo trung thực về Hallucination / Grounding:** Ở mẫu đầu vào ngắn (*"Phát triển các module chức năng quản lý người dùng và sản phẩm bằng C# và SQL Server."*), mô hình tự thêm cụm *"...đảm bảo hiệu suất và khả năng tương tác của hệ thống"* vốn không có trong câu gốc. Do đó, hệ thống bắt buộc giữ cơ chế **Human-in-the-loop** (hiển thị bản gợi ý để người dùng kiểm tra, sửa và xác nhận trước khi lưu; không tự động ghi đè CV).

#### 3.2.3. Kiểm thử khả năng xử lý đa luồng trong tiến trình (In-Process Concurrency)

![Kiểm thử đa luồng In-Process: Thông lượng và Độ trễ](nckh_charts/chart_3_concurrency_scaling.png)

*Hình 3.3: Thông lượng (RPS) và độ trễ Mean / P95 của hàm `match_candidate_with_jobs` khi tăng số luồng đồng thời $N \in \{1, 5, 10, 20\}$ với hot JD cache (tổng 72 yêu cầu, 0 lỗi). Nguồn: [benchmark_results.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_results.json).*

| Số luồng ($N$) | Tổng yêu cầu | Lỗi | Thông lượng (RPS) | Độ trễ Mean (ms) | Độ trễ P50 (ms) | Độ trễ P95 (ms) |
| :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **$N = 1$** | 2 | 0 | $14.92$ | $65.98$ | $65.98$ | $73.64$ |
| **$N = 5$** | 10 | 0 | $16.95$ | $270.18$ | $265.47$ | $317.63$ |
| **$N = 10$** | 20 | 0 | **$19.62$** *(đỉnh)* | $452.14$ | $441.98$ | $631.19$ |
| **$N = 20$** | 40 | 0 | $17.38$ | $1,072.97$ | $1,057.94$ | $1,211.43$ |

*Phân tích xu hướng:*
* Hệ thống đạt **100% thành công (0/72 lỗi)** qua mọi mức tải, không phát sinh ngoại lệ tranh chấp bộ nhớ trên LRU cache.
* Thông lượng đạt đỉnh tại **$N = 10$ workers ($19.62\text{ RPS}$)**, sau đó suy giảm nhẹ xuống **$17.38\text{ RPS}$** tại $N = 20$ trong khi độ trễ P95 tăng gần gấp đôi ($631.19\text{ ms} \rightarrow 1,211.43\text{ ms}$). Hiện tượng này phù hợp với giả thuyết bão hòa luồng tính toán CPU (máy đo có 8 nhân vật lý / 16 luồng logic) khi số worker vượt quá năng lực song song của phần cứng (lưu ý: script không thu thập trực tiếp bộ đếm CPU utilization từng lõi nên đây là nhận định lý thuyết cần đo bổ sung ở bước tiếp theo).

---

### 3.3. Tổng kết giới hạn nghiên cứu và hướng phát triển (Limitations & Future Work)

| Hạng mục | Giới hạn hiện tại (Ghi nhận trung thực) | Hướng khắc phục đề xuất |
| :--- | :--- | :--- |
| **Quy mô tập đánh giá** | Tập Pilot `1.0-pilot` gồm 6 truy vấn (36 cặp) có chủ đích; Paired t-test mới ở mức thăm dò ($p \approx 0.09–0.25$). | Hoàn tất audit PII cho kho HUTECH (33 JD còn lại + 126 bài `MULTI_JD_SECTIONED`), mở rộng tập đánh giá lên $\ge 50$ truy vấn ngẫu nhiên và tính Cohen's Kappa. |
| **Bộ tách từ khóa (Tokenizer)** | Tách cụm danh từ kỹ thuật (`REST API` $\rightarrow$ `REST`, `API`) gây ca biên giảm P@3 tại Q-01. | Chuyển sang khớp cụm từ dài nhất trước (longest-match n-gram) và gộp định danh chuẩn trong `tech_keywords.json`. |
| **Chất lượng Grounding của LLM 3B** | `qwen2.5:3b` (Q4_K_M) có hiện tượng ngoại suy chi tiết khi đầu vào ngắn; độ trễ 4–8.7 s trên CPU. | Triển khai streaming response, bổ sung bộ kiểm chứng hậu xử lý (n-gram/entity grounding check) và thử nghiệm QLoRA fine-tuning trên `Qwen-2.5-7B` khi có GPU cục bộ. |
| **Phạm vi đo tải & Offline** | Concurrency benchmark đo in-process với hot cache (chưa có HTTP/FastAPI overhead); luồng TTS (`edge-tts`) vẫn cần Internet. | Bổ sung load test đầu-cuối qua HTTP (Locust/k6) với dữ liệu đa dạng và tích hợp TTS cục bộ (như Piper/VITS) nếu yêu cầu vận hành air-gapped 100%. |

---

### 3.4. Bảng truy xuất bằng chứng tái lập (Reproducibility Traceability Matrix)

| Thành phần trong báo cáo | Tệp nguồn / Script tái lập | Định danh toàn vẹn / Tham số khóa |
| :--- | :--- | :--- |
| Tập dữ liệu đánh giá Pilot | [tests/ranking_evaluation_dataset.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ranking_evaluation_dataset.json) | SHA-256: `1d818bfa6502edac1e1a5447e72a391e9359104d15ad28c4731749c538718800` |
| Nhật ký đồng thuận gán nhãn | [tests/annotation_audit_log_pilot.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/annotation_audit_log_pilot.json) | 36 cặp, 2 annotators, Raw Agreement = `88.89%` |
| Bảng & Biểu đồ Xếp hạng (Hình 3.1) | [tests/evaluate_ranking_metrics.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/evaluate_ranking_metrics.py) $\rightarrow$ [tests/ranking_metrics_report.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ranking_metrics_report.json) | Tie-breaking: `score DESC, job_id ASC`; Model: `MiniLM-L12-v2` |
| Bảng & Biểu đồ Hiệu năng (Hình 3.2, 3.3) | [tests/benchmark_ai_pipeline.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_ai_pipeline.py) $\rightarrow$ [tests/benchmark_results.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_results.json) | CPU AMD 8C/16T, 15.42 GB RAM, `qwen2.5:3b` (`Q4_K_M`, 1.80 GiB) |
| Script sinh bộ 3 biểu đồ PNG | [tests/generate_nckh_charts.ps1](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/generate_nckh_charts.ps1) | Đầu ra tại `docs/nckh_charts/chart_{1,2,3}_*.png` |
