<div align="center">

**BỘ GIÁO DỤC VÀ ĐÀO TẠO**  
**TRƯỜNG ĐẠI HỌC CÔNG NGHỆ TP. HỒ CHÍ MINH (HUTECH)**  
**KHOA CÔNG NGHỆ THÔNG TIN**

---

### BÁO CÁO TỔNG KẾT ĐỀ TÀI NGHIÊN CỨU KHOA HỌC SINH VIÊN

# NGHIÊN CỨU VÀ PHÁT TRIỂN KHUNG AI ĐA MÔ HÌNH CHẠY CỤC BỘ (LOCAL MULTI-MODEL AI FRAMEWORK) HỖ TRỢ LỌC, ĐÁNH GIÁ HỒ SƠ ỨNG VIÊN VÀ MÔ PHỎNG PHỎNG VẤN TUYỂN DỤNG THÔNG MINH

**Nhóm sinh viên thực hiện:**  
- Nguyễn Võ Lê Khoa *(Chủ nhiệm đề tài)*  
- Trần Thanh Hiệp  
- Nguyễn Thành Nhất Nam  
- Trần Đức Huy  

**Giảng viên hướng dẫn:** *(Điền họ tên & học vị GVHD)*  
**Mã đề tài / Hệ thống:** SmartCV AI (`SMARTCV-22` / `SMARTCV-23` / `SMARTCV-63`)  

*TP. Hồ Chí Minh, tháng 11 năm 2026*

</div>

---

## LỜI CAM ĐOAN

Nhóm tác giả xin cam đoan toàn bộ nội dung, mã nguồn triển khai, tập dữ liệu gán nhãn và số liệu thực nghiệm trình bày trong báo cáo này là kết quả nghiên cứu trung thực của nhóm dưới sự hướng dẫn của Giảng viên hướng dẫn. Mọi số liệu bảng biểu và đồ thị đều được trích xuất trực tiếp từ các tệp kết quả thô có mã băm toàn vẹn `SHA-256` kèm kịch bản tái lập, tuyệt đối không sao chép, chỉnh sửa hay làm đẹp số liệu; các hạn chế và kết quả không vượt kỳ vọng đều được phân tích khách quan theo đúng chuẩn mực liêm chính khoa học.

---

## TÓM TẮT ĐỀ TÀI (ABSTRACT)

**Tiếng Việt:**  
Quá trình sàng lọc hồ sơ ứng viên (CV) và đánh giá phỏng vấn tại các doanh nghiệp vừa và nhỏ thường đối mặt với ba rào cản lớn: (1) thuật toán so khớp từ khóa truyền thống dễ bị qua mặt bởi nhồi nhét từ khóa và đảo thứ hạng; (2) các mô hình ngôn ngữ lớn trên đám mây (Cloud LLMs) làm phát sinh rủi ro rò rỉ dữ liệu định danh cá nhân (PII) theo Nghị định 13/2023/NĐ-CP và chi phí API tăng theo quy mô; (3) hệ thống AI đơn mô hình không đáp ứng đồng thời được độ trễ mili-giây của tác vụ lọc hàng loạt và chiều sâu suy luận của tác vụ đánh giá chuyên môn. Đề tài đề xuất **Khung AI Đa mô hình Cục bộ (SmartCV Local Multi-Model Framework)** gồm ba tầng chuyên biệt chạy hoàn toàn trên phần cứng CPU phổ thông (`0 MB` GPU VRAM): tầng ẩn danh **PII Sanitizer v2**; tầng lọc và xếp hạng **Semantic Hybrid Matcher `v2.1`** (Bi-Encoder `MiniLM-L12-v2` + bộ nhớ đệm LRU + Longest-Match N-gram Tokenizer + bằng chứng dự án + Knockout Heuristics); và tầng đánh giá **QLoRA `smartcv-ats-3b`** (`Qwen2.5-3B` lượng tử hóa `Q4_K_M`) kết hợp **STAR Interview & Voice Hybrid Pipeline** (`faster-whisper` + `edge-tts` Cache). Thực nghiệm toàn diện trên `3.320` CV và `325` JD thật cho thấy: PII Sanitizer v2 giảm tỷ lệ rò rỉ PII tồn dư từ `94.82%` xuống **`0.06%`** (`99.522%` bảo toàn từ khóa IT); trên `600` cặp chuẩn vàng `SmartCV-Rank-v2.0` ($\kappa_w = 0.8661$), `Hybrid v2.1` dẫn đầu toàn bảng ở `MAP = 0.8316` và `R@5 = 0.5995`, vượt có ý nghĩa thống kê ($p < 0.05$) các baseline từ khóa và `v2.0`; trên `60` cặp chuẩn vàng ATS (Human Ceiling $r = 0.9884$), mô hình cục bộ `smartcv-ats-3b` giảm **`8.2×`** tỷ lệ ảo giác kỹ năng so với GBNF Schema (`41.89% → 5.13%`), đạt **`Pearson r = 0.8495`** ($p < 0.011$ so với Rule-based, Base 3B, Schema 3B và Llama-8B) với chi phí API **`$0.00`**; trên hệ thống HTTP End-to-End, phễu lọc `3.320` CV đạt `P50 = 39.79 ms` và toàn cụm Local vận hành ổn định trong **`~3.03 GB` RAM**.

**English:**  
Automated candidate screening and interview evaluation for small and medium enterprises face three persistent challenges: shallow keyword matching suffers from keyword stuffing and rank inversion; cloud-based LLMs introduce Personally Identifiable Information (PII) leakage risks and recurring API costs; and single-model architectures cannot simultaneously satisfy millisecond retrieval latency and deep rubric reasoning. We present **SmartCV**, a three-tier **Local Multi-Model AI Framework** operating on commodity CPU hardware (`0 MB` GPU VRAM): (1) **PII Sanitizer v2**, (2) **Semantic Hybrid Matcher `v2.1`** combining multilingual Bi-Encoder embeddings with LRU caching, Longest-Match N-gram tokenization, project-evidence scoring, and knockout heuristics, and (3) a 4-bit QLoRA fine-tuned **`smartcv-ats-3b`** evaluator paired with a **STAR Interview & Voice Hybrid Pipeline**. Extensive experiments on `3,320` real resumes and `325` job descriptions demonstrate that PII Sanitizer v2 reduces residual PII leakage from `94.82%` to **`0.06%`** while preserving `99.522%` of technical keywords. On the `600`-pair `SmartCV-Rank-v2.0` benchmark ($\kappa_w = 0.8661$), `Hybrid v2.1` achieves the highest `MAP` (`0.8316`) and `R@5` (`0.5995`), significantly outperforming lexical baselines and `v2.0` ($p < 0.05$). On the `60`-pair human-annotated ATS gold test set (human ceiling $r = 0.9884$), `smartcv-ats-3b` cuts skill hallucination by **`8.2×`** (`41.89% → 5.13%`), attains **`Pearson r = 0.8495`** ($p < 0.011$ over Rule-based, Base 3B, Schema 3B, and Llama-8B) at **`$0.00`** API cost, and executes end-to-end retrieval over `3,320` CVs in `39.79 ms` (`P50`) within a `~3.03 GB` combined RAM footprint.

---

## MỤC LỤC (TỔNG QUAN)

- **LỜI CAM ĐOAN & TÓM TẮT ĐỀ TÀI**
- **DANH MỤC BẢNG BIỂU, HÌNH VẼ & TỪ VIẾT TẮT**
- **PHẦN MỞ ĐẦU**
- **CHƯƠNG 1. CƠ SỞ LÝ THUYẾT VÀ TỔNG QUAN VẤN ĐỀ NGHIÊN CỨU**
- **CHƯƠNG 2. PHÂN TÍCH, THIẾT KẾ HỆ THỐNG VÀ PHƯƠNG PHÁP NGHIÊN CỨU**
- **CHƯƠNG 3. TRIỂN KHAI THỰC NGHIỆM VÀ XÂY DỰNG DỮ LIỆU CHUẨN VÀNG**
- **CHƯƠNG 4. KẾT QUẢ THỰC NGHIỆM, ĐÁNH GIÁ VÀ THẢO LUẬN**
- **KẾT LUẬN VÀ KIẾN NGHỊ**
- **TÀI LIỆU THAM KHẢO**
- **PHỤ LỤC A — MA TRẬN TRUY XUẤT NGUỒN GỐC & TÁI LẬP (`SHA-256`)**

---

## DANH MỤC HÌNH VẼ (300 DPI)

- **Hình 4.1 (`Fig. 1`):** Đối chứng 8 phương pháp xếp hạng CV–JD và kiểm định ý nghĩa thống kê $\Delta\text{NDCG@3}$ (`nckh/charts/fig1_rq1_ranking_8methods.png`).
- **Hình 4.2 (`Fig. 2`):** Nghiên cứu thành phần (Ablation Study) của Semantic Hybrid Matcher `v2.1` (`nckh/charts/fig2_rq1_ablation_study.png`).
- **Hình 4.3 (`Fig. 3`):** Đường cong hội tụ Train/Validation Loss khi huấn luyện QLoRA 4-bit `smartcv-ats-3b` (`nckh/charts/fig3_rq2_qlora_loss_curve.png`).
- **Hình 4.4 (`Fig. 4`):** So sánh độ tuân thủ JSON Schema và tỷ lệ ảo giác kỹ năng trên 6 cấu hình ATS (`nckh/charts/fig4_rq2_ats_schema_hallucination.png`).
- **Hình 4.5 (`Fig. 5`):** Đối chiếu Chuẩn vàng Con người (`Pearson r`, `Spearman ρ`, `MAE` & Wilcoxon) trên 6 cấu hình ATS (`nckh/charts/fig5_rq2_ats_human_alignment.png`).
- **Hình 4.6 (`Fig. 6`):** Biểu đồ đánh đổi Pareto: Độ trễ CPU vs Chất lượng chấm điểm vs Chi phí & Bảo mật (`nckh/charts/fig6_rq2_latency_cost_pareto.png`).
- **Hình 4.7 (`Fig. 7`):** Đánh giá Phỏng vấn AI chuẩn STAR trên 30 kịch bản đa ngành (`nckh/charts/fig7_rq3_star_interview.png`).
- **Hình 4.8 (`Fig. 8`):** Benchmark Voice AI Pipeline: Faster-Whisper `WER` (`V1` vs `V2`) & Edge-TTS Cache (`nckh/charts/fig8_rq3_voice_wer_tts.png`).
- **Hình 4.9 (`Fig. 9`):** Benchmark HTTP End-to-End: Cold/Warm Cache, Concurrency `N=1..20` & RSS RAM (`nckh/charts/fig9_rq4_e2e_ram_concurrency.png`).

---

## DANH MỤC TỪ VIẾT TẮT

| Từ viết tắt | Diễn giải đầy đủ |
| :--- | :--- |
| **ATS** | Applicant Tracking System (Hệ thống theo dõi và chấm điểm hồ sơ ứng viên) |
| **BM25** | Best Matching 25 (Thuật toán xếp hạng xác suất dựa trên tần suất từ) |
| **CI** | Confidence Interval (Khoảng tin cậy thống kê, mức 95%) |
| **CV / JD** | Curriculum Vitae (Hồ sơ ứng viên) / Job Description (Mô tả công việc) |
| **GGUF** | GPT-Generated Unified Format (Định dạng lượng tử hóa mô hình cục bộ) |
| **HMIR** | Hallucinated Metric Injection Rate (Tỷ lệ tự bịa thêm số liệu định lượng khi viết lại câu) |
| **ICC** | Intraclass Correlation Coefficient (Hệ số tương quan nội lớp) |
| **LLM** | Large Language Model (Mô hình ngôn ngữ lớn) |
| **LRU** | Least Recently Used (Chiến lược bộ nhớ đệm thay thế phần tử ít dùng nhất) |
| **MAE / RMSE** | Mean Absolute Error / Root Mean Squared Error (Sai số tuyệt đối trung bình / Căn sai số toàn phương trung bình) |
| **MAP / MRR / NDCG** | Mean Average Precision / Mean Reciprocal Rank / Normalized Discounted Cumulative Gain |
| **PII** | Personally Identifiable Information (Dữ liệu định danh cá nhân) |
| **QLoRA** | Quantized Low-Rank Adaptation (Tinh chỉnh thích ứng hạng thấp trên mô hình lượng tử hóa 4-bit) |
| **RRF** | Reciprocal Rank Fusion (Hợp nhất thứ hạng nghịch đảo) |
| **RSS** | Resident Set Size (Dung lượng RAM vật lý thực tế tiến trình chiếm giữ) |
| **RTF** | Real-Time Factor (Tỷ lệ thời gian xử lý âm thanh so với độ dài tệp âm thanh) |
| **STAR** | Situation – Task – Action – Result (Phương pháp cấu trúc câu trả lời phỏng vấn) |
| **STT / TTS** | Speech-to-Text (Nhận dạng giọng nói) / Text-to-Speech (Tổng hợp giọng nói) |
| **TTFT / TPS** | Time To First Token / Tokens Per Second (Độ trễ token đầu tiên / Tốc độ sinh token) |
| **WER / CER** | Word Error Rate / Character Error Rate (Tỷ lệ lỗi từ / Tỷ lệ lỗi ký tự) |

---

## PHẦN MỞ ĐẦU

### 1. Lý do lựa chọn đề tài
Trong thị trường tuyển dụng công nghệ thông tin (CNTT), mỗi vị trí thực tập hoặc kỹ sư sơ cấp thường thu hút hàng trăm hồ sơ (CV) với định dạng đa dạng (1 cột, 2 cột, song ngữ Việt–Anh). Các hệ thống lọc hồ sơ truyền thống dựa trên từ khóa thô dễ bỏ sót ứng viên dùng từ đồng nghĩa, đồng thời dễ bị qua mặt bởi hành vi nhồi nhét từ khóa (*keyword stuffing*). Ngược lại, việc gửi thẳng toàn bộ CV lên các dịch vụ LLM đám mây (Cloud APIs) gây ra rủi ro rò rỉ dữ liệu cá nhân (Họ tên, SĐT, Email, Ngày sinh, Địa chỉ) vi phạm quy định bảo vệ dữ liệu cá nhân (Nghị định 13/2023/NĐ-CP và GDPR), đồng thời tạo chi phí biến đổi lớn khi quy mô xử lý tăng lên hàng chục nghìn hồ sơ. Hơn nữa, bài toán tuyển dụng thông minh không chỉ dừng ở xếp hạng CV–JD mà còn đòi hỏi chấm điểm ATS có giải trình và hỗ trợ ứng viên luyện phỏng vấn theo chuẩn STAR bằng giọng nói. Do đó, việc nghiên cứu một **khung AI đa mô hình chạy cục bộ** vừa bảo toàn quyền riêng tư, vừa đạt độ chính xác cao trên phần cứng CPU phổ thông là cấp thiết cả về mặt học thuật lẫn thực tiễn.

### 2. Tổng quan tình hình nghiên cứu
Các hướng tiếp cận hiện nay chia thành bốn nhóm chính: (i) *So khớp từ khóa & BM25* [1] có tốc độ rất nhanh nhưng mù ngữ nghĩa; (ii) *Bi-Encoder đa ngữ* như Sentence-BERT, Multilingual MiniLM, BGE-M3, Multilingual E5 [3, 4, 5, 6] và *Hợp nhất thứ hạng RRF* [2] cải thiện khả năng hiểu ngữ nghĩa xuyên ngôn ngữ nhưng thiếu cơ chế kiểm chứng bằng chứng dự án; (iii) *Fine-tuning chuyên sâu cho Resume–JD Matching* như ConFit / ConFit v2 / ConFit v3 [7, 8, 9] chứng minh sức mạnh của học tương phản và LLM re-ranking nhưng thường đòi hỏi hạ tầng GPU lớn; (iv) *Mô hình ngôn ngữ nhẹ tinh chỉnh bằng LoRA/QLoRA* [10, 11, 12] và *LLM đánh giá có cấu trúc JSON / Phỏng vấn tự động* [15, 16, 17, 18, 19] mở ra khả năng chạy cục bộ, song vẫn tồn tại khoảng trống lớn về kiểm soát ảo giác (*hallucination*) trên mô hình nhỏ `3B` và thiếu thực nghiệm chuẩn hóa trên dữ liệu Việt–Anh thực tế.

### 3. Mục tiêu và Câu hỏi Nghiên cứu (`RQ1–RQ4`)
Nghiên cứu tập trung giải quyết bốn câu hỏi khoa học định lượng:
- **`RQ1` (Xếp hạng CV–JD):** Phương pháp *Semantic Hybrid Matcher `v2.1`* (kết hợp Bi-Encoder đa ngữ, Longest-Match N-gram Tokenizer, bằng chứng dự án và Knockout Heuristics) có cải thiện chất lượng xếp hạng trên bộ dữ liệu đa ngữ chuẩn vàng `600` cặp so với các baseline từ khóa, BM25, Dense thuần túy, RRF và phiên bản `v2.0` hay không? Thành phần nào đóng góp thực chất qua Ablation Study?
- **`RQ2` (Chấm điểm ATS cục bộ bằng QLoRA):** Khi chưng cất tri thức trên `400` mẫu sạch bằng QLoRA 4-bit cho `Qwen2.5-3B` (`smartcv-ats-3b`), mô hình cục bộ có giải quyết được tình trạng ảo giác kỹ năng của Constrained Decoding thuần túy và vượt ngưỡng đồng thuận chuyên gia ($r \ge 0.80$) trên tập Test độc lập với chi phí `$0` hay không?
- **`RQ3` (Phỏng vấn AI chuẩn STAR & Voice Pipeline):** Các mô hình cục bộ có khả năng phân tầng chất lượng câu trả lời STAR và kiểm chứng số liệu định lượng đáng tin cậy so với Cloud SOTA không? Pipeline giọng nói (`faster-whisper` + `edge-tts` Cache) có đạt tốc độ thời gian thực trên CPU và cải thiện nhận dạng *Code-switching Việt–Anh* không?
- **`RQ4` (Bảo mật PII & Hiệu năng Hệ thống End-to-End):** Lớp ẩn danh PII Sanitizer v2 giảm tỷ lệ rò rỉ dữ liệu cá nhân đến mức nào mà vẫn bảo toàn từ khóa kỹ thuật? Toàn bộ cụm dịch vụ `FastAPI + Ollama` tiêu tốn bao nhiêu RAM và chịu tải đồng thời ra sao khi vận hành thuần CPU (`0 MB` VRAM)?

### 4. Đối tượng, Phạm vi và Phương pháp Nghiên cứu
- **Đối tượng & Phạm vi:** Kho dữ liệu thực tế gồm `3.320` CV sinh viên/ứng viên CNTT (`1.660` tiếng Anh, `1.344` tiếng Việt, `190` song ngữ, `126` chưa xác định) và `325` JD chuẩn hóa V4 thuộc 10 nhóm nghề CNTT; phần cứng thử nghiệm là máy phổ thông Windows AMD64 (16 luồng CPU logic, `15.42 GB` RAM, **`0 MB` GPU VRAM**).
- **Phương pháp:** Nghiên cứu thực nghiệm định lượng (*Empirical Evaluation*) kết hợp khóa chuẩn vàng bằng gán nhãn mù hai chuyên gia + phân xử bên thứ ba (đo độ đồng thuận bằng Quadratic Weighted Kappa $\kappa_w$ [20] và Pearson $r$ / ICC), Group Split theo `cv_id` chống rò rỉ dữ liệu, và kiểm định ý nghĩa thống kê bằng **Bootstrap 95% CI** (`1.000` lần lặp), **Paired $t$-test**, **Wilcoxon signed-rank** và **Kruskal–Wallis**.

---

## CHƯƠNG 1. CƠ SỞ LÝ THUYẾT VÀ TỔNG QUAN VẤN ĐỀ NGHIÊN CỨU

### 1.1. Bài toán So khớp CV–JD và Các Mô hình Truy xuất Thông tin
Trong truy xuất thông tin tuyển dụng, các phương pháp truyền thống như Exact Keyword hay **Okapi BM25** [1] đánh giá độ tương đồng dựa trên tần suất xuất hiện từ khóa và độ dài tài liệu. Dù đạt độ trễ cực thấp, BM25 không nắm bắt được quan hệ đồng nghĩa (*"ASP.NET Core"* vs *"Dotnet Web API"*) và dễ bị đánh lừa bởi CV liệt kê dày đặc từ khóa nhưng thiếu ngữ cảnh thực thi. Ngược lại, kiến trúc **Bi-Encoder** như Sentence-BERT [3] và các biến thể đa ngữ (`paraphrase-multilingual-MiniLM-L12-v2` [4], `multilingual-e5-small` [6], `BGE-M3` [5]) ánh xạ độc lập CV và JD vào không gian vector chuẩn hóa $L_2$, cho phép tính nhanh độ tương đồng Cosine và lưu đệm (*Vector Cache*). Để dung hòa tín hiệu từ vựng và ngữ nghĩa, **Reciprocal Rank Fusion (RRF)** [2] kết hợp thứ hạng từ nhiều bộ truy xuất theo công thức $\text{RRF}(d) = \sum_{r} \frac{1}{k + \text{rank}_r(d)}$ ($k=60$). Tuy nhiên, các nghiên cứu gần đây như chuỗi **ConFit / ConFit v2 / ConFit v3** [7, 8, 9] chỉ ra rằng biểu diễn vector đơn thuần vẫn khó phân biệt cặp *Hard-Negative* (cùng ngành CNTT nhưng lệch cấp bậc hoặc thiếu kỹ năng cốt lõi), đòi hỏi kết hợp thêm tín hiệu bằng chứng cụ thể và cơ chế tái xếp hạng.

### 1.2. Tinh chỉnh Hiệu quả Tham số (QLoRA) & Đánh giá Có cấu trúc
Để triển khai mô hình ngôn ngữ lớn (như **Qwen2.5** [12]) trên máy chủ không có GPU rời, kỹ thuật **LoRA** [10] đóng băng trọng số gốc và chỉ huấn luyện các ma trận hạng thấp $\Delta W = B A$ ($r \ll d$). **QLoRA** [11] tiến thêm một bước khi lượng tử hóa mô hình nền về 4-bit NormalFloat (`NF4`) kết hợp lượng tử hóa kép (*double quantization*), giúp tinh chỉnh mô hình `3B–7B` trên một GPU miễn phí (như Colab T4 `16 GB` VRAM) rồi xuất ra định dạng `GGUF Q4_K_M` chạy trên CPU qua Ollama. Tuy vậy, nghiên cứu **JSONSchemaBench** [16] cảnh báo rằng ép định dạng JSON bằng văn phạm (*Constrained Decoding / GBNF*) chỉ bảo đảm tính hợp lệ cú pháp chứ không tự động khắc phục sai lệch ngữ nghĩa hoặc ảo giác nội dung (*hallucination*), đặc biệt khi mô hình nhỏ phải suy luận trên văn bản dài.

### 1.3. Phỏng vấn AI theo Chuẩn STAR, LLM-as-a-Judge & Voice Hybrid
Khái niệm **LLM-as-a-Judge** [15] và **LLM-as-an-Interviewer** [17] đặt nền móng cho việc sử dụng mô hình ngôn ngữ chấm điểm câu trả lời tự luận theo thang tiêu chí cố định. Nghiên cứu gần đây về chất lượng trả lời phỏng vấn [19] nhấn mạnh vai trò của ngữ cảnh thực tế (*Human-in-the-Loop / Context*) và cấu trúc **STAR** (*Situation, Task, Action, Result*) kèm số liệu định lượng. Đối với giao tiếp bằng giọng nói thời gian thực, công trình khảo sát tổ hợp `STT × LLM × TTS` cho phỏng vấn AI [18] chỉ ra độ trễ đầu cuối và tỷ lệ lỗi từ (`WER`) ở thuật ngữ chuyên ngành là hai nút thắt quyết định trải nghiệm người dùng.

### 1.4. Tổng hợp Khoảng trống Nghiên cứu (Research Gaps)

| Hướng tiếp cận hiện có | Ưu điểm nổi bật | Khoảng trống còn tồn tại | Giải pháp đề xuất của SmartCV |
| :--- | :--- | :--- | :--- |
| **Từ khóa / BM25 / RRF thuần túy** [1, 2] | Độ trễ < 10 ms, không tốn VRAM | Dễ bị *keyword stuffing*; thiếu bằng chứng sử dụng kỹ năng trong dự án | **Hybrid Matcher `v2.1`**: Vector + Longest-Match + Project Evidence + Knockout Rules |
| **Cloud LLM (GPT-4 / DeepSeek-V3 / R1)** [13, 14] | Suy luận sâu, JSON ổn định | Rò rỉ PII khi gửi hồ sơ thô ra ngoài; chi phí API tăng tuyến tính theo quy mô | **PII Sanitizer v2** + Chưng cất tri thức về **Local QLoRA 3B (`$0`)** |
| **Local LLM 3B + GBNF Schema** [12, 16] | Chạy offline, đúng cú pháp JSON | Tỷ lệ bịa kỹ năng (hallucination) cao; thứ tự khóa A→Z làm giảm chất lượng điểm | **QLoRA 400 mẫu sạch + `format="json"` + Post-Guardrails** |
| **Voice AI đơn thuần** [18] | Tương tác tự nhiên | Whisper nhận dạng kém khi ứng viên nói xen kẽ Việt–Anh (*Code-switching*) | **Faster-Whisper `base int8` + IT `initial_prompt`** & **Edge-TTS SHA-256 Cache** |

---

## CHƯƠNG 2. PHÂN TÍCH, THIẾT KẾ HỆ THỐNG VÀ PHƯƠNG PHÁP NGHIÊN CỨU

### 2.1. Kiến trúc Tổng thể Khung AI Đa mô hình Cục bộ
Hệ thống SmartCV tách biệt ứng dụng nghiệp vụ (`ASP.NET Core` + `Vue 3` + `SQL Server`) khỏi cụm suy luận AI cục bộ gồm hai dịch vụ độc lập giao tiếp qua mạng nội bộ `127.0.0.1`:
1. **`AiMatchService` (FastAPI, Python):** Đảm nhiệm trích xuất PDF 2 cột, ẩn danh PII Sanitizer v2, mã hóa vector `paraphrase-multilingual-MiniLM-L12-v2` (384 chiều), lưu đệm LRU `2.000` JD, chấm điểm Hybrid `v2.1` và nhận dạng giọng nói `faster-whisper`.
2. **Ollama Local Runtime (`127.0.0.1:11434`):** Vận hành các mô hình lượng tử hóa `GGUF Q4_K_M` gồm `smartcv-ats-3b` (chuyên biệt chấm điểm ATS) và `qwen2.5:3b` (phỏng vấn STAR & viết lại câu).
3. **Cổng Bảo vệ Cloud Tùy chọn (`PiiRedactionGuard.cs`):** Trong trường hợp người dùng hoặc thực nghiệm đối chứng kích hoạt Cloud API (`OpenAiCompatibleAiService.cs`), toàn bộ nội dung đi qua bộ lọc che giấu Email, SĐT, Ngày sinh, CCCD và liên kết cá nhân trước khi rời khỏi máy cục bộ.

### 2.2. Thiết kế PII Sanitizer v2 (`pii_extractor.py`)
Để khắc phục hạn chế của bộ lọc v1 (chỉ dùng 3 regex cơ bản), PII Sanitizer v2 triển khai 7 lớp lọc tuần tự kết hợp từ điển ~115 họ phổ biến Việt Nam và bộ bảo vệ từ khóa công nghệ (`TECH_DOMAIN_WHITELIST` & `TECH_LINE_GUARD` trên 97 từ khóa chuẩn trong `tech_keywords.json`). Các lớp bảo vệ này ngăn chặn việc xóa nhầm tên công nghệ có đuôi giống tên miền (như `.NET`, `ASP.NET Core`) hoặc cụm từ chuyên môn trùng mẫu địa chỉ, đồng thời che triệt để Email ngắt dòng PDF, SĐT dị dạng, Ngày sinh, Địa chỉ nhà, Họ tên thật và Người tham chiếu (`References`).

### 2.3. Thiết kế Semantic Hybrid Matcher `v2.1` (`candidate_job_matcher.py`)
Phiên bản `v2.1` nâng cấp từ `v2.0` thông qua bốn thành phần phối hợp:
1. **Bi-Encoder Vector Similarity (`45%`):** Tính tích vô hướng chuẩn hóa $L_2$ giữa vector CV và vector JD từ `MiniLM-L12-v2` (384 chiều).
2. **Longest-Match N-gram Tokenizer:** Khắc phục lỗi tách cụm danh từ ghép ở `v2.0` (ví dụ tách `"REST API"` thành `"REST"` và `"API"`, hoặc mất dấu chấm/cộng ở `C#`, `.NET Core`, `ASP.NET`) bằng thuật toán khớp cụm dài nhất theo biên từ.
3. **Project Evidence & Role Alignment:** Phân vùng CV (*Skills* vs *Projects/Experience*); kỹ năng có bằng chứng sử dụng trong dự án thực tế được tính hệ số `1.0`, kỹ năng chỉ liệt kê suông ở mục *Skills* tính hệ số `0.5` để chống *keyword stuffing*.
4. **Knockout Heuristics:** Áp dụng ngưỡng trần (*1-Evidence Cap* ở 38 điểm nếu chỉ khớp 1 kỹ năng; *Must-have Knockout* nhân hệ số `0.65` nếu thiếu kỹ năng bắt buộc).

### 2.4. Thiết kế Chưng cất QLoRA & Post-Guardrails cho ATS (`RQ2`)
- **Chưng cất dữ liệu sạch (`SmartCV-ATS-Train`):** Dùng Teacher `deepseek-flash` (tắt chế độ thinking mặc định qua `thinking: {"type": "disabled"}`) sinh dữ liệu JSON theo Rubric 4 tiêu chí (`skills_score`, `experience_score`, `education_score`, `overall_fit_score` cộng tổng ra `match_score` thang `0–100`) kèm trích dẫn nguyên văn (`evidence_quote`). Mọi mẫu sinh ra phải vượt qua bộ kiểm định **`ats_grounding_validator.py`** (kiểm tra khớp Schema + đối chiếu substring không phân biệt hoa thường trên văn bản CV thật) mới được giữ lại.
- **Khắc phục lỗi thứ tự khóa GBNF & Post-Guardrails:** Thực nghiệm phát hiện Ollama GBNF ép thuộc tính JSON theo thứ tự bảng chữ cái A→Z, đẩy `match_score` lên trước `sub_scores`, khiến mô hình 3B phải đoán tổng điểm trước khi phân tích từng thành phần. Chuyển sang chế độ `format="json"` (`json_object`) giữ nguyên thứ tự tự nhiên `sub_scores → match_score`, kết hợp hàm `apply_post_guardrails` tự động đồng bộ `match_score = sum(sub_scores)` và chuẩn hóa nhãn khuyến nghị ở hậu kỳ.

### 2.5. Thiết kế Đánh giá Phỏng vấn STAR & Voice Hybrid (`RQ3`)
- **Phỏng vấn STAR:** Đồng bộ nguyên mẫu prompt từ `Controllers/InterviewController.cs` chấm điểm 4 trụ cột STAR, bắt buộc kiểm chứng số liệu định lượng (`hasQuantifiedMetrics`) và viết lại câu trả lời tiếng Anh chuyên nghiệp (`improvedResponse`). Hệ thống đo thêm chỉ số an toàn **`HMIR`** (*Hallucinated Metric Injection Rate* — tỷ lệ mô hình tự bịa thêm con số/phần trăm vào phần viết lại khi câu trả lời gốc của ứng viên không có số liệu).
- **Voice AI Pipeline:** Dùng `faster-whisper` (`base`, `compute_type="int8"`, `cpu_threads=8`) chạy offline trên CPU. Để giải quyết lỗi nhận dạng *Code-switching Việt–Anh*, đề tài đề xuất bổ sung tham số `initial_prompt` chứa danh sách thuật ngữ CNTT phổ biến (không tốn thêm RAM hay độ trễ). Chiều TTS sử dụng `edge-tts` kết hợp bộ nhớ đệm băm `SHA-256` trên đĩa để phục vụ tức thì các câu hỏi lặp lại.

---

## CHƯƠNG 3. TRIỂN KHAI THỰC NGHIỆM VÀ XÂY DỰNG DỮ LIỆU CHUẨN VÀNG

### 3.1. Xây dựng & Khóa Chuẩn vàng 4 Bộ Dữ liệu Thực nghiệm (Chống Rò rỉ Dữ liệu)
Mọi tập dữ liệu đều tuân thủ nguyên tắc **Group Split theo `cv_id`** (không có bất kỳ CV nào ở tập Test xuất hiện trong tập Train QLoRA hoặc tập đối chứng khác) và được đóng băng bằng mã băm `SHA-256`:

1. **Kho `Clean_CVs_PII_v2.json` (`3.320` CV):** Xuất từ kiểm toán PII Sanitizer v2 (`SHA-256: 48b2933b...98e392ee`), gồm `1.660` EN, `1.344` VI, `190` song ngữ, `126` chưa xác định.
2. **Tập `SmartCV-Rank-v2.0` (`600` cặp, `Data/nckh/ranking_dataset_v2_600.json`, `SHA-256: 9788bc64...dae1a27f`):** Rút phân tầng `50` CV thật × `12` JD V4/CV bằng Multi-Retriever Pooling (`BM25 + MiniLM + BGE-M3`) để có đủ các cặp *Hard-Negative*. Hai thành viên chấm mù độc lập 3 mức (`0/1/2`); `114` ca bất đồng được người thứ ba phân xử dứt điểm tại `ranking_disagreements_to_adjudicate.csv`. Kết quả đạt **`Quadratic Weighted Kappa = 0.8661`** (mức *Almost Perfect*), `Cohen's κ = 0.7031`, `Raw Agreement = 81.0%` (`486/600`), `Adjacent Agreement = 99.67%`, chỉ có `2` cặp bất đồng cực đoan `0 vs 2`. Phân bố nhãn cuối: `L0 = 268`, `L1 = 165`, `L2 = 167`.
3. **Tập `SmartCV-ATS-Train` (`400` mẫu, `SHA-256: 3ed565ac...253339`) & `SmartCV-ATS-Test-60` (`60` cặp, `Data/nckh/ats_test_60_gold.json`, `SHA-256: 62e8ccc8...56163f`):** Tập Test gồm `60` cặp CV–JD thật (10 nhóm nghề × 6, `29 EN / 31 VI`, `20 High / 20 Med / 20 Low`, **0 trùng lặp `cv_id`** với 400 mẫu Train). Hai thành viên chấm mù độc lập theo Rubric cố định; trần đồng thuận chuyên gia đạt **`Pearson r = 0.9884`**, **`Spearman ρ = 0.9851`**, **`ICC(2,1) = 0.9778`**, **`MAE = 4.38` điểm/100** (`0/60` cặp lệch > 15 điểm).
4. **Tập `SmartCV-STAR-30` (`30` kịch bản, `SHA-256: 97f0e634...b23525b`) & `Voice-15` (`15` mẫu WAV 16kHz Mono):** Chia 4 tầng chất lượng STAR (`10 Nhóm A Xuất sắc có số liệu`, `8 Nhóm B Trung bình thiếu số liệu`, `6 Nhóm C Yếu`, `6 Nhóm D Lạc đề/Rỗng`) và 3 nhóm âm thanh (`5 Tiếng Việt thuần`, `5 Việt–Anh Code-switching`, `5 Tiếng Anh kỹ thuật`).

### 3.2. Cấu hình Phần cứng & Quá trình Huấn luyện QLoRA
- **Môi trường suy luận cục bộ (`RQ1–RQ4`):** Windows 11 AMD64, 16 luồng CPU logic, `15.42 GB` RAM vật lý, **`0 MB` GPU VRAM**, Python `3.11.9` / PyTorch CPU, Ollama cục bộ (`127.0.0.1:11434`).
- **Môi trường huấn luyện QLoRA (`smartcv-ats-3b`):** Google Colab Tesla T4 (`16 GB` VRAM), Unsloth `Qwen2.5-3B-Instruct-bnb-4bit` (`NF4`, `r=16`, `lora_alpha=32`, 7 linear projections, `train_on_responses_only`, `packing=False`, `MAX_SEQ_LENGTH=3072`, `LR=2e-4 cosine`, 3 epochs, Group Split `360 Train / 40 Val`). Thời gian train: **`50.5` phút** (`3,032.37s`), Peak VRAM: **`8.7 GB`**, Final Avg Train Loss: **`0.473`**, Validation Loss cuối: **`0.4749`**. Sau đó xuất GGUF `Q4_K_M` (`1,929,902,688` bytes ≈ `1.80 GiB` / `1.9 GB` trên Ollama).

---

## CHƯƠNG 4. KẾT QUẢ THỰC NGHIỆM, ĐÁNH GIÁ VÀ THẢO LUẬN

### 4.1. Kết quả Kiểm toán Ẩn danh PII Sanitizer v2 (Nền tảng Bảo mật `RQ4`)

| Phạm vi kiểm toán | Tỷ lệ còn lọt PII ở v1 | Tỷ lệ còn lọt PII ở **v2** | Mức giảm tương đối | Bảo toàn từ khóa IT (`97` từ chuẩn) |
| :--- | :---: | :---: | :---: | :---: |
| **Toàn kho `3.320` CV thật** | `94.82%` (`3.148/3.320`) | **`0.06%`** (`2` bản ghi trùng `cv_id=2305`) | **`99.94%`** | **`99.522%`** (`46.037` từ khóa) |
| **Mẫu phân tầng `100` CV (`seed=42`)** | `93.00%` (`93/100`) | **`0.00%`** (`0/100`) | **`100.00%`** | **`99.511%`** (`1.432` từ khóa) |

PII Sanitizer v2 ẩn danh thêm **`10.541` thực thể cá nhân** (địa chỉ, họ tên thật, ngày sinh, URL dị dạng, SĐT, người tham chiếu) mà chỉ sai khác `0.478%` từ khóa IT (chủ yếu do chủ đích che username trong link `github.com/<username>` và từ đồng âm nằm trong tên địa danh như *"Go Vap"*).

---

### 4.2. Kết quả Xếp hạng CV–JD (`RQ1` — `SmartCV-Rank-v2.0`, `600` cặp)

![Đối chứng 8 phương pháp xếp hạng CV–JD và kiểm định ý nghĩa thống kê](../charts/fig1_rq1_ranking_8methods.png)  
*Hình 4.1: Đối chứng 8 phương pháp trên 50 truy vấn CV (`600` cặp) và Forest Plot $\Delta\text{NDCG@3}$ kèm Bootstrap 95% CI.*

| Phương pháp | **NDCG@3** | **NDCG@5** | **MRR** | **MAP** | **P@3** | **R@5** | Paired $t$ $p$ (`NDCG@3` vs `v2.1`) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `BL1_Exact_Keyword` | `0.5257` | `0.6157` | `0.7835` | `0.7760` | `0.7067` | `0.5642` | `0.0035` *(Có)* |
| `BL2_Synonym_Keyword` | `0.5325` | `0.6203` | `0.8019` | `0.7812` | `0.7200` | `0.5655` | `0.0038` *(Có)* |
| `BL3_Okapi_BM25` | `0.5073` | `0.5546` | `0.7883` | `0.7224` | `0.6467` | `0.4823` | `0.0057` *(Có)* |
| `BL4_Dense_MiniLM` | `0.6663` | `0.7060` | `0.8550` | `0.8131` | `0.7733` | `0.5844` | `0.4394` *(NS)* |
| `BL5_Dense_multilingual_e5_small` | `0.6452` | `0.6971` | **`0.8850`** | `0.8269` | `0.8067` | `0.5933` | `0.7995` *(NS)* |
| `BL6_RRF_BM25_MiniLM` | **`0.6855`** | **`0.7131`** | `0.8783` | `0.8234` | **`0.8333`** | `0.5983` | `0.1627` *(NS)* |
| `BL7_Hybrid_v2_0` | `0.5781` | `0.6442` | `0.8269` | `0.7970` | `0.7467` | `0.5707` | `0.0463` *(Có)* |
| **`Proposed_Hybrid_v2_1`** | `0.6339` | `0.6961` | `0.8767` | **`0.8316`** | `0.8067` | **`0.5995`** | `—` |

![Nghiên cứu thành phần Ablation Study của Hybrid Matcher v2.1](../charts/fig2_rq1_ablation_study.png)  
*Hình 4.2: Nghiên cứu thành phần (Ablation Study) 5 cấu hình của `Semantic Hybrid Matcher v2.1`.*

**Thảo luận trung thực `RQ1`:**
1. **`Proposed_Hybrid_v2_1` dẫn đầu toàn bảng về `MAP = 0.8316` và `R@5 = 0.5995`**, đồng thời vượt có ý nghĩa thống kê ($p < 0.05$) toàn bộ 3 baseline từ khóa (`BL1–BL3`) và vượt rõ rệt phiên bản tiền nhiệm `BL7_Hybrid_v2_0` ($\Delta\text{NDCG@3} = +0.0558$, $p = 0.0463$; Wilcoxon $p = 0.0426$).
2. **Đóng góp kỹ thuật vững chắc nhất của `v2.1` là Longest-Match Tokenizer:** Khi tắt thành phần này (`wo_Longest_Match_Tokenizer`), `NDCG@3` giảm `-0.0558` ($p = 0.0463$), `NDCG@5` giảm `-0.0519` ($p = 0.0328$) và `MAP` giảm `-0.0346` ($p = 0.0169$).
3. **Phát hiện giới hạn từ Ablation Study & So sánh `BL6_RRF`:** Trên tập Hard-Negative `600` cặp, `BL6_RRF_BM25_MiniLM` đạt `NDCG@3 = 0.6855` (chênh lệch so với `v2.1` chưa có ý nghĩa thống kê, $p = 0.1627$). Khi tắt `Project_Evidence` (`NDCG@3 = 0.6775`, $p = 0.0332$) hoặc `Knockout_Rules` (`0.6516`, $p = 0.3955$), điểm Top-3 lại tăng tiệm cận `BL6`. Nguyên nhân: nhiều CV sinh viên thực tế viết gọn phần mô tả dự án nên luật phạt cứng đẩy một số cặp phù hợp (`L1/L2`) xuống khỏi Top-3 — đây là căn cứ thực nghiệm quan trọng để chuyển từ ngưỡng phạt cứng sang trọng số mềm trong tương lai.

---

### 4.3. Kết quả Đánh giá ATS Cục bộ bằng QLoRA (`RQ2` — `60` cặp Chuẩn vàng)

![Đường cong hội tụ QLoRA 4-bit SmartCV-ATS-3B](../charts/fig3_rq2_qlora_loss_curve.png)  
*Hình 4.3: Đường cong Train/Validation Loss khi huấn luyện QLoRA 4-bit cho `smartcv-ats-3b` trên Google Colab T4.*

![So sánh JSON Schema và tỷ lệ ảo giác kỹ năng trên 6 cấu hình ATS](../charts/fig4_rq2_ats_schema_hallucination.png)  
*Hình 4.4: Độ tuân thủ JSON Schema 3 tầng và tỷ lệ ảo giác kỹ năng (*Claim-Level Hallucination %*) trên `6 × 60 = 360` lượt.*

![Đối chiếu Chuẩn vàng Con người và kiểm định Wilcoxon trên 6 cấu hình ATS](../charts/fig5_rq2_ats_human_alignment.png)  
*Hình 4.5: Đối chiếu Chuẩn vàng Con người (`Pearson r`, `Spearman ρ`, `MAE 95% CI`) và kiểm định Wilcoxon so với `C4`.*

![Biểu đồ đánh đổi Pareto độ trễ CPU vs chất lượng vs chi phí](../charts/fig6_rq2_latency_cost_pareto.png)  
*Hình 4.6: Biểu đồ đánh đổi Pareto giữa độ trễ CPU, tương quan chuẩn vàng, chi phí API và bảo mật dữ liệu.*

| Cấu hình (`N = 60` cặp) | Guard Schema (%) | Claims / Bịa | **Hallucination (%)** | **Pearson $r$** | **Spearman $\rho$** | **MAE (`95% CI`)** | P50 (ms) | Cost / 10k CV |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **`C1` Rule-Based ATS** | `100.00%` | `78 / 0` | `0.00%` | `0.5376` | `0.4984` | `17.86` `[14.20, 21.49]` | `144.6` | `$0.00` |
| **`C2` Qwen2.5-3B Base** | `76.67%` | `194 / 109` | **`56.19%`** | `0.3918` | `0.4042` | `20.23` `[16.94, 23.54]` | `4,173.0` | `$0.00` |
| **`C3` Qwen2.5-3B + GBNF** | `95.00%` | `148 / 62` | **`41.89%`** | `0.2849` | `0.3837` | `21.06` `[17.89, 24.15]` | `4,204.3` | `$0.00` |
| **`C4` SmartCV-ATS-3B (QLoRA)** | **`98.33%`** | **`312 / 16`** | **`5.13%`** | **`0.8495`** | **`0.8461`** | **`13.45` `[10.86, 16.03]`** | `10,827.2` | **`$0.00`** |
| **`C5` Llama 3.1 8B + Schema** | `98.33%` | `120 / 14` | `11.67%` | `0.5535` | `0.5890` | `18.87` `[15.13, 22.95]` | `37,369.6` | `$0.00` |
| **`C6` DeepSeek Cloud** *(Teacher)* | `96.67%` | `304 / 8` | `2.63%` | `0.9278` | `0.9424` | `9.82` `[8.00, 11.77]` | `3,321.7` | `$12.09` *(~$5)* |

**Thảo luận `RQ2`:**
1. **Constrained Decoding (`C3`) không giải quyết được ảo giác:** Ép GBNF Schema giúp `Guard Schema` tăng từ `76.67% → 95.00%` nhưng tỷ lệ bịa kỹ năng vẫn rất cao (`41.89%`) và tương quan chuẩn vàng kém (`r = 0.2849`).
2. **QLoRA `smartcv-ats-3b` (`C4`) vượt qua ngưỡng Gate $r \ge 0.80$:** Chỉ với `400` mẫu Train sạch, `C4` giảm **`8.2×`** ảo giác so với `C3` (`41.89% → 5.13%`), trích gấp đôi số kỹ năng đúng (`148 → 312`), đạt **`Pearson r = 0.8495`**, **`Spearman ρ = 0.8461`**, **`MAE = 13.45`** (đồng thời tái lập Teacher `C6` với $r = 0.9295, \text{MAE} = 6.08$). Trên cả Paired $t$-test lẫn Wilcoxon, `C4` giảm MAE có ý nghĩa thống kê so với `C1` ($p = 0.011$), `C2` ($p < 0.001$), `C3` ($p < 0.001$) và `C5` (`llama3.1:8b` dù nặng hơn `2.6×` vẫn bịa `2.3×` nhiều hơn và chậm hơn `3.45×` trên CPU, $p = 0.010$).

---

### 4.4. Kết quả Phỏng vấn AI chuẩn STAR & Voice Pipeline (`RQ3`)

![Đánh giá Phỏng vấn AI chuẩn STAR trên 30 kịch bản](../charts/fig7_rq3_star_interview.png)  
*Hình 4.7: Phân tầng điểm STAR trên 4 nhóm kịch bản (`A/B/C/D`) và các chỉ số `Schema`, `Metric F1`, `Expected Range Acc`, `HMIR`.*

![Benchmark Voice AI Pipeline Faster-Whisper và Edge-TTS Cache](../charts/fig8_rq3_voice_wer_tts.png)  
*Hình 4.8: Tỷ lệ lỗi từ (`WER`) của Faster-Whisper `base int8` theo nhóm ngôn ngữ (`V1` vs `V2`) và hiệu quả bộ nhớ đệm Edge-TTS.*

- **Thực nghiệm 1 (STAR Interview — `120` lượt):** Tất cả cấu hình đều phân biệt được 4 tầng kịch bản ở mức rất có ý nghĩa thống kê (Kruskal–Wallis $p < 0.0001$). Trong đó, **`S2_Qwen3B_JSON`** (đang chạy trên web) đạt `100%` Schema, `Metric Verify F1 = 82.35%`, `r = 0.8841` so với `S4`, **`HMIR = 0.0%`** và `P50 = 6.32s`, nhưng bị hiện tượng neo trần `70` điểm ở cả Nhóm A và Nhóm B. **`S3_Llama3.1_8B`** nâng `Metric F1` lên `94.74%` và `r = 0.9488` nhưng quá chậm trên CPU (`P50 = 75.99s`). Đáng chú ý, **`S4_DeepSeek_Cloud`** đạt `Metric F1 = 100%` và `RangeAcc = 90%`, song phát hiện **`HMIR = 15.0%`** (`3/20` câu không có số liệu bị mô hình tự chèn thêm con số mẫu khi viết lại tiếng Anh) — chứng minh cần giữ nguyên hậu kiểm an toàn ngay cả với mô hình Cloud lớn.
- **Thực nghiệm 2 (Voice AI Pipeline — `15` mẫu WAV 16kHz Mono):** `Edge-TTS` kết hợp bộ nhớ đệm `SHA-256` rút ngắn độ trễ từ `6,295.95 ms` (Miss P50) xuống **`7.60 ms`** (Hit P50, **tăng tốc `828.4×`**). Ở chiều STT, `faster-whisper base int8` (8 threads CPU) đạt **`RTF = 0.1338–0.1537`** (`P50 ≈ 1.02s`), nhanh gấp `~6.5–7.5×` thời gian thực. Đặc biệt, khi bổ sung `initial_prompt` thuật ngữ CNTT (`V2`), `WER` toàn tập giảm từ `23.90% → 18.52%`, riêng nhóm **Việt–Anh Code-switching giảm `16.46` điểm %** (`48.66% → 32.20%`) và tỷ lệ nhận diện từ khóa kỹ thuật tăng từ `43.75% → 62.50%` với `0 MB` RAM và `0 ms` độ trễ tăng thêm.

---

### 4.5. Kết quả Hiệu năng HTTP End-to-End & Tài nguyên Hệ thống (`RQ4`)

![Benchmark HTTP End-to-End FastAPI và Ollama](../charts/fig9_rq4_e2e_ram_concurrency.png)  
*Hình 4.9: Độ trễ HTTP E2E (Cold vs Warm Cache & Lọc `3.320` CV), chịu tải đồng thời `N=1..20` và phân bổ RAM RSS.*

- **Khởi động & Phễu lọc Vector Cache:** FastAPI khởi động lạnh trong `21.80s`; API `/api/match/fast-filter` quét toàn bộ `3.320` CV `pii_v2` đạt `P50 = 39.79 ms` (`P95 = 44.40 ms`).
- **Hiệu quả LRU Cache (`v2.1`):** So khớp lô `10` JD giảm từ `417.49 ms` (Cold) xuống **`90.22 ms`** (Warm, **nhanh hơn `5.07×`**); lô `20` JD giảm từ `763.95 ms` xuống **`157.02 ms`** (**`4.68×`**).
- **Chịu tải đồng thời (`N = 1..20`):** Với 1 worker `uvicorn` trên CPU, thông lượng bão hòa ổn định quanh **`10.74 – 10.96 RPS`** với **`0.0%` lỗi** ở mọi mức tải; RAM của FastAPI đứng yên ở `~900 MB` (không rò rỉ bộ nhớ).
- **Dấu chân RAM toàn cụm Local (`0 MB VRAM`):** Tổng RAM đo theo toàn cây tiến trình (`Win32 Toolhelp` + `/api/ps`) là **`FastAPI (~896 MB) + Ollama Qwen-3B (~2,131 MB) ≈ 3,027 MB` (`~3.03 GB`)**, vận hành hoàn toàn khả thi trên máy tính phổ thông `8–16 GB` RAM. Ollama Streaming đạt **`TTFT = 86.59 ms`** và tốc độ sinh **`13.79 tok/s`** trên prompt trung bình.

---

## KẾT LUẬN VÀ KIẾN NGHỊ

### 1. Kết luận
Đề tài đã xây dựng hoàn chỉnh và kiểm chứng thực nghiệm thành công **Khung AI Đa mô hình Cục bộ SmartCV** trên dữ liệu tuyển dụng CNTT thực tế (`3.320` CV, `325` JD). Các đóng góp chính đã được chứng minh bằng kiểm định thống kê: (1) PII Sanitizer v2 giảm rò rỉ PII xuống `0.06%` với `99.522%` bảo toàn từ khóa kỹ thuật; (2) Semantic Hybrid `v2.1` với Longest-Match Tokenizer cải thiện có ý nghĩa thống kê so với từ khóa, BM25 và `v2.0` trên `600` cặp chuẩn vàng ($\kappa_w = 0.8661$); (3) QLoRA 4-bit `smartcv-ats-3b` giải quyết triệt để điểm yếu ảo giác của Constrained Decoding (`41.89% → 5.13%`), đạt đồng thuận chuyên gia **`r = 0.8495`** ($p < 0.011$) ở chi phí `$0`; (4) Pipeline phỏng vấn STAR & Voice đạt thời gian thực trên CPU (`RTF = 0.1338`, TTS Cache `828.4×`) và toàn hệ thống vận hành gọn trong `~3.03 GB` RAM.

### 2. Hạn chế và Rủi ro Hợp lệ (Threats to Validity)
- **Rủi ro tồn dư PII (`0.06%`):** Còn 2 bản ghi trùng lặp của 1 hồ sơ (`cv_id="2305"`) chứa SĐT dị dạng; cần bổ sung kiểm tra chống trùng lặp và mở rộng quy tắc nhận diện định dạng số đặc biệt.
- **Độ khắt khe của luật phạt cứng ở `RQ1`:** `Project_Evidence` và `Knockout_Rules` giúp chống nhồi từ khóa nhưng hơi chặt với CV sinh viên viết gọn trên tập Hard-Negative.
- **Giới hạn phần cứng & dịch vụ phụ trợ:** Mô hình `3B` cục bộ vẫn có độ trễ `P50 ≈ 10.83s`/CV cho tác vụ chấm sâu ATS; `Qwen-3B` ở STAR bị neo trần `70` điểm và `edge-tts` cần kết nối Internet khi Cache Miss.

### 3. Kiến nghị và Hướng phát triển
- Triển khai ngay `initial_prompt` thuật ngữ CNTT vào module Faster-Whisper trên hệ thống web thực tế (không tốn chi phí phần cứng, giảm `16.46` điểm % WER Code-switching).
- Tinh chỉnh trọng số mềm (*soft penalty*) cho `Project_Evidence` và `Knockout_Rules` trong `Hybrid Matcher` kết hợp cơ chế RRF để tận dụng ưu thế Top-3 của `BL6`.
- Mở rộng fine-tuning QLoRA cho tác vụ chấm điểm STAR (`S2`) nhằm gỡ nút thắt neo trần `70` điểm và ngăn chặn `HMIR`.

---

## TÀI LIỆU THAM KHẢO (20 NGUỒN ĐÃ XÁC THỰC)

[1] S. Robertson and H. Zaragoza, "The Probabilistic Relevance Framework: BM25 and Beyond," *Foundations and Trends in Information Retrieval*, vol. 3, no. 4, pp. 333–389, 2009.  
[2] G. V. Cormack, C. L. A. Clarke, and S. Buettcher, "Reciprocal Rank Fusion Outperforms Condorcet and Individual Rank Learning Methods," in *Proc. ACM SIGIR*, pp. 758–759, 2009.  
[3] N. Reimers and I. Gurevych, "Sentence-BERT: Sentence Embeddings using Siamese BERT-Networks," in *Proc. EMNLP-IJCNLP*, pp. 3982–3992, 2019 (arXiv:1908.10084).  
[4] N. Reimers and I. Gurevych, "Making Monolingual Sentence Embeddings Multilingual using Knowledge Distillation," in *Proc. EMNLP*, pp. 4512–4525, 2020 (arXiv:2004.09813).  
[5] J. Chen et al., "BGE M3-Embedding: Multi-Lingual, Multi-Functionality, Multi-Granularity Text Embeddings Through Self-Knowledge Distillation," *arXiv:2402.03216*, 2024.  
[6] L. Wang et al., "Multilingual E5 Text Embeddings: A Technical Report," *arXiv:2402.05672*, 2024.  
[7] X. Yu, J. Zhang, and Z. Yu, "ConFit: Improving Resume-Job Matching using Data Augmentation and Contrastive Learning," *arXiv:2401.16349*, 2024.  
[8] X. Yu et al., "ConFit v2: Improving Resume-Job Matching using Hypothetical Resume Embedding and Runner-Up Hard-Negative Mining," in *Findings of ACL*, 2025 (arXiv:2502.12361).  
[9] X. Yu et al., "ConFit v3: Improving Resume-Job Matching with LLM-based Re-Ranking," *arXiv:2605.09760*, 2026.  
[10] E. J. Hu et al., "LoRA: Low-Rank Adaptation of Large Language Models," in *ICLR*, 2022 (arXiv:2106.09685).  
[11] T. Dettmers et al., "QLoRA: Efficient Finetuning of Quantized LLMs," in *NeurIPS*, vol. 36, 2023 (arXiv:2305.14314).  
[12] Qwen Team, "Qwen2.5 Technical Report," *arXiv:2412.15115*, 2024.  
[13] DeepSeek-AI, "DeepSeek-V3 Technical Report," *arXiv:2412.19437*, 2024.  
[14] DeepSeek-AI, "DeepSeek-R1: Incentivizing Reasoning Capability in LLMs via Reinforcement Learning," *arXiv:2501.12948*, 2025.  
[15] L. Zheng et al., "Judging LLM-as-a-Judge with MT-Bench and Chatbot Arena," in *NeurIPS*, vol. 36, 2023 (arXiv:2306.05685).  
[16] S. Geng et al., "JSONSchemaBench: A Rigorous Benchmark of Structured Outputs for Language Models," in *ICML*, 2025 (arXiv:2501.10868).  
[17] E. Kim et al., "LLM-as-an-Interviewer: Beyond Static Testing Through Dynamic LLM Evaluation," in *Findings of ACL*, 2025 (arXiv:2412.10424).  
[18] A. Ansari et al., "Evaluating Speech-to-Text x LLM x Text-to-Speech Combinations for AI Interview Systems," *arXiv:2507.16835*, 2025.  
[19] Anonymous Authors, "Context Over Compute: Human-in-the-Loop Outperforms Iterative Chain-of-Thought Prompting in Interview Answer Quality," *arXiv:2603.09995*, 2026.  
[20] J. Cohen, "Weighted kappa: Nominal scale agreement provision for scaled disagreement or partial credit," *Psychological Bulletin*, vol. 70, no. 4, pp. 213–220, 1968.  

---

## PHỤ LỤC A — MA TRẬN TRUY XUẤT NGUỒN GỐC & TÁI LẬP (`SHA-256`)

| Thành phần / Bảng / Hình | Tệp dữ liệu gốc | Mã SHA-256 (12 ký tự đầu) | Lệnh tái lập |
| :--- | :--- | :--- | :--- |
| **PII Audit (Mục 4.1)** | `tests/pii_audit_results_v2.json` | *(Offline Audit)* | `AiMatchService\venv\Scripts\python.exe tests/run_pii_sanitizer_v2_audit.py` |
| **RQ1 Gold (`600` cặp)** | `Data/nckh/ranking_dataset_v2_600.json` | `9788bc6436f0` | `AiMatchService\venv\Scripts\python.exe tests/compute_ranking_kappa_v2.py --freeze` |
| **RQ1 Benchmark & Ablation (Hình 4.1–4.2)** | `tests/results_rq1_ranking_v2.json` / `results_rq1_ablation.json` | `cdea66ba5815` / `89b9724c32fc` | `AiMatchService\venv\Scripts\python.exe tests/evaluate_ranking_v2.py` |
| **RQ2 QLoRA Training (Hình 4.3)** | `tests/qlora_training_metrics.json` | `1645593fa49b` | `notebooks/train_qwen25_ats_qlora.ipynb` (Colab T4) |
| **RQ2 Gold (`60` cặp)** | `Data/nckh/ats_test_60_gold.json` | `62e8ccc835fc` | `AiMatchService\venv\Scripts\python.exe tests/freeze_ats_test_gold_v2.py --freeze` |
| **RQ2 Benchmark (Hình 4.4–4.6)** | `tests/results_rq2_ats.json` | `0b89730a4a85` | `AiMatchService\venv\Scripts\python.exe tests/evaluate_ats_rq2.py --configs ...` |
| **RQ3 STAR (Hình 4.7)** | `tests/results_rq3_star.json` | `62b5941a6e13` | `AiMatchService\venv\Scripts\python.exe tests/evaluate_interview_rq3.py` |
| **RQ3 Voice (Hình 4.8)** | `tests/results_rq3_voice.json` | `6ec9c5173db4` | `AiMatchService\venv\Scripts\python.exe tests/benchmark_voice_pipeline.py` |
| **RQ4 HTTP E2E (Hình 4.9)** | `tests/results_rq4_e2e.json` | `353eecb7b3e0` | `AiMatchService\venv\Scripts\python.exe tests/benchmark_http_e2e_rq4.py` |
| **Xuất trọn bộ 9 hình 300 DPI** | `nckh/charts/chart_manifest.json` | *(Đồng bộ unit test)* | `AiMatchService\venv\Scripts\python.exe nckh/scripts/generate_nckh_charts.py` |
