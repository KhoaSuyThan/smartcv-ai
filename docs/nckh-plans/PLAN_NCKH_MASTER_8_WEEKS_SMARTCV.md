# KẾ HOẠCH TỔNG THỂ NCKH 8 TUẦN (MASTER RESEARCH PLAN — SMARTCV AI)

> **Tên đề tài:** *Nghiên cứu và phát triển khung AI đa mô hình chạy cục bộ (Local Multi-Model AI Framework) hỗ trợ lọc, đánh giá hồ sơ ứng viên và mô phỏng phỏng vấn tuyển dụng thông minh*  
> **Khung thời gian:** 8 tuần (24/11/2026 – 18/01/2027) trước mốc nộp bản thảo báo cáo NCKH & bài báo khoa học  
> **Nhóm thực hiện:** Nguyễn Võ Lê Khoa (Chủ nhiệm), Trần Thanh Hiệp, Nguyễn Thành Nhất Nam, Trần Đức Huy — Khoa CNTT  
> **Chiến lược API đối chứng & vận hành:** Thay thế hoàn toàn Google Gemini bằng **DeepSeek API (`deepseek-chat` V3 / `deepseek-reasoner` R1)** và/hoặc **xAI Grok API (`grok-3-mini` / `grok-3`)** qua chuẩn OpenAI-Compatible Gateway.

---

## 1. KIỂM KÊ HIỆN TRẠNG & 2 CẢNH BÁO ĐỎ CẦN XỬ LÝ NGAY

### 1.1. Tài nguyên dữ liệu & hạ tầng đã có sẵn trong kho mã nguồn
Dự án đang sở hữu nền tảng dữ liệu thật rất mạnh (nhưng chưa khai thác hết vào thực nghiệm NCKH):
* **Kho CV thực tế:** [Data/Clean_Anonymized_CVs.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Data/Clean_Anonymized_CVs.json) chứa **3.320 hồ sơ CV** song ngữ Việt – Anh (kèm `Data/Raw_PDFs/` gồm 3.320 PDF gốc và bộ vector nén sẵn `Data/CV_Vector_Cache_384d.npy`).
* **Kho JD chuẩn hóa V4:** [Data/normalized/jd_master_325.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Data/normalized/jd_master_325.json) và [Data/normalized/jd_normalized_approved_v4.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Data/normalized/jd_normalized_approved_v4.json) chứa **325 JD duy nhất** từ doanh nghiệp tuyển dụng tại HUTECH (2.291 source spans khớp nguồn, 351 bằng chứng kỹ năng, 0 email/SĐT/URL runtime).
* **Khung thực nghiệm Pilot đã chạy:** Tập Pilot 6 truy vấn × 6 JD = 36 cặp ([tests/ranking_evaluation_dataset.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ranking_evaluation_dataset.json)), báo cáo sơ bộ `SMARTCV-17`, `SMARTCV-18`, `SMARTCV-22`, `SMARTCV-23`.
* **Kiến trúc Backend mở sẵn:** Đã tách interface [Services/IAIService.cs](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Services/IAIService.cs) và [Services/IOllamaService.cs](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Services/IOllamaService.cs) $\rightarrow$ thay thế `GeminiService.cs` sang DeepSeek/Grok không phá vỡ kiến trúc cũ.

### 1.2. Hai cảnh báo đỏ bắt buộc xử lý ở Tuần 1

> [!CAUTION]
> **Cảnh báo Đỏ #1 — Rò rỉ PII tồn dư (Residual PII Leak) trong `Clean_Anonymized_CVs.json`:**  
> Kiểm tra trực tiếp mẫu đầu tiên trong `Data/Clean_Anonymized_CVs.json` cho thấy email, số điện thoại và link phổ biến đã được che (`[EMAIL]`, `[PHONE_NUMBER]`, `[SOCIAL_LINK]`), **nhưng vẫn còn nguyên Họ tên thật của sinh viên, ngày tháng năm sinh, địa chỉ căn hộ cụ thể, tên giảng viên tham chiếu và URL Facebook thiếu `.com` (ví dụ `www.facebook/...`)**.  
> **Yêu cầu bắt buộc:** Tuyệt đối **KHÔNG** gửi bất kỳ bản ghi CV nào lên **DeepSeek API / Grok API** hay công bố trong phụ lục trước khi chạy qua bộ **PII Sanitizer v2** (che Họ tên, Ngày sinh, Địa chỉ, URL dị dạng) và kiểm định tỷ lệ rò rỉ về $0\%$.

> [!WARNING]
> **Cảnh báo Đỏ #2 — Sai mã trích dẫn khoa học trong `THUYẾT MINH ĐỀ TÀI.docx`:**  
> Tài liệu tham khảo `[3]` trong `THUYẾT MINH ĐỀ TÀI.docx` ghi *Qwen2.5 Technical Report* với mã `arXiv:2409.12191`. Qua kiểm chứng trực tiếp, **`arXiv:2409.12191` là bài báo *Qwen2-VL*** (mô hình thị giác–ngôn ngữ), còn mã chính xác của *Qwen2.5 Technical Report* là **`arXiv:2412.15115`**. Ngoài ra, cần rà soát thay thế toàn bộ các DOI chưa kiểm chứng trong Thuyết minh bằng danh mục tài liệu đã xác thực 100% ở Mục 2 bên dưới để tránh rủi ro khi hội đồng kiểm tra nguồn trích dẫn.

---

## 2. TỔNG QUAN NGUỒN NCKH UY TÍN ĐÃ XÁC THỰC (VERIFIED LITERATURE MAP)

Toàn bộ **17 công trình nghiên cứu** dưới đây đã được kiểm chứng thực tế tên bài báo, tác giả, hội nghị/tạp chí và mã định danh (arXiv / ACL Anthology / Venue), phân theo 5 trụ cột để trực tiếp trích dẫn vào Chương Tổng quan & Đối chứng phương pháp:

### Trụ cột A: Biểu diễn ngữ nghĩa, Retrieval & Hybrid Fusion (Module 1)
| STT | Công trình & Tác giả | Venue / Mã định danh | Đóng góp chính | Cách SmartCV kế thừa / đối chứng |
| :---: | :--- | :--- | :--- | :--- |
| **[1]** | **Robertson & Zaragoza (2009)** — *The Probabilistic Relevance Framework: BM25 and Beyond* | *Foundations and Trends in Information Retrieval*, 3(4), 333–389 | Chuẩn vàng tìm kiếm từ khóa thưa (lexical sparse retrieval) chuẩn hóa độ dài tài liệu | Làm **Baseline chuẩn IR (BM25)** thay vì chỉ so với keyword overlap tự viết |
| **[2]** | **Cormack, Clarke & Buettcher (2009)** — *Reciprocal Rank Fusion Outperforms Condorcet and Individual Rank Learning Methods* | *ACM SIGIR 2009* | Hợp nhất nhiều danh sách xếp hạng không cần chuẩn hóa thang điểm: $\sum \frac{1}{k + r_m(d)}$ | Làm **Baseline lai chuẩn học thuật (RRF: BM25 + MiniLM)** đối chứng với trọng số Hybrid của SmartCV |
| **[3]** | **Reimers & Gurevych (2019)** — *Sentence-BERT: Sentence Embeddings using Siamese BERT-Networks* | *EMNLP-IJCNLP 2019* (`arXiv:1908.10084`) | Kiến trúc Bi-Encoder Siamese giảm độ phức tạp so khớp từ $O(N^2)$ xuống $O(N)$ | Nền tảng lý thuyết trực tiếp của Module Lọc CV và Vector Caching |
| **[4]** | **Reimers & Gurevych (2020)** — *Making Monolingual Sentence Embeddings Multilingual using Knowledge Distillation* | *EMNLP 2020* (`arXiv:2004.09813`) | Chưng cất tri thức đa ngữ cho mô hình gọn nhẹ như `paraphrase-multilingual-MiniLM-L12-v2` | Căn cứ chọn `MiniLM-L12-v2` cho CV–JD song ngữ Việt–Anh trên CPU |
| **[5]** | **Chen et al. (2024)** — *BGE M3-Embedding: Multi-Lingual, Multi-Functionality, Multi-Granularity Text Embeddings Through Self-Knowledge Distillation* | *BAAI / arXiv* (`arXiv:2402.03216`) | Hợp nhất Dense + Sparse + Multi-vector, hỗ trợ >100 ngôn ngữ, cửa sổ 8.192 token | Dùng làm **Strong Dense Baseline** đối chứng đánh đổi tốc độ/chất lượng với `MiniLM-L12-v2` |
| **[6]** | **Wang et al. (2024)** — *Multilingual E5 Text Embeddings: A Technical Report* | *Microsoft / arXiv* (`arXiv:2402.05672`) | Chuỗi `multilingual-e5-{small, base, large}` huấn luyện tương phản trên 1 tỷ cặp đa ngữ | Làm đối chứng embedding nhẹ (`multilingual-e5-small`, 384-dim) công bằng kích thước với MiniLM |

### Trụ cột B: Bài toán So khớp Hồ sơ – Việc làm (Person–Job Fit / Resume–JD Matching)
| STT | Công trình & Tác giả | Venue / Mã định danh | Đóng góp chính | Cách SmartCV kế thừa / đối chứng |
| :---: | :--- | :--- | :--- | :--- |
| **[7]** | **Yu, Zhang & Yu (2024)** — *ConFit: Improving Resume-Job Matching using Data Augmentation and Contrastive Learning* | *arXiv* (`arXiv:2401.16349`) | Khắc phục thưa nhãn trong CV–JD matching bằng paraphrase augmentation + contrastive learning | Cơ sở phương pháp thiết kế tập đối chứng & phân tích bài toán data sparsity |
| **[8]** | **Yu et al. (2025)** — *ConFit v2: Improving Resume-Job Matching using Hypothetical Resume Embedding and Runner-Up Hard-Negative Mining* | *Findings of ACL 2025* (`arXiv:2502.12361`) | Sinh CV giả định từ JD và khai thác **Runner-Up Hard Negatives** (mẫu khó gần trúng nhưng lệch kỹ năng cốt lõi) | Áp dụng kỹ thuật **Pooling + Hard-Negative Sampling** khi xây dựng tập đánh giá 50 truy vấn từ 325 JD |
| **[9]** | **Yu et al. (2026)** — *ConFit v3: Improving Resume-Job Matching with LLM-based Re-Ranking* | *arXiv* (`arXiv:2605.09760`) | Chuyển sang kiến trúc 2 tầng: Bi-Encoder lọc nhanh + LLM Re-Ranker tầng 2 | Củng cố luận điểm **kiến trúc đa mô hình 2 tầng** (Bi-Encoder lọc thô $\rightarrow$ Local LLM đánh giá sâu) |

### Trụ cột C: Local Open-Weight LLMs, PEFT/QLoRA & Cloud SOTA Baselines (Module 2)
| STT | Công trình & Tác giả | Venue / Mã định danh | Đóng góp chính | Cách SmartCV kế thừa / đối chứng |
| :---: | :--- | :--- | :--- | :--- |
| **[10]** | **Hu et al. (2022)** — *LoRA: Low-Rank Adaptation of Large Language Models* | *ICLR 2022* (`arXiv:2106.09685`) | Tinh chỉnh ma trận hạng thấp giữ nguyên trọng số gốc | Cơ sở toán học cho Adapter fine-tuning |
| **[11]** | **Dettmers et al. (2023)** — *QLoRA: Efficient Finetuning of Quantized LLMs* | *NeurIPS 2023* (`arXiv:2305.14314`) | Lượng tử hóa 4-bit NF4 + Double Quantization + Paged Optimizers | Dùng trực tiếp để fine-tune **`Qwen2.5-3B/7B-QLoRA-SmartCV`** trên GPU T4 miễn phí |
| **[12]** | **Qwen Team (2024/2025)** — *Qwen2.5 Technical Report* | *Alibaba / arXiv* (`arXiv:2412.15115`) | Mô hình nguồn mở đa ngữ mạnh tiếng Việt & JSON structured output | Mô hình nền cục bộ (`qwen2.5:3b` / `qwen2.5:7b`) qua Ollama GGUF `Q4_K_M` |
| **[13]** | **DeepSeek-AI (2024)** — *DeepSeek-V3 Technical Report* | *arXiv* (`arXiv:2412.19437`) | Kiến trúc MoE 671B (37B kích hoạt), MLA, chi phí API cực thấp | Làm **Cloud SOTA Baseline** đối chứng trực tiếp với Local Qwen2.5 |
| **[14]** | **DeepSeek-AI (2025)** — *DeepSeek-R1: Incentivizing Reasoning Capability in LLMs via Reinforcement Learning* | *arXiv* (`arXiv:2501.12948`) | Suy luận chuỗi tư duy (RL reasoning) vượt trội | Tùy chọn đối chứng suy luận ATS sâu & làm Cross-Family Judge |

### Trụ cột D: Đánh giá Structured Output, LLM-as-a-Judge & Phỏng vấn Ảo (Module 2 & 3)
| STT | Công trình & Tác giả | Venue / Mã định danh | Đóng góp chính | Cách SmartCV kế thừa / đối chứng |
| :---: | :--- | :--- | :--- | :--- |
| **[15]** | **Zheng et al. (2023)** — *Judging LLM-as-a-Judge with MT-Bench and Chatbot Arena* | *NeurIPS 2023* (`arXiv:2306.05685`) | Chuẩn hóa phương pháp LLM-as-a-Judge, chỉ rõ Position Bias, Verbosity Bias & Self-Enhancement Bias | Áp dụng nguyên tắc **Cross-Family Judging** (chấm Local Qwen bằng DeepSeek/Grok + Human Audit 30%) |
| **[16]** | **Geng et al. (2025)** — *JSONSchemaBench: A Rigorous Benchmark of Structured Outputs for Language Models* | *ICML 2025 / arXiv* (`arXiv:2501.10868`) | Đánh giá độ tuân thủ JSON Schema, hiệu năng và chất lượng ngữ nghĩa của Constrained Decoding | Chuẩn hóa metric **JSON Schema Compliance (%)** & thử nghiệm Ollama Grammar/JSON Schema mode |
| **[17]** | **Kim et al. (2025)** — *LLM-as-an-Interviewer: Beyond Static Testing Through Dynamic LLM Evaluation* | *Findings of ACL 2025* (`arXiv:2412.10424`) | Khung phỏng vấn đa lượt động, đặt câu hỏi đào sâu (probing) và xuất Interview Report | Khung thiết kế thí nghiệm đánh giá Module 3 (STAR Mock Interviewer) |
| **[18]** | **Ansari et al. (2025)** — *Evaluating Speech-to-Text × LLM × Text-to-Speech Combinations for AI Interview Systems* | *Stanford / USC / arXiv* (`arXiv:2507.16835`) | Đánh giá chuỗi **STT × LLM × TTS** trên >300.000 phiên phỏng vấn thật; chỉ ra độ trễ tương tác quyết định trải nghiệm | Tham chiếu thiết kế benchmark chuỗi Voice (`faster-whisper` × LLM × TTS) |
| **[19]** | **Context Over Compute (2026)** — *Human-in-the-Loop Outperforms Iterative Chain-of-Thought Prompting in Interview Answer Quality* | *arXiv* (`arXiv:2603.09995`) | So sánh đánh giá câu trả lời hành vi STAR bằng CoT tự động vs Human-in-the-Loop | Cơ sở khoa học cho nguyên tắc **Human-in-the-Loop** chống ảo giác khi gợi ý STAR của SmartCV |
| **[20]** | **Cohen (1968)** — *Weighted kappa: Nominal scale agreement provision for scaled disagreement* | *Psychological Bulletin*, 70(4), 213–220 | Đo đồng thuận gán nhãn trên thang thứ bậc (0–1–2) có loại trừ đồng thuận ngẫu nhiên | Thay Raw Agreement bằng **Quadratic Weighted Kappa ($\kappa_w$)** cho mọi tập gán nhãn |

---

## 3. KIẾN TRÚC TÍCH HỢP DEEPSEEK / GROK API (THAY THẾ GEMINI)

### 3.1. Phân tích lựa chọn giữa DeepSeek API và xAI Grok API

| Tiêu chí | DeepSeek API (`api.deepseek.com`) | xAI Grok API (`api.x.ai`) | Khuyến nghị cho SmartCV |
| :--- | :--- | :--- | :--- |
| **Chuẩn giao thức** | 100% OpenAI-Compatible (`/v1/chat/completions`) | 100% OpenAI-Compatible (`/v1/chat/completions`) | Viết **1 lớp duy nhất `OpenAiCompatibleAiService`** hỗ trợ cả hai chỉ bằng đổi `BaseUrl` & `Model` |
| **Model tiêu biểu** | `deepseek-chat` (V3), `deepseek-reasoner` (R1) | `grok-3-mini`, `grok-3` | Dùng **`deepseek-chat` (V3)** cho ATS/Interview tiếng Việt & benchmark giá rẻ; thêm **`grok-3-mini`** làm đối chứng thứ 2 nếu có key |
| **Structured JSON** | Hỗ trợ `response_format: { "type": "json_object" }` | Hỗ trợ `response_format: { "type": "json_schema" / "json_object" }` | Kiểm thử trực tiếp tỷ lệ JSON hợp lệ ở Thực nghiệm 2 |
| **Chi phí thực nghiệm NCKH** | Rất rẻ (~$0.27–$1.10 / 1M tokens, có context caching) — chạy toàn bộ benchmark tốn < $2 | Trung bình (thường có credit miễn phí ban đầu) | Dùng **DeepSeek-V3** làm Cloud SOTA chính; nếu có sẵn credit Grok thì chạy đối chứng song song 2 Cloud API (càng tăng uy tín paper!) |
| **Lưu ý Embedding** | DeepSeek API **không cung cấp** endpoint `/v1/embeddings` | xAI API chủ yếu chat/reasoning | SmartCV **đã tự chủ 100% Embedding cục bộ** qua `AiMatchService` (`MiniLM-L12-v2` / `BGE-M3` tại `/api/embed-cv`) $\rightarrow$ `GenerateEmbeddingAsync` trong `IAIService` trỏ trực tiếp về FastAPI local! |

### 3.2. Thiết kế kỹ thuật thay thế `GeminiService.cs`
1. **Tạo `Services/OpenAiCompatibleAiService.cs`** thực thi `IAIService`:
   * Đọc cấu hình từ `appsettings.json` + **User Secrets / biến môi trường** (tuyệt đối không commit API Key vào Git):
     ```json
     "CloudAi": {
       "Provider": "DeepSeek",
       "BaseUrl": "https://api.deepseek.com/v1",
       "Model": "deepseek-chat",
       "FallbackProvider": "Grok",
       "FallbackBaseUrl": "https://api.x.ai/v1",
       "FallbackModel": "grok-3-mini",
       "EnforcePiiRedactionBeforeCloud": true
     }
     ```
   * **Cổng kiểm soát riêng tư bắt buộc (PII Privacy Gate):** Trước khi gửi bất kỳ prompt chứa CV nào ra `DeepSeek`/`Grok`, bắt buộc đi qua hàm `AnonymizeText` (gọi `AiMatchService/pii_extractor.py` v2) để xóa toàn bộ Họ tên, Email, SĐT, Ngày sinh, Địa chỉ; đồng thời ghi cờ `pii_sanitized = true` vào telemetry log (không log nội dung CV).
   * `GenerateEmbeddingAsync` / `GenerateEmbeddingsAsync` gọi sang FastAPI cục bộ (`http://127.0.0.1:8000/api/embed-cv`) thay vì gọi cloud.
2. **Giữ nguyên `OllamaService.cs` làm tuyến suy luận cục bộ chính** cho chế độ Local-First, và dùng `OpenAiCompatibleAiService` cho 2 vai trò: (a) Cloud Pro Fallback trong ứng dụng, (b) Cloud SOTA Baseline trong thực nghiệm NCKH.

---

## 4. THIẾT KẾ 4 TRỤ CỘT THỰC NGHIỆM NCKH (ĐẠT CHUẨN BÀI BÁO HỘI NGHỊ)

### TRỤ CỘT 1 (RQ1): Xếp hạng CV–JD quy mô lớn, BM25/RRF & Ablation Study
* **Mục tiêu khoa học:** Khắc phục triệt để hạn chế cỡ mẫu nhỏ ($N=6, p > 0.05$) để đạt **ý nghĩa thống kê chặt chẽ ($p < 0.05$)** trên dữ liệu thật của sinh viên & doanh nghiệp Việt Nam.
* **Thiết kế tập dữ liệu `SmartCV-Rank-v2.0`:**
  * Rút mẫu phân tầng **50 CV thật** từ `Data/Clean_Anonymized_CVs.json` (đã qua **PII Sanitizer v2**) trải đều **8–10 nhóm nghề CNTT**: Backend (.NET/Java/Node.js), Frontend (Vue/React), Fullstack, Mobile (Flutter/Android), AI/Data Science, DevOps/Cloud, QA/Testing, Network/Security, BA/PM.
  * Với mỗi CV, thay vì chọn JD ngẫu nhiên (dễ quá, điểm ai cũng cao), áp dụng kỹ thuật **Multi-Retriever Pooling + Hard-Negative Mining** (kế thừa *ConFit v2* [8]): lấy Top-5 từ `BM25`, Top-5 từ `MiniLM-L12-v2`, Top-5 từ `BGE-M3` (trên kho **325 JD V4**), hợp nhất và chọn **12 candidate JDs / truy vấn** (gồm dương tính thật, bán liên quan/lệch cấp bậc, và hard negative cùng ngành IT nhưng khác stack) $\rightarrow$ **Tổng 600 cặp $(CV, JD)$**.
  * **Gán nhãn chuẩn hóa:** 2 thành viên chấm độc lập 100% (600 cặp, Blind Evaluation theo thang `0–1–2`), thành viên thứ 3 phân xử (Adjudicator) các ca bất đồng. Đo **Quadratic Weighted Kappa ($\kappa_w$, mục tiêu $\ge 0.75$)** + Raw Agreement, khóa dataset bằng mã **SHA-256**.
* **Cải tiến thuật toán `Semantic Hybrid v2.1` (giải quyết lỗi biên `Q-01`):**
  * Nâng cấp [AiMatchService/candidate_job_matcher.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/candidate_job_matcher.py) và [tech_keywords.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/tech_keywords.json): thay substring matching đơn giản bằng **Longest-Match N-gram Tokenization** (ví dụ nhận diện `"REST API"` là 1 thực thể duy nhất thay vì tách thành `"REST"` + `"API"`, tránh trùng kỹ năng con như `"SQL"` trong `"SQL Server"`), bổ sung phạt chéo vai trò mạnh hơn khi kỹ năng khớp chỉ là kỹ năng phụ trợ.
* **Ma trận đối chứng 8 phương pháp (đều chạy trên cùng 600 cặp):**
  1. `Exact Keyword` (BL1)
  2. `Synonym Keyword` (BL2)
  3. **`BM25`** (`rank-bm25`, BL3 — chuẩn IR quốc tế [1])
  4. `Pure Dense — MiniLM-L12-v2` (BL4, 384-dim)
  5. `Pure Dense — multilingual-e5-small` hoặc `BGE-M3` (BL5 — đối chứng Bi-Encoder hiện đại [5, 6])
  6. **`RRF (BM25 + MiniLM)`** (BL6 — chuẩn Fusion học thuật [2])
  7. `SmartCV Semantic Hybrid v2.0` (phiên bản trước sửa lỗi tokenizer)
  8. **`SmartCV Semantic Hybrid v2.1`** (đề xuất hoàn chỉnh)
* **Ablation Study (chứng minh đóng góp từng thành phần của `v2.1`):**
  * Full `v2.1` vs `w/o Knockout Rules` vs `w/o Project Evidence` vs `w/o Role Alignment` vs `w/o Longest-Match Tokenizer`.
* **Chỉ số & Kiểm định thống kê:** `MRR`, `NDCG@3`, `NDCG@5`, `NDCG@10`, `MAP`, `P@3`, `R@5`; kiểm định **Paired $t$-test**, **Wilcoxon Signed-Rank Test** (phi tham số, không phụ thuộc giả định chuẩn), kèm **Bootstrap 95% Confidence Interval** (1.000 lần lấy mẫu lại).

---

### TRỤ CỘT 2 (RQ2): Đánh giá ATS JSON, Grounding, QLoRA Fine-tuning & Đối chứng DeepSeek/Grok
* **Mục tiêu khoa học:** Hiện thực hóa đúng cam kết **Module 2 (Fine-tuned Local LLM ATS Evaluator)** trong Thuyết minh và chứng minh giá trị kinh tế – riêng tư – độ chính xác so với Cloud SOTA (`DeepSeek-V3` / `Grok`).
* **Thiết kế dữ liệu ATS Evaluation & Fine-tuning:**
  * **Tập kiểm thử vàng (`SmartCV-ATS-Test`, 60 cặp CV–JD, tách biệt hoàn toàn không trùng tập train):** Chọn 60 cặp đa dạng từ kho 3.320 CV × 325 JD. 2 người đánh giá chấm điểm ATS (0–100) theo Rubric cố định 4 tiêu chí (*Hard Skills thực chiến 40%*, *Kinh nghiệm/Dự án 30%*, *Phù hợp vai trò/cấp bậc 20%*, *Trình bày/Bằng chứng 10%*) + liệt kê danh sách kỹ năng thật có trong CV và kỹ năng thiếu. Đo **Pearson $r$ / ICC giữa 2 người chấm** để xác lập trần tham chiếu (Human Ceiling).
  * **Tập huấn luyện QLoRA (`SmartCV-ATS-Train`, 350–450 mẫu, tách rời hoàn toàn tập Test theo `cv_id` để chống Data Leakage!):**
    * Dùng `DeepSeek-V3` (qua API trên CV đã ẩn danh PII v2) làm **Teacher Distillation** sinh bản nháp phân tích ATS chuẩn JSON Schema + trích dẫn nguyên văn bằng chứng (`evidence_quote` phải là substring có thật trong CV!).
    * **Lọc tự động nghiêm ngặt (Automated Grounding Filter):** Viết script Python kiểm tra từng mẫu sinh ra: loại bỏ 100% mẫu sai JSON Schema, loại bỏ mẫu có `evidence_quote` không tồn tại trong CV gốc, loại bỏ mẫu bịa kỹ năng/số liệu, và kiểm duyệt thủ công 20% mẫu ngẫu nhiên.
* **Huấn luyện QLoRA 4-bit (chi phí 0 đồng trên Google Colab / Kaggle GPU T4 16GB VRAM):**
  * Thư viện: **Unsloth** hoặc **HuggingFace PEFT + bitsandbytes + TRL (`SFTTrainer`)**.
  * Mô hình gốc: **`Qwen/Qwen2.5-3B-Instruct`** (ưu tiên chạy mượt CPU 8–16GB RAM sau khi xuất GGUF) và tùy chọn **`Qwen/Qwen2.5-7B-Instruct`** nếu máy demo đủ 16GB RAM / có GPU.
  * Cấu hình QLoRA chuẩn [11]: `quantization = NF4 (4-bit double quant)`, `LoRA rank r = 16`, `alpha = 32`, `target_modules = q/k/v/o/gate/up/down_proj`, `epochs = 3`, `lr = 2e-4`, lưu toàn bộ training loss curve và hyperparameters.
  * Hợp nhất adapter & lượng tử hóa sang **GGUF `Q4_K_M`** bằng `llama.cpp` $\rightarrow$ nạp vào Ollama cục bộ (`ollama create smartcv-ats-3b -f Modelfile`).
* **Ma trận đối chứng 5 cấu hình trên 60 cặp Test:**
  1. `Rule-based ATS Scorer` (`ats_scorer.py` không dùng LLM)
  2. `Qwen2.5-3B Base` (Zero-shot Ollama Local)
  3. `Qwen2.5-3B Base + Structured JSON Schema & Post-Guardrails` (Ollama Local)
  4. **`Qwen2.5-3B-QLoRA-SmartCV`** (Fine-tuned Local, chạy Ollama cục bộ)
  5. **`DeepSeek-V3` / `Grok-3-mini`** (Cloud SOTA Baseline)
* **5 Chỉ số đánh giá bắt buộc:**
  1. **JSON Schema Compliance (%)** — theo chuẩn *JSONSchemaBench* [16] (valid JSON + đúng kiểu dữ liệu + đủ khóa bắt buộc + không thừa/lệch miền điểm 0–100).
  2. **Alignment với chuyên gia:** **Pearson $r$**, **Spearman $\rho$**, và **MAE** (Mean Absolute Error) trên thang 0–100.
  3. **Hallucination / Ungrounded Claim Rate (%)** — đo tự động tỷ lệ kỹ năng hoặc trích dẫn `evidence_quote` mà mô hình tự bịa không khớp văn bản CV gốc + xác minh thủ công.
  4. **Latency (P50/P95) & Chi phí ước tính cho 10.000 CV (USD)**.
  5. **Mức độ bảo toàn riêng tư (Zero-Data-Egress Local vs Cloud PII Sanitized)**.

---

### TRỤ CỘT 3 (RQ3): Thực nghiệm Tác tử Phỏng vấn Ảo STAR & Chuỗi Voice AI
* **Mục tiêu khoa học:** Đánh giá định lượng **Module 3 (Conversational Mock Interviewer)** theo chuẩn *LLM-as-an-Interviewer* [17], *Ansari et al.* [18] và *Context Over Compute* [19].
* **Thiết kế thí nghiệm:**
  * Xây dựng bộ **30 kịch bản phỏng vấn đa lượt** (6 nhóm vị trí IT × 5 hồ sơ/mức độ ứng viên: *Trả lời chung chung thiếu số liệu*, *Thiếu thành phần Action/Result*, *Lạc đề*, *Trả lời chuẩn STAR*, *Cố tình nói sai kỹ thuật*). Mỗi phiên gồm **4–5 lượt hỏi–đáp** (tổng 120–150 lượt hội thoại).
  * So sánh 3 cấu hình phỏng vấn:
    1. `Qwen2.5-3B Base` (Prompt đơn giản)
    2. `SmartCV STAR State-Machine + Qwen2.5-3B (hoặc QLoRA)` (Local)
    3. `SmartCV STAR State-Machine + DeepSeek-V3 / Grok` (Cloud SOTA)
* **Thang đánh giá Rubric 1–5 (4 tiêu chí):**
  1. **STAR Probing Effectiveness:** Có phát hiện đúng thành phần thiếu (S/T/A/R) và đặt câu hỏi đào sâu trúng trọng tâm không?
  2. **Context Retention:** Có bám sát nội dung CV, JD và câu trả lời ở lượt trước mà không hỏi lặp không?
  3. **Feedback Actionability & Grounding:** Phản hồi cuối phiên có sát câu trả lời thực tế của ứng viên, không bịa chi tiết không?
  4. **Vietnamese Naturalness & Conciseness:** Tự nhiên, súc tích, không lan man.
* **Cơ chế chấm công bằng (chống Bias theo Zheng et al. [15]):**
  * Dùng **Cross-Family LLM-as-a-Judge** (nếu chấm `Qwen` và `DeepSeek` thì dùng **`Grok`** làm giám khảo; hoặc dùng `DeepSeek-R1` chấm blind với thứ tự ngẫu nhiên) kết hợp **2 thành viên người thật chấm mù 10/30 phiên (33%)** để báo cáo hệ số tương quan giữa người và LLM Judge ($\kappa_w$ / Spearman $\rho$).
* **Benchmark chuỗi Voice (`STT × LLM × TTS` theo [18]):**
  * Đo trên **15 đoạn ghi âm tiếng Việt thực tế** (3 độ dài: 10s, 25s, 45s — đọc câu trả lời phỏng vấn có thuật ngữ IT tiếng Anh xen lẫn tiếng Việt như *"ASP.NET Core, Docker, Redis, RESTful API"*).
  * Chỉ số: **WER / CER** (tỷ lệ lỗi từ/ký tự của `faster-whisper` `tiny` vs `base` vs `small`), **RTF (Real-Time Factor = Thời gian xử lý / Độ dài audio)**, và **TTFT (Time-To-First-Token)** khi bật streaming Ollama vs DeepSeek/Grok (ghi rõ `edge-tts` cần mạng và phân tách thời gian từng chặng).

---

### TRỤ CỘT 4 (RQ4): Kiểm toán PII Sanitizer v2 & Benchmark HTTP End-to-End
* **Kiểm toán quyền riêng tư (`PII Redaction Audit`):**
  * Lấy ngẫu nhiên **100 CV** từ `Data/Clean_Anonymized_CVs.json`, gán nhãn thủ công toàn bộ thực thể PII (Họ tên, SĐT, Email, Ngày sinh, Địa chỉ nhà, Link cá nhân/Facebook/GitHub).
  * So sánh **PII Sanitizer v1** (`pii_extractor.py` hiện tại) vs **PII Sanitizer v2** (bổ sung nhận diện Họ tên tiêu đề CV, Ngày sinh, Địa chỉ hành chính VN, URL dị dạng không có `.com`, chuẩn hóa khoảng trắng PDF).
  * Báo cáo **Precision, Recall, F1 theo từng loại PII** và **Overall Leak Rate (%)** trước và sau nâng cấp.
* **Benchmark Hệ thống End-to-End (khắc phục giới hạn in-process của `SMARTCV-18`):**
  * Chạy FastAPI thật (`uvicorn`) + Ollama thật, đo qua **HTTP REST** (bằng Python `httpx` async / Locust) với **Cold Cache (JD mới 100%) vs Warm Cache (LRU Hit)** cho $N \in \{1, 5, 10, 20\}$ người dùng đồng thời.
  * Đo riêng biệt **RSS RAM của tiến trình FastAPI**, **RSS RAM của tiến trình Ollama (`ollama_llama_server`)**, và **CPU Utilization (%) thực tế** (thu thập bằng `psutil.cpu_percent(percpu=False)`).

---

## 5. LỘ TRÌNH THỰC THI CHI TIẾT 8 TUẦN (24/11/2026 – 18/01/2027)

*Phân công nhân sự bám sát Thuyết minh:*
* **Khoa (Chủ nhiệm):** Kiến trúc tổng thể, QLoRA Fine-tuning, tích hợp DeepSeek/Grok, kiểm định thống kê & chủ biên bản thảo bài báo.
* **Hiệp:** PII Sanitizer v2, xây dựng tập `SmartCV-Rank-v2.0` (50 queries / 600 pairs), đối chứng BM25/RRF/BGE-M3 & Ablation Study.
* **Nam:** Tập dữ liệu ATS Evaluation (`SmartCV-ATS-Test` 60 cặp + lọc `SmartCV-ATS-Train`), đánh giá Grounding & JSONSchemaBench.
* **Huy:** Kịch bản 30 phiên phỏng vấn STAR, thu âm 15 mẫu Voice benchmark (`faster-whisper` WER/RTF), End-to-End HTTP Load Test & biểu đồ.

| Tuần | Mốc thời gian | Trọng tâm & Đầu việc chi tiết | Sản phẩm / File đầu ra bắt buộc | Cổng nghiệm thu (Gate) |
| :---: | :---: | :--- | :--- | :--- |
| **Tuần 1** | 24/11 – 30/11 | **Nền móng API & Xử lý 2 Cảnh báo Đỏ**<br>• Xây `OpenAiCompatibleAiService.cs` (DeepSeek V3 / Grok) + PII Privacy Gate thay Gemini.<br>• Nâng cấp `AiMatchService/pii_extractor.py` lên **PII Sanitizer v2** (che Họ tên, Ngày sinh, Địa chỉ, URL dị dạng).<br>• Kiểm toán PII trên 100 CV mẫu từ `Clean_Anonymized_CVs.json` (v1 vs v2).<br>• Sửa lỗi trích dẫn `arXiv:2412.15115` và chuẩn hóa danh mục 20 nguồn tham khảo thật. | • `Services/OpenAiCompatibleAiService.cs`<br>• `AiMatchService/pii_extractor.py` (v2)<br>• `tests/evaluate_pii_sanitizer.py`<br>• `Data/nckh/Clean_CVs_PII_v2.json` | PII Leak Rate giảm từ mức v1 xuống **< 2%** (0% Email/SĐT/Link); DeepSeek/Grok API gọi thành công qua `IAIService`, build `.NET` 0 lỗi. |
| **Tuần 2** | 01/12 – 07/12 | **Xây dựng Dataset `SmartCV-Rank-v2.0` (600 cặp) & Cải tiến Matcher `v2.1`**<br>• Rút phân tầng 50 CV thật (8–10 nhóm nghề) từ `Clean_CVs_PII_v2.json`.<br>• Chạy script Multi-Retriever Pooling (`BM25` + `MiniLM` + `BGE-M3`) trên 325 JD V4 chọn 12 JD/CV (gồm Hard Negatives) $\rightarrow$ 600 cặp.<br>• 2 người gán nhãn độc lập thang 0–2, người thứ 3 phân xử; tính **Quadratic Weighted Kappa ($\kappa_w$)**.<br>• Nâng cấp `candidate_job_matcher.py` lên **`v2.1`** (Longest-Match N-gram tokenizer sửa lỗi `REST API`). | • `tests/build_ranking_pool_v2.py`<br>• `Data/nckh/ranking_dataset_v2_600.json` (+ SHA-256)<br>• `Data/nckh/ranking_v2_audit_log.json`<br>• `AiMatchService/candidate_job_matcher.py` (`v2.1`) | Hoàn tất 600 cặp có nhãn khóa cứng; **$\kappa_w \ge 0.75$**; bộ unit test xác nhận hết lỗi tách cụm `REST API`. |
| **Tuần 3** | 08/12 – 14/12 | **Thực nghiệm toàn diện Module 1 (RQ1) & Kiểm định thống kê**<br>• Viết `tests/evaluate_ranking_v2.py` chạy đủ **8 phương pháp** (Exact, Synonym, **BM25**, MiniLM, **E5/BGE-M3**, **RRF**, Hybrid v2.0, **Hybrid v2.1**) trên 50 truy vấn (600 cặp).<br>• Chạy **Ablation Study** (5 cấu hình tắt từng thành phần).<br>• Tính **Paired $t$-test**, **Wilcoxon signed-rank** và **Bootstrap 95% CI**. | • `tests/evaluate_ranking_v2.py`<br>• `tests/results_rq1_ranking_v2.json`<br>• `tests/results_rq1_ablation.json`<br>• Biểu đồ RQ1 (Bar + Boxplot/CI + Ablation) | Có kết quả chính xác trên $N=50$ queries; xác minh ý nghĩa thống kê ($p < 0.05$) hoặc phân tích trung thực mọi chênh lệch. |
| **Tuần 4** | 15/12 – 21/12 | **Xây dựng Dataset ATS (`Train` 400 + `Test` 60) & Grounding Checker**<br>• Chọn 60 cặp CV–JD làm `SmartCV-ATS-Test` (tách biệt `cv_id` với tập train); 2 người chấm điểm 0–100 theo Rubric 4 tiêu chí + kỹ năng thật/thiếu.<br>• Dùng DeepSeek-V3 (trên CV đã mask PII v2) + bộ lọc Grounding tự động tạo **350–450 mẫu `SmartCV-ATS-Train`** định dạng Instruction/JSON.<br>• Viết `tests/ats_grounding_validator.py` kiểm tra JSON Schema + tỷ lệ trích dẫn/kỹ năng bịa. | • `Data/nckh/ats_test_60_gold.json`<br>• `Data/nckh/ats_train_400_verified.jsonl`<br>• `tests/ats_grounding_validator.py` | 100% mẫu train vượt qua JSON Schema & Evidence Substring Check; tương quan giữa 2 người chấm tập Test đạt $r \ge 0.80$. |
| **Tuần 5** | 22/12 – 28/12 | **Huấn luyện QLoRA Local LLM & Thực nghiệm Module 2 (RQ2)**<br>• Train **QLoRA 4-bit** trên `Qwen2.5-3B-Instruct` (Colab/Kaggle T4 miễn phí, Unsloth/PEFT), lưu log Loss Curve & cấu hình tái lập.<br>• Merge & lượng tử hóa GGUF `Q4_K_M`, nạp vào Ollama cục bộ (`smartcv-ats-3b`).<br>• Chạy thực nghiệm đối chứng **5 cấu hình** (Rule-based, Qwen-3B Base, Qwen-3B + Schema, **Qwen-3B-QLoRA**, **DeepSeek-V3 / Grok**) trên 60 cặp Test. | • `notebooks/train_qwen25_ats_qlora.ipynb`<br>• `Modelfile.smartcv-ats-3b`<br>• `tests/evaluate_ats_rq2.py`<br>• `tests/results_rq2_ats.json` | Đủ 5 chỉ số cho cả 5 cấu hình: JSON Schema %, Pearson $r$, Spearman $\rho$, MAE, Hallucination %, Latency & Cost/10k CV. |
| **Tuần 6** | 29/12 – 04/01 | **Thực nghiệm Module 3 (STAR Interview + Voice) & End-to-End Benchmark (RQ3 & RQ4)**<br>• Chạy **30 phiên phỏng vấn đa lượt** qua 3 cấu hình (`Qwen-3B Base`, `SmartCV STAR Local`, `SmartCV STAR DeepSeek/Grok`).<br>• Chấm Rubric 1–5 (Cross-Family Judge + 10 phiên chấm mù bởi 2 người thật).<br>• Đo **Voice Pipeline** (15 mẫu audio 10s/25s/45s: `faster-whisper` WER/CER + RTF + TTFT streaming).<br>• Chạy **HTTP End-to-End Load Test** (FastAPI + Ollama, Cold vs Warm cache, đo RAM riêng từng tiến trình + CPU%). | • `tests/evaluate_interview_rq3.py`<br>• `tests/benchmark_voice_pipeline.py`<br>• `tests/benchmark_http_e2e_rq4.py`<br>• `tests/results_rq3_interview.json`<br>• `tests/results_rq4_e2e.json` | Đủ số liệu định lượng cho cả 3 module (Lọc CV, ATS, Phỏng vấn STAR) + đồ thị Latency/RAM/CPU End-to-End. |
| **Tuần 7** | 05/01 – 11/01 | **Sinh bộ Biểu đồ Chuẩn Xuất bản & Viết Bản thảo Hoàn chỉnh**<br>• Cập nhật script sinh tự động **8–10 biểu đồ độ phân giải cao (300 DPI)** từ toàn bộ raw JSON (RQ1–RQ4 + Loss Curve QLoRA).<br>• Biên soạn **Báo cáo tổng kết NCKH đầy đủ** (5 Chương chuẩn trường) + **Bản thảo Bài báo khoa học (IMRaD, 6–8 trang)** chuẩn IEEE/FAIR/RIVF.<br>• Chốt ma trận truy xuất (SHA-256 + lệnh tái lập từng bảng). | • `docs/nckh_final/BAO_CAO_TONG_KET_NCKH.md`<br>• `docs/nckh_final/PAPER_DRAFT_SMARTCV_IMRAD.md`<br>• `docs/nckh_charts_v2/*.png` (8–10 hình) | 100% bảng/hình truy xuất được về raw JSON; không còn số liệu placeholder hay trích dẫn sai. |
| **Tuần 8** | 12/01 – 18/01 | **Phản biện chéo nội bộ, Chỉnh sửa & Đóng gói Nộp Bản thảo**<br>• Kiểm tra chéo toàn bộ trích dẫn (20 bài báo), công thức toán, đơn vị đo và chính tả học thuật.<br>• Diễn tập trả lời **10 câu hỏi phản biện hội đồng** (Mục 7 bên dưới).<br>• Xuất bản Word (`.docx`) / LaTeX PDF theo đúng mẫu trường + chuẩn bị Slide bảo vệ & Video demo dự phòng. | • Bản thảo hoàn chỉnh nộp GVHD / Hội đồng<br>• Bộ Slide bảo vệ & Tài liệu phụ lục ẩn danh | GVHD duyệt bản thảo; sẵn sàng nộp đúng hạn 18/01/2027. |

---

## 6. CẤU TRÚC CHUẨN BẢN THẢO BÀI BÁO & BÁO CÁO NCKH (IMRaD)

1. **Title & Abstract (200–250 từ):** Nêu rõ bài toán, kiến trúc Local Multi-Model 3 tầng, quy mô thực nghiệm thật (3.320 CV / 325 JD / 600 cặp ranking / 60 cặp ATS / 30 phiên phỏng vấn), các con số cải thiện cốt lõi (kèm $p$-value) và đánh đổi tài nguyên/riêng tư.
2. **Section 1 — Introduction:** Bối cảnh quá tải hồ sơ, bài toán PII (Nghị định 13/2023/NĐ-CP & GDPR), hạn chế của Keyword/Cloud LLM, phát biểu 4 câu hỏi nghiên cứu (`RQ1–RQ4`) và **4 đóng góp khoa học cụ thể**.
3. **Section 2 — Related Work:** Tổng hợp ngắn gọn có phân tích phê phán từ 20 nguồn đã xác thực ở Mục 2, chốt bảng Research Gap.
4. **Section 3 — Proposed Local Multi-Model Architecture:**
   * 3.1. Privacy-First Ingestion (Adaptive 2-column PDF + PII Sanitizer v2)
   * 3.2. Fast Semantic Hybrid Matcher `v2.1` (Bi-Encoder + LRU Cache + Longest-Match Evidence + Knockout Heuristics)
   * 3.3. QLoRA Fine-tuned Local ATS Evaluator & Structured JSON Guardrails
   * 3.4. Conversational STAR State-Machine & Hybrid Voice Pipeline
5. **Section 4 — Experimental Setup:** Mô tả 3 tập dữ liệu (`SmartCV-Rank-v2.0`, `SmartCV-ATS`, `SmartCV-STAR-30`), quy trình gán nhãn ($\kappa_w$, Data Freeze, SHA-256), cấu hình phần cứng/phần mềm, thông số QLoRA và các baseline (BM25, RRF, BGE-M3/E5, DeepSeek-V3/Grok).
6. **Section 5 — Results & Discussion:** Trình bày theo từng `RQ1` → `RQ4`, có bảng số liệu + kiểm định thống kê ($p$-value, 95% CI) + Ablation Study + Error Analysis (phân tích ca sai tiêu biểu).
7. **Section 6 — Ethical Considerations, Threats to Validity & Limitations:** Báo cáo trung thực PII residual risk, thiên lệch tuyển dụng (algorithmic bias), giới hạn đánh giá ngoại tuyến, phụ thuộc mạng của `edge-tts`, và năng lực CPU.
8. **Section 7 — Conclusion & Future Work.**

---

## 7. BỘ 10 CÂU HỎI PHẢN BIỆN CHÍ MẠNG CỦA HỘI ĐỒNG & CÁCH PHÒNG THỦ

1. *"Tại sao không dùng thẳng DeepSeek/Grok API cho toàn bộ hệ thống mà phải xây kiến trúc đa mô hình phức tạp?"* $\rightarrow$ Trả lời bằng **bảng đối chứng RQ2 & RQ4**: bảo toàn PII 100% on-premise (0 dữ liệu rời máy ở chế độ Local), tốc độ lọc 500–3.320 CV tính bằng mili-giây thay vì hàng phút gọi API, và chi phí cận biên bằng $0$ cho doanh nghiệp vừa và nhỏ.
2. *"Tập dữ liệu 600 cặp CV–JD lấy từ đâu, có đảm bảo không thiên lệch (data leakage) khi train QLoRA không?"* $\rightarrow$ Chứng minh tách tập theo khóa `cv_id` (Group Split), công bố mã SHA-256, quy trình Blind Annotation 2 người chấm + Adjudicator và hệ số **Weighted Kappa ($\kappa_w$)**.
3. *"Cải thiện NDCG có thật sự có ý nghĩa thống kê hay chỉ do ngẫu nhiên?"* $\rightarrow$ Trình bảng **Paired $t$-test + Wilcoxon signed-rank + 95% Bootstrap CI** trên $N=50$ truy vấn.
4. *"So với BM25 và RRF (chuẩn công nghiệp sẵn có), Semantic Hybrid của nhóm hơn ở điểm nào?"* $\rightarrow$ Trình bảng đối chứng 8 phương pháp + Ablation Study chứng minh vai trò của bằng chứng dự án thực chiến (`proven_in_projects`) và Knockout Heuristics chống keyword stuffing.
5. *"Các em dùng DeepSeek-V3 sinh dữ liệu train cho QLoRA rồi lại lấy DeepSeek-V3 đánh giá thì có bị tự thiên vị (distillation bias) không?"* $\rightarrow$ Khẳng định tập Test ATS (60 cặp) **100% do người chấm theo Rubric cố định**, không dùng điểm DeepSeek làm Ground Truth; ở Module 3 dùng **Cross-Family Judge** (Grok/R1) kết hợp 33% Human Audit.
6. *"Fine-tune QLoRA trên model nhỏ 3B có làm mất khả năng tổng quát hoặc gây hallucination không?"* $\rightarrow$ Trình bảng so sánh **Base 3B vs QLoRA 3B** trên cả 3 chỉ số: JSON Schema Validity, Pearson $r$, và **Hallucination Rate (%)**, kèm cơ chế Human-in-the-Loop.
7. *"Tại sao dùng `MiniLM-L12-v2` thay vì `BGE-M3` vốn đạt điểm cao hơn trên bảng xếp hạng?"* $\rightarrow$ Trình bảng đánh đổi **NDCG vs Latency/RAM trên CPU**: `MiniLM` (384-dim, ~1.2GB RAM) đạt điểm hiệu năng/tốc độ tối ưu cho máy chủ phổ thông không có GPU rời.
8. *"Các em nói hệ thống chạy cục bộ 100%, vậy `edge-tts` và `DeepSeek/Grok` thì sao?"* $\rightarrow$ Tuyên bố rõ ràng và trung thực: 3 lõi AI phân tích/xếp hạng/chấm ATS/STT (`MiniLM`, `Qwen2.5-QLoRA`, `faster-whisper`) chạy **100% cục bộ không cần Internet**; `edge-tts` là tùy chọn giọng nói có kết nối mạng và `DeepSeek/Grok` đóng vai trò tùy chọn mở rộng / baseline đối chứng (chỉ gửi dữ liệu sau PII Sanitizer v2).
9. *"Hệ thống xử lý rủi ro thiên lệch giới tính, trường đại học trong CV như thế nào?"* $\rightarrow$ Trình bày PII Sanitizer v2 loại bỏ Họ tên/Ngày sinh/Địa chỉ (giảm proxy bias giới tính/vùng miền) và phân tích giới hạn algorithmic bias ở Section 6.
10. *"Kết quả có tái lập được nếu hội đồng muốn chạy lại trên máy khác không?"* $\rightarrow$ Cung cấp trọn bộ script tái lập (`evaluate_ranking_v2.py`, `evaluate_ats_rq2.py`, `evaluate_interview_rq3.py`, `benchmark_http_e2e_rq4.py`, `train_qwen25_ats_qlora.ipynb`) + SHA-256 dataset + seed cố định.
