# TỔNG QUAN VÀ PHƯƠNG PHÁP NGHIÊN CỨU (SMARTCV-22)

> **Tên đề tài NCKH:** *Nghiên cứu và phát triển khung AI đa mô hình chạy cục bộ (Local Multi-Model AI Framework) hỗ trợ lọc, đánh giá hồ sơ ứng viên và mô phỏng phỏng vấn tuyển dụng thông minh*  
> **Mã nhiệm vụ Jira:** `SMARTCV-22` (Epic: Nghiên cứu khoa học & Thực nghiệm)  
> **Nhóm thực hiện:** Nguyễn Võ Lê Khoa (Chủ nhiệm), Trần Thanh Hiệp, Nguyễn Thành Nhất Nam, Trần Đức Huy — Khoa Công nghệ Thông tin  
> **Ngày cập nhật:** 23/11/2026  
> **Phạm vi tài liệu:** Chương 1 (Tổng quan nghiên cứu) và Chương 2 (Phương pháp nghiên cứu & Thiết kế thực nghiệm), đối chiếu khớp 100% với mã nguồn triển khai tại kho SmartCV.

---

## CHƯƠNG 1. TỔNG QUAN NGHIÊN CỨU (INTRODUCTION & RELATED WORK)

### 1.1. Đặt vấn đề và tính cấp thiết

Trong tuyển dụng trực tuyến hiện đại, bộ phận Nhân sự (HR) thường phải tiếp nhận hàng trăm đến hàng nghìn hồ sơ ứng viên (Curriculum Vitae — CV) cho mỗi vị trí mở tuyển. Sàng lọc thủ công tiêu tốn nhiều thời gian, phụ thuộc vào đánh giá chủ quan (human bias) và dễ bỏ sót ứng viên phù hợp. Các hệ thống theo dõi ứng viên (Applicant Tracking System — ATS) thế hệ cũ dựa trên so khớp từ khóa thô (Exact Keyword / Regex) bộc lộ ba hạn chế kỹ thuật lớn [1, 2]:

1. **Bẫy độ phủ từ khóa bề mặt (Shallow Keyword Overlap):** Các tin tuyển dụng (Job Description — JD) có tập từ khóa ngắn, phổ quát (ví dụ: *Linux, Git, SQL*) dễ đạt tỷ lệ trùng khớp 100% so với các JD chuyên sâu có nhiều yêu cầu kỹ thuật đặc thù, dẫn đến đảo ngược thứ hạng giữa vị trí phù hợp một phần và vị trí thực sự khớp năng lực.
2. **Dễ bị qua mặt bởi nhồi nhét từ khóa (Keyword Stuffing):** Ứng viên liệt kê hàng loạt công nghệ ở mục Kỹ năng nhưng không có bằng chứng sử dụng trong dự án hay kinh nghiệm thực tế vẫn đạt điểm cao ở hệ thống khớp từ khóa thuần túy.
3. **Thiếu năng lực hiểu ngữ nghĩa đa ngữ (Việt – Anh):** Không nhận diện được quan hệ đồng nghĩa chuyên ngành hoặc diễn đạt tương đương ngữ nghĩa giữa tiếng Việt và tiếng Anh.

Ở chiều ngược lại, các mô hình ngôn ngữ lớn trên đám mây (Cloud LLMs như GPT-4, Claude) có năng lực đọc hiểu và suy luận mạnh nhưng lại vấp phải rào cản **quyền riêng tư dữ liệu cá nhân (PII)** theo Nghị định 13/2023/NĐ-CP và GDPR [5], chi phí API biến đổi theo quy mô hồ sơ, và sự phụ thuộc hoàn toàn vào kết nối Internet. Ngoài ra, ba tác vụ trong chu trình tuyển dụng gồm *(i) lọc/xếp hạng nhanh CV–JD*, *(ii) phân tích năng lực ATS có giải trình*, và *(iii) hỗ trợ viết lại nội dung / luyện phỏng vấn STAR* có đặc tính độ trễ và tài nguyên rất khác nhau, không phù hợp để ép vào một mô hình đơn lẻ.

### 1.2. Tổng quan các hướng tiếp cận liên quan (Related Work)

| Hướng tiếp cận | Đại diện kỹ thuật | Ưu điểm chính | Hạn chế cốt lõi |
| :--- | :--- | :--- | :--- |
| **So khớp từ khóa thô** | Regex, TF-IDF, BM25 | Tốc độ rất nhanh (< 5 ms), dễ giải thích | Bỏ sót từ đồng nghĩa/ngữ cảnh; dễ bị keyword stuffing; dễ đảo ngược thứ hạng L1/L2 |
| **Bi-Encoder Vector thuần túy** | Sentence-Transformers, MiniLM, BGE [1, 7] | Hiểu ngữ nghĩa đa ngữ; tốc độ suy luận tốt khi kết hợp Vector Cache | Nhạy với văn phong kỹ thuật chung; dễ tạo False Positive cho vị trí lệch chuyên môn khi thiếu luật ràng buộc |
| **Cloud LLM End-to-End** | GPT-4, Claude, Gemini | Suy luận sâu, sinh ngôn ngữ tự nhiên tốt | Rủi ro rò rỉ PII khi gửi dữ liệu ra ngoài [5]; chi phí token cao; độ trễ lớn khi lọc hàng loạt |
| **Local Multi-Model Hybrid (SmartCV)** | MiniLM-L12-v2 + Evidence/Knockout Rules + Local LLM (`qwen2.5:3b` via Ollama) | Bảo toàn PII cục bộ; tách biệt tác vụ xếp hạng nhanh và sinh văn bản; giải thích được điểm số | Phụ thuộc phần cứng cục bộ (CPU/RAM); mô hình LLM 3B có nguy cơ ngoại suy nếu thiếu kiểm soát grounding |

### 1.3. Câu hỏi nghiên cứu và giả thuyết (Research Questions & Hypotheses)

Để đánh giá định lượng khung AI đa mô hình cục bộ của SmartCV, nghiên cứu tập trung vào hai câu hỏi khoa học (RQ):

* **RQ1 (Chất lượng xếp hạng CV–JD):** *Trên cùng một tập hồ sơ ứng viên ($CV$) và cùng một danh sách tin tuyển dụng ứng viên ($Candidate\ JDs$), phương pháp **Semantic Hybrid** (kết hợp Bi-Encoder đa ngữ, bằng chứng kỹ năng thực chiến trong dự án và luật loại trừ Knockout Heuristics) có xếp các việc làm phù hợp thực chiến lên vị trí cao hơn các phương pháp baseline từ khóa (Exact/Synonym Keyword) và vector thuần túy (Pure Dense Embedding) hay không?*
  * **Giả thuyết $H_1$:** Semantic Hybrid cải thiện các chỉ số xếp hạng phân tầng (`NDCG@3`, `NDCG@5`) so với cả baseline từ khóa và Pure Dense Embedding, đồng thời giảm điểm False Positive ở các vị trí lệch chuyên môn.
* **RQ2 (Tính khả thi hiệu năng & tài nguyên cục bộ):** *Khi triển khai hoàn toàn cục bộ trên phần cứng phổ thông chạy CPU (không cần GPU rời), pipeline đa mô hình của SmartCV (PyTorch MiniLM-L12-v2 + Ollama Local `qwen2.5:3b` GGUF Q4_K_M) đạt mức độ trễ (Cold/Warm Latency, P50/P90/P95), thông lượng (TPS/RPS) và mức chiếm dụng RAM (RSS) như thế nào?*
  * **Giả thuyết $H_2$:** Module xếp hạng ngữ nghĩa có thể đạt độ trễ warm-run mức dưới 1 giây trên CPU cho lô 10 JD với mức RAM ~1–1.5 GB; mô hình sinh cục bộ 3B duy trì tốc độ sinh ổn định trên CPU nhưng cần cơ chế kiểm soát grounding cho người dùng xác nhận.

> [!NOTE]
> **Phân định phạm vi hiện tại và mục tiêu mở rộng của đề tài:**  
> Trong đề cương tổng thể (*Thuyết minh đề tài NCKH*), nhóm định hướng dài hạn tích hợp thêm QLoRA fine-tuning trên `Qwen-2.5-7B` và mở rộng tập dữ liệu lên 1.000+ CV. Tại mốc nghiên cứu hiện tại (Sprint 3), toàn bộ kiến trúc mô tả và số liệu thực nghiệm trong báo cáo này phản ánh **đúng 100% phiên bản đã hiện thực hóa trong mã nguồn** (Bi-Encoder `paraphrase-multilingual-MiniLM-L12-v2`, Semantic Hybrid v2.0, ATS Scorer, PII Anonymizer, Ollama Local `qwen2.5:3b` Q4_K_M, và tập dữ liệu Pilot 1.0 + kho JD HUTECH V2).

---

## CHƯƠNG 2. PHƯƠNG PHÁP NGHIÊN CỨU (METHODOLOGY)

### 2.1. Kiến trúc hệ thống Khung AI Đa mô hình Cục bộ

Hệ thống SmartCV áp dụng kiến trúc phân tầng tách biệt dịch vụ web nghiệp vụ và dịch vụ suy luận AI (Microservices):

```mermaid
flowchart LR
    UI["Frontend (Vue 3 / Razor)"] --> API["Backend (ASP.NET Core)"]
    API --> DB[("SQL Server")]
    API -->|"HTTP REST (Local)"| AI["AiMatchService (FastAPI)"]
    API -->|"Local API (127.0.0.1:11434)"| OLL["Ollama Local (qwen2.5:3b GGUF)"]

    subgraph AI_Pipeline["AiMatchService — Các module lõi đã triển khai"]
        PII["1. Adaptive PDF & PII Anonymizer\n(pii_extractor.py)"]
        EMB["2. Bi-Encoder MiniLM-L12-v2 (384-dim)\n+ In-Memory LRU Cache (2000 JDs)"]
        HYB["3. Semantic Hybrid Matcher v2.0\n+ Knockout Heuristics\n(candidate_job_matcher.py)"]
        ATS["4. ATS Evidence Scorer\n(ats_scorer.py)"]
        VOICE["5. Voice AI Hybrid\n(faster-whisper + edge-tts)"]
    end

    AI --> PII --> EMB --> HYB
    EMB --> ATS
```

*Tham chiếu sơ đồ kiến trúc chi tiết đã xuất bản:*
* Luồng so khớp CV – Việc làm chi tiết: [SoDo_SoKhop_CV_ViecLam_ChiTiet.png](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/docs/reports/diagrams/SoDo_SoKhop_CV_ViecLam_ChiTiet.png)
* Pipeline xử lý và chuẩn hóa dữ liệu JD: [SoDo_Pipeline_DuLieu_JD.png](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/docs/reports/diagrams/SoDo_Pipeline_DuLieu_JD.png)

Các thành phần kỹ thuật cốt lõi khớp trực tiếp với mã nguồn:
1. **Bóc tách PDF thích ứng & Ẩn danh hóa PII** ([pii_extractor.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/pii_extractor.py)): Dùng PyMuPDF (`fitz`) tự động nhận diện bố cục CV 1 cột hoặc 2 cột theo tọa độ trục $x$ (ranh giới ứng viên tại $30\%–40\%$ chiều rộng trang) để tránh trộn dòng giữa các cột; sau đó che giấu Email (`[ANONYMIZED_EMAIL]`), Số điện thoại Việt Nam (`[ANONYMIZED_PHONE]`) và đường dẫn cá nhân (`[ANONYMIZED_LINK]`) trước khi đưa vào luồng xử lý.
2. **Bi-Encoder Đa ngữ & Bộ nhớ đệm Vector LRU** ([candidate_job_matcher.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/candidate_job_matcher.py), [main.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/main.py)): Sử dụng `paraphrase-multilingual-MiniLM-L12-v2` sinh vector chuẩn hóa $L_2$ kích thước $d = 384$. Các vector JD được lưu đệm trong `OrderedDict` (giới hạn `MAX_JD_CACHE_SIZE = 2000`) với khóa `{job_id}_{md5(content)[:12]}` để bỏ qua bước encode lại khi nội dung JD không đổi. Giới hạn an toàn: `MAX_CV_TEXT_LENGTH = 3000`, `MAX_JD_TEXT_LENGTH = 2000`, `MAX_BATCH_SIZE = 20`.
3. **Module Chấm điểm ATS chống nhồi từ khóa** ([ats_scorer.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/ats_scorer.py)): Tách CV thành 3 phân vùng logic (*Skills*, *Experience/Projects*, *Education*); phân biệt kỹ năng có bằng chứng dự án (`proven_skills`, hệ số $1.0$) với kỹ năng chỉ liệt kê (`unverified_skills`, hệ số $0.5$) và áp dụng ngưỡng Must-have Knockout ($\ge 75\%$, phạt hệ số $0.65$ nếu không đạt).
4. **Mô hình sinh cục bộ (Local LLM via Ollama):** Vận hành mô hình `qwen2.5:3b` định dạng GGUF, lượng tử hóa `Q4_K_M` ($3.1\text{B}$ tham số, dung lượng tệp $1,929,912,432\text{ bytes} \approx 1.80\text{ GiB} / 1.93\text{ GB}$) qua API nội bộ `127.0.0.1:11434` (`Temperature = 0.3`, `num_predict = 120`) cho tác vụ gợi ý viết lại câu kinh nghiệm theo chuẩn STAR.
5. **Voice AI Hybrid** ([main.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/main.py)): Tích hợp `faster-whisper` (STT cục bộ) và `edge-tts` (TTS — lưu ý thành phần `edge-tts` cần kết nối Internet khi sử dụng, không tuyên bố 100% offline cho luồng TTS).

---

### 2.2. Mô hình toán học thuật toán Semantic Hybrid Matcher v2.0

Cho một hồ sơ ứng viên $Q$ (truy vấn) và một tin tuyển dụng $D$ (ứng viên trong danh sách $C_Q$), thuật toán [match_single_job](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/candidate_job_matcher.py#L137-L284) tính toán 3 tín hiệu thành phần:

1. **Độ tương đồng ngữ nghĩa (Semantic Similarity):**
   $$S_{\text{sem}}(Q, D) = \text{clip}\big(\vec{v}_Q \cdot \vec{v}_D,\ 0,\ 1\big)$$
   với $\vec{v}_Q, \vec{v}_D \in \mathbb{R}^{384}$ là các vector nhúng đã chuẩn hóa $L_2$ từ `paraphrase-multilingual-MiniLM-L12-v2`.

2. **Độ bao phủ bằng chứng kỹ năng (Evidence Coverage):**  
   Gọi $K_D$ là tập từ khóa kỹ thuật trích xuất từ $D$ dựa trên danh mục chuẩn [tech_keywords.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/tech_keywords.json), và $M(Q, D) \subseteq K_D$ là tập kỹ năng khớp trong $Q$ (có mở rộng từ điển đồng nghĩa `SKILL_SYNONYMS`), $P(Q, D) \subseteq M(Q, D)$ là tập kỹ năng xuất hiện trực tiếp trong phần kinh nghiệm/dự án (`cv_experience`):
   $$S_{\text{ev}}(Q, D) = \begin{cases} \dfrac{|M(Q, D)|}{|K_D|} & \text{nếu } |K_D| > 0 \\ 0 & \text{nếu } |K_D| = 0 \end{cases}$$

3. **Hệ số tương thích vai trò (Role Alignment Factor):**
   $$R(Q, D) = \begin{cases} 0.5 & \text{nếu phát hiện lệch mảng chuyên môn (Frontend } \leftrightarrow \text{ Backend)} \\ 1.0 & \text{ngược lại} \end{cases}$$

4. **Điểm cơ sở (Base Score):**
   $$S_{\text{base}}(Q, D) = \text{round}\big(45 \cdot S_{\text{sem}} + 45 \cdot S_{\text{ev}} + 10 \cdot R\big)$$

5. **Hệ thống luật loại trừ bẫy từ khóa (Knockout Heuristics):**  
   Để khắc phục hiện tượng điểm Cosine cao giả tạo hoặc nhồi nhét từ khóa, điểm cuối $S_{\text{final}} \in [0, 100]$ đi qua chuỗi quy tắc ưu tiên theo đúng thứ tự cài đặt trong mã nguồn:

| Thứ tự | Quy tắc | Điều kiện kích hoạt | Công thức điểm cuối $S_{\text{final}}$ | Mức phân loại |
| :---: | :--- | :--- | :--- | :--- |
| **Đặc biệt** | JD không có từ khóa kỹ thuật | $\|K_D\| = 0$ | $\min(35,\ \text{round}(45 \cdot S_{\text{sem}}))$ | Liên quan thấp |
| **Quy tắc 0** | Lệch ngành hoàn toàn | $\|K_D\| \ge 2 \land \|M\| = 0$ | $\min(S_{\text{base}},\ 25)$ | Liên quan thấp |
| **Quy tắc 1** | Bẫy 1 từ khóa (1-Evidence Cap) | $\|K_D\| \ge 3 \land \|M\| \le 1$ | $\min(S_{\text{base}},\ 38)$ | Liên quan thấp |
| **Quy tắc 2** | Nhồi từ khóa không có dự án (Spam Cap) | $\|M\| \ge 2 \land \|P\| = 0$ | $\min(S_{\text{base}},\ 40)$ | Liên quan thấp |
| **Quy tắc 3** | Phù hợp cao | $S_{\text{sem}} \ge 0.45 \land (S_{\text{ev}} \ge 0.50 \lor \|M\| \ge 3) \land \|P\| \ge 1 \land \neg\text{role\_mismatch}$ | $\min(100, \max(S_{\text{base}}, \text{round}(100 \cdot S_{\text{sem}})))$ *(trần 85 nếu thiếu $\ge 2$ kỹ năng)* | Phù hợp cao ($\ge 68$) / Một phần |
| **Quy tắc 4** | Phù hợp một phần | $S_{\text{sem}} \ge 0.28 \lor \|M\| \ge 2$ | $\min(62, \max(38, S_{\text{base}}))$ | Phù hợp một phần |
| **Quy tắc 5** | Liên quan thấp | Các trường hợp còn lại | $\min(S_{\text{base}},\ 35)$ | Liên quan thấp |

---

### 2.3. Thiết kế các phương pháp đối chứng (Baselines)

Trong thực nghiệm [evaluate_ranking_metrics.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/evaluate_ranking_metrics.py), 4 phương pháp được chạy trên **cùng tập đầu vào, cùng tiền xử lý và cùng quy tắc phân định hòa (Tie-breaking: `score DESC`, `job_id ASC`)**:

1. **Exact Keyword (Baseline 1):** Tỷ lệ phần trăm từ khóa kỹ thuật của JD xuất hiện chính xác trong văn bản CV, không mở rộng từ đồng nghĩa.
2. **Synonym Keyword (Baseline 2):** Tương tự Baseline 1 nhưng mở rộng qua từ điển đồng nghĩa chuyên ngành `SKILL_SYNONYMS`.
3. **Pure Dense Embedding (Baseline 3):** Chỉ sử dụng Cosine Similarity nhân 100 của mô hình `paraphrase-multilingual-MiniLM-L12-v2`, loại bỏ toàn bộ Evidence Scorer và Knockout Heuristics (đóng vai trò Ablation Baseline để chứng minh đóng góp của các luật nghiệp vụ).
4. **SmartCV Semantic Hybrid (Đề xuất):** Thuật toán đầy đủ trình bày tại Mục 2.2.

---

### 2.4. Tập dữ liệu, tiêu chí loại trừ và quy trình gán nhãn (Dataset & Protocol)

#### A. Kho dữ liệu tin tuyển dụng thực tế (Nguồn HUTECH — Thống kê 25/10/2026)
Theo [BAO_CAO_THONG_KE_DATASET_2026-10-25.md](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/docs/reports/BAO_CAO_THONG_KE_DATASET_2026-10-25.md), nhóm đã khảo sát và thu thập từ 2 nguồn (IT Open Day: 182 thẻ; Khoa CNTT HUTECH V2: 483 bài viết, tổng 485 URL duy nhất). Sau phân loại và kiểm duyệt:
* **Tiêu chí loại trừ:** Loại bỏ tin sự kiện không tuyển dụng (`NON_RECRUITMENT`: 3 bài), thông báo tuyển dụng chung thiếu cấu trúc (`GENERAL_RECRUITMENT`: 127 bài), bài chỉ liệt kê chức danh (`MULTI_ROLE_LIST_ONLY`: 206 bài), và các candidate thiếu dữ liệu/chưa căn chỉnh.
* **Tập chuẩn hóa Approved V2:** Gồm **40 JD** (35 baseline V1 + 5 JD con tách thí điểm bằng Section Splitter). Tất cả 40 bản ghi hiện giữ cờ `is_train_eligible: false` (7 bản ghi đã `PII_AUDITED_VERIFIED`, 33 bản ghi `MASK_APPLIED_UNAUDITED`) nhằm đảm bảo tuân thủ bảo mật dữ liệu trước khi mở rộng huấn luyện.

#### B. Tập dữ liệu đánh giá xếp hạng chuẩn hóa (Pilot Benchmark `1.0-pilot`)
Để đánh giá chất lượng xếp hạng Listwise có kiểm soát bẫy biên (Boundary Cases), nhóm xây dựng tập [ranking_evaluation_dataset.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ranking_evaluation_dataset.json) (mã băm toàn vẹn SHA-256: `1d818bfa6502edac1e1a5447e72a391e9359104d15ad28c4731749c538718800`):
* **Cấu trúc:** $N = 6$ truy vấn CV đại diện 6 nhóm nghề CNTT (*Backend .NET, Frontend Web, DevOps & Cloud, QA Automation, AI/Data Science, Fullstack Web*), mỗi truy vấn ghép với $M = 6$ JD ứng viên $\rightarrow$ **36 cặp $(CV, JD)$** định danh duy nhất theo khóa `query_id:job_id`.
* **Thang gán nhãn 3 mức (Graded Relevance):** `0` (*Không phù hợp*), `1` (*Phù hợp một phần / lệch cấp bậc / chuyển mảng*), `2` (*Rất phù hợp / khớp năng lực thực chiến*).
* **Quy trình kiểm soát chất lượng gán nhãn** ([ANNOTATION_GUIDELINES_RANKING.md](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ANNOTATION_GUIDELINES_RANKING.md), [annotation_audit_log_pilot.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/annotation_audit_log_pilot.json)):
  * **Blind Evaluation:** 2 người chấm độc lập không xem trước điểm thuật toán.
  * **Mức đồng thuận ban đầu (Raw Agreement):** Đồng thuận $32/36$ cặp (**$88.89\%$**), vượt ngưỡng kiểm soát nội bộ $85\%$.
  * **Xử lý bất đồng (Adjudication):** $4/36$ cặp lệch nhãn được đối chiếu trực tiếp theo bằng chứng văn bản và chốt nhãn đồng thuận cuối cùng, sau đó **khóa cứng dữ liệu (Data Freeze)** trước khi chạy benchmark.

---

### 2.5. Bộ chỉ số đánh giá (Evaluation Metrics)

1. **Chỉ số xếp hạng (Information Retrieval):**
   * **MRR (Mean Reciprocal Rank):** Đo vị trí xuất hiện đầu tiên của việc làm liên quan ($\text{label} \ge 1$).
   * **NDCG@K ($K \in \{3, 5\}$):** Chỉ số trọng tâm cho xếp hạng phân tầng 0–2, tính theo công thức chuẩn:
     $$\text{DCG@}K = \sum_{i=1}^{K} \frac{2^{\text{rel}_i} - 1}{\log_2(i + 1)}, \qquad \text{NDCG@}K = \frac{\text{DCG@}K}{\text{IDCG@}K}$$
   * **MAP, Precision@3, Recall@3:** Các chỉ số đánh giá nhị phân với ngưỡng liên quan $\text{label} \ge 1$.
   * **Kiểm định thống kê:** Paired $t$-test hai phía giữa Semantic Hybrid và từng baseline trên $N=6$ truy vấn (mang tính thăm dò phương pháp luận do cỡ mẫu nhỏ).
2. **Chỉ số hiệu năng & tài nguyên (Performance Profiling):**
   * **Cold Start (ms):** Thời gian nạp thư viện và trọng số mô hình lần đầu.
   * **Warm Latency (Mean, Std, P50, P90, P95, Min/Max):** Đo qua 10 lượt sau 2 lượt warm-up cho kịch bản $1\text{ CV} \times 10\text{ JDs}$, kèm phân rã vi mô (Text cleaning, Embedding, Scoring/Knockout).
   * **LLM Local Metrics:** Độ trễ Mean/P50/P90 và tốc độ sinh token (**Tokens Per Second — TPS**) trên 3 kích thước đầu vào (Ngắn 85 ký tự, Trung bình 178 ký tự, Dài 287 ký tự).
   * **In-Process Concurrency:** Thông lượng (**RPS**), độ trễ Mean/P95 và tỷ lệ lỗi trên `ThreadPoolExecutor` ở các mức $N \in \{1, 5, 10, 20\}$ (tổng 72 yêu cầu).
   * **Bộ nhớ RAM (RSS):** Mức RAM tiến trình Python tại trạng thái ban đầu, sau nạp model và mức đỉnh quan sát được (Observed Peak RSS).

---

### 2.6. Thiết lập phần cứng, phần mềm và rủi ro thiên lệch (Threats to Validity)

* **Phần cứng đo kiểm** (trích xuất tự động trong [benchmark_results.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_results.json)): CPU AMD Ryzen 8 nhân vật lý / 16 luồng logic (`AMD64 Family 23 Model 96 Stepping 1`), 15.42 GB RAM, hệ điều hành Windows 11 Pro (Build 26300, 64-bit), suy luận hoàn toàn trên CPU.
* **Môi trường phần mềm & Lưu ý đồng nhất phiên bản:**
  * Thực nghiệm benchmark hiệu năng (`SMARTCV-18`) và kiểm chứng `SMARTCV-13` chạy trên **Python 3.13.9, PyTorch 2.15.0+cpu, Sentence-Transformers 6.2.0, Ollama 0.5+** (model `paraphrase-multilingual-MiniLM-L12-v2` và `qwen2.5:3b` Q4_K_M).
  * *Ghi nhận minh bạch về nhật ký phiên bản:* Báo cáo rời [SMARTCV_17_RANKING_EXPERIMENT_REPORT.md](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/docs/reports/SMARTCV_17_RANKING_EXPERIMENT_REPORT.md) từng ghi tiêu đề `Python 3.11.9, PyTorch 2.12.0+cpu` tại thời điểm chạy trước đó trên môi trường `venv` Python 3.11; tuy nhiên cả hai môi trường đều sử dụng cùng checkpoint trọng số `paraphrase-multilingual-MiniLM-L12-v2`, cùng tập dữ liệu SHA-256 `1d818bfa...`, và cùng thuật toán xác định (deterministic) cho kết quả xếp hạng hoàn toàn nhất quán.
* **Rủi ro thiên lệch & Giới hạn thiết kế (Threats to Validity):**
  1. *Internal Validity:* Tập dữ liệu Pilot gồm 36 cặp thiết kế theo tình huống biên có chủ đích; cần mở rộng cỡ mẫu ngẫu nhiên trước khi khẳng định ý nghĩa thống kê tổng quát.
  2. *Construct Validity:* Đánh giá xếp hạng ngoại tuyến (Offline IR) đo mức khớp văn bản theo thẩm định chuyên gia, chưa phản ánh kết quả phỏng vấn thực tế hay yếu tố lương/văn hóa doanh nghiệp.
  3. *External Validity:* Kiểm thử đa luồng in-process (`ThreadPoolExecutor`) dùng hot JD cache và bỏ qua overhead mạng HTTP/FastAPI, nên không đại diện trực tiếp cho sức chịu tải Web production đa người dùng.
  4. *Grounding Risk:* LLM cục bộ cỡ nhỏ (3B tham số) có nguy cơ tự ngoại suy chi tiết không có trong CV gốc, đòi hỏi bước xác nhận bắt buộc của người dùng (Human-in-the-loop).

---

### Tài liệu tham khảo chính (Đã xác thực & đồng bộ BibTeX)
*(Xem đầy đủ 20 nguồn trích dẫn chuẩn BibTeX tại [references_smartcv_nckh.bib](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/docs/nckh-plans/references_smartcv_nckh.bib))*
1. Robertson, S., & Zaragoza, H. (2009). *The Probabilistic Relevance Framework: BM25 and Beyond*. Foundations and Trends in Information Retrieval, 3(4), 333–389.
2. Reimers, N., & Gurevych, I. (2019). *Sentence-BERT: Sentence Embeddings using Siamese BERT-Networks*. EMNLP-IJCNLP 2019. `arXiv:1908.10084`.
3. Reimers, N., & Gurevych, I. (2020). *Making Monolingual Sentence Embeddings Multilingual using Knowledge Distillation*. EMNLP 2020. `arXiv:2004.09813`.
4. Qwen Team (2024). *Qwen2.5 Technical Report*. `arXiv:2412.15115`. *(Đã đính chính từ mã `arXiv:2409.12191` vốn thuộc bài báo Qwen2-VL trong bản thuyết minh ban đầu.)*
5. Dettmers, T., Pagnoni, A., Holtzman, A., & Zettlemoyer, L. (2023). *QLoRA: Efficient Finetuning of Quantized LLMs*. NeurIPS 2023. `arXiv:2305.14314`.
6. Hu, E. J., et al. (2022). *LoRA: Low-Rank Adaptation of Large Language Models*. ICLR 2022. `arXiv:2106.09685`.
7. Yu, X., Xu, R., Xue, C., Zhang, J., Ma, X., & Yu, Z. (2025). *ConFit v2: Improving Resume-Job Matching using Hypothetical Resume Embedding and Runner-Up Hard-Negative Mining*. Findings of ACL 2025. `arXiv:2502.12361`.
8. Chen, J., et al. (2024). *BGE M3-Embedding: Multi-Lingual, Multi-Functionality, Multi-Granularity Text Embeddings Through Self-Knowledge Distillation*. `arXiv:2402.03216`.
9. Geng, S., et al. (2025). *JSONSchemaBench: A Rigorous Benchmark of Structured Outputs for Language Models*. ICML 2025. `arXiv:2501.10868`.
10. Kim, E., et al. (2025). *LLM-as-an-Interviewer: Beyond Static Testing Through Dynamic LLM Evaluation*. Findings of ACL 2025. `arXiv:2412.10424`.
