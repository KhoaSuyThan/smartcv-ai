# BÁO CÁO THỰC NGHIỆM ĐỐI CHỨNG CÁC PHƯƠNG PHÁP XẾP HẠNG VIỆC LÀM (SMARTCV-17)
## INFORMATION RETRIEVAL (IR) & RELEVANCE RANKING BENCHMARK REPORT

* **Mã nhiệm vụ Jira:** `SMARTCV-17` (Nghiên cứu khoa học & Đánh giá thực nghiệm)
* **Ngày thực nghiệm:** 20/11/2026
* **Môi trường thực thi:** Python 3.11.9, PyTorch 2.12.0+cpu, Sentence-Transformers
* **Động cơ nơ-ron:** Neural Model `paraphrase-multilingual-MiniLM-L12-v2` (Vector nhúng 384 chiều)
* **Tập dữ liệu chuẩn hóa:** [tests/ranking_evaluation_dataset.json](../../tests/ranking_evaluation_dataset.json) (Phiên bản `1.0-pilot`)
* **Mã băm toàn vẹn Dataset (SHA-256):** `1d818bfa6502edac1e1a5447e72a391e9359104d15ad28c4731749c538718800`
* **Dữ liệu xuất bản tự động:** [tests/ranking_metrics_report.json](../../tests/ranking_metrics_report.json)

---

## 1. MỤC TIÊU NGHIÊN CỨU & CÂU HỎI KHOA HỌC

Trong bài toán gợi ý việc làm theo hồ sơ ứng viên (CV-to-Job Matching), nghiên cứu này giải quyết câu hỏi cốt lõi:
> *"Trên cùng một tập hồ sơ ứng viên (CV) và danh sách tin tuyển dụng ứng viên (Candidate JDs), thuật toán **Semantic Hybrid** có xếp các việc làm thực sự phù hợp lên vị trí cao hơn các thuật toán **Từ khóa (Exact/Synonym Keyword)** và **Mô hình Vector thuần túy (Pure Dense Embedding)** hay không?"*

### Thiết lập thực nghiệm đối chứng công bằng:
* **Mô hình truy vấn (Listwise Ranking):** 1 CV đóng vai trò là một Truy vấn ($Q$), đối sánh với một danh sách gồm 6 tin tuyển dụng ứng viên ($M=6$).
* **Quy mô tập dữ liệu Pilot:** 6 Truy vấn đại diện cho 6 nhóm nghề CNTT trọng yếu (Backend .NET, Frontend Web, DevOps/Cloud, QA/QC, AI/Data Science, Fullstack Web), tổng cộng 36 cặp $(CV, JD)$ được gán nhãn Ground Truth độc lập theo thang 3 mức:
  * `0`: Không phù hợp (Irrelevant)
  * `1`: Phù hợp một phần / Chuyển mảng (Partially Relevant)
  * `2`: Rất phù hợp / Khớp năng lực thực chiến (Highly Relevant)
* **4 Phương pháp tham gia đối chứng:**
  1. **Exact Keyword (Baseline 1):** So khớp từ khóa kỹ thuật thô không mở rộng từ đồng nghĩa.
  2. **Synonym Keyword (Baseline 2):** So khớp từ khóa có mở rộng từ điển đồng nghĩa chuyên ngành (`SKILL_SYNONYMS`).
  3. **Pure Dense Embedding (Baseline 3):** Cosine Similarity thuần túy giữa vector nhúng của CV và JD bằng mô hình `paraphrase-multilingual-MiniLM-L12-v2`, không áp dụng luật kinh nghiệm và knockout.
  4. **Semantic Hybrid (SmartCV Proposed):** Kết hợp Dense Vector Similarity ($45\%$) + Bằng chứng kỹ năng thực chiến trong dự án ($45\%$) + Cấp bậc/Chức danh ($10\%$) + Hệ thống luật loại trừ bẫy từ khóa (Knockout Heuristics).

---

## 2. BẢNG TỔNG KẾT CHỈ SỐ XẾP HẠNG TRUNG BÌNH (MACRO-AVERAGE METRICS)

Các chỉ số được đo đạc tự động bằng script độc lập [tests/evaluate_ranking_metrics.py](../../tests/evaluate_ranking_metrics.py) với cơ chế Tie-breaking ổn định (`score DESC`, `job_id ASC`):

| Chỉ số Xếp hạng (Ranking Metric) | Exact Keyword (BL1) | Synonym Keyword (BL2) | Pure Dense Embedding (BL3) | SmartCV (Semantic Hybrid) | Chênh lệch so với Từ khóa (BL1 & BL2) | Chênh lệch so với Pure Embedding (BL3) | Đánh giá xu hướng |
| :---|:---:|:---:|:---:|:---:|:---:|:---:|:---:|
| **MRR (Mean Reciprocal Rank)** | 1.0000 | 1.0000 | 1.0000 | **1.0000** | +0.0000 (0.0%) | +0.0000 (0.0%) | Bằng nhau (100% tìm thấy việc phù hợp tại Top 1) |
| **NDCG@3 (Chất lượng thứ tự Top 3)** | 0.8905 | 0.8905 | 0.9342 | **0.9597** | ⬆ **+0.0692 (+7.8%)** | ⬆ **+0.0255 (+2.7%)** | **Semantic Hybrid xếp thứ tự Top 3 tốt nhất** |
| **NDCG@5 (Chất lượng thứ tự Top 5)** | 0.9107 | 0.9107 | 0.9847 | **0.9944** | ⬆ **+0.0837 (+9.2%)** | ⬆ **+0.0097 (+1.0%)** | **Semantic Hybrid gần như đạt lý tưởng (0.9944)** |
| **MAP (Mean Average Precision)** | 0.9861 | 0.9861 | 0.9315 | **0.9722** | -0.0139 (-1.4%) | ⬆ **+0.0407 (+4.4%)** | Giữ độ chính xác trung bình rất cao |
| **Precision@3 (Độ chính xác Top 3)** | 94.4% | 94.4% | 83.3% | **88.9%** | -5.6 điểm % | ⬆ **+5.6 điểm %** | Cân bằng tốt giữa độ liên quan và thứ hạng |
| **Recall@3 (Độ bao phủ Top 3)** | 90.3% | 90.3% | 79.2% | **84.7%** | -5.6 điểm % | ⬆ **+5.6 điểm %** | Vượt trội hơn Pure Embedding |

---

## 3. BẢNG CHI TIẾT THEO TỪNG TRUY VẤN (QUERY-LEVEL BREAKDOWN)

| Mã Q | Lĩnh vực | Thuật toán | Top 3 Xếp hạng (Job ID / Điểm số / Nhãn Ground Truth) | MRR | NDCG@3 | NDCG@5 | MAP | P@3 (%) | R@3 (%) |
|:---:|:---|:---|:---|:---:|:---:|:---:|:---:|:---:|:---:|
| **Q-01** | Backend .NET | Exact Keyword | `JD-NET-01` (100.0đ / L2), `JD-NET-03` (33.3đ / L1), `JD-NET-02` (20.0đ / L1) | 1.000 | 1.000 | 1.000 | 1.000 | 100.0% | 100.0% |
| | | Synonym Keyword | `JD-NET-01` (100.0đ / L2), `JD-NET-03` (33.3đ / L1), `JD-NET-02` (20.0đ / L1) | 1.000 | 1.000 | 1.000 | 1.000 | 100.0% | 100.0% |
| | | Pure Dense Embedding | `JD-NET-01` (87.1đ / L2), `JD-NET-04` (55.9đ / L0), `JD-NET-03` (55.8đ / L1) | 1.000 | 0.847 | 0.952 | 0.806 | 66.7% | 66.7% |
| | | **Semantic Hybrid** | `JD-NET-01` (95.0đ / L2), `JD-NET-03` (59.0đ / L1), `JD-NET-04` (41.0đ / L0) | **1.000** | **0.879** | **0.983** | **0.917** | **66.7%** | **66.7%** |
| **Q-02** | Frontend Web | Exact Keyword | `JD-FE-01` (88.9đ / L2), `JD-FE-02` (81.8đ / L1), `JD-FE-04` (37.5đ / L1) | 1.000 | 1.000 | 1.000 | 1.000 | 100.0% | 100.0% |
| | | Synonym Keyword | `JD-FE-01` (88.9đ / L2), `JD-FE-02` (81.8đ / L1), `JD-FE-04` (37.5đ / L1) | 1.000 | 1.000 | 1.000 | 1.000 | 100.0% | 100.0% |
| | | Pure Dense Embedding | `JD-FE-01` (77.8đ / L2), `JD-FE-04` (71.1đ / L1), `JD-FE-02` (69.6đ / L1) | 1.000 | 1.000 | 1.000 | 1.000 | 100.0% | 100.0% |
| | | **Semantic Hybrid** | `JD-FE-01` (85.0đ / L2), `JD-FE-02` (82.0đ / L1), `JD-FE-04` (55.0đ / L1) | **1.000** | **1.000** | **1.000** | **1.000** | **100.0%** | **100.0%** |
| **Q-03** | DevOps & Cloud | Exact Keyword | `JD-DO-02` (100.0đ / L1), `JD-DO-01` (90.0đ / L2), `JD-DO-03` (33.3đ / L1) | 1.000 | 0.821 | 0.821 | 1.000 | 100.0% | 100.0% |
| | | Synonym Keyword | `JD-DO-02` (100.0đ / L1), `JD-DO-01` (90.0đ / L2), `JD-DO-03` (33.3đ / L1) | 1.000 | 0.821 | 0.821 | 1.000 | 100.0% | 100.0% |
| | | Pure Dense Embedding | `JD-DO-01` (81.9đ / L2), `JD-DO-02` (51.0đ / L1), `JD-DO-03` (40.2đ / L1) | 1.000 | 1.000 | 1.000 | 1.000 | 100.0% | 100.0% |
| | | **Semantic Hybrid** | `JD-DO-01` (88.0đ / L2), `JD-DO-02` (80.0đ / L1), `JD-DO-03` (45.0đ / L1) | **1.000** | **1.000** | **1.000** | **1.000** | **100.0%** | **100.0%** |
| **Q-04** | QA / Testing | Exact Keyword | `JD-QA-01` (80.0đ / L2), `JD-QA-03` (42.9đ / L1), `JD-QA-04` (14.3đ / L0) | 1.000 | 0.879 | 0.983 | 0.917 | 66.7% | 66.7% |
| | | Synonym Keyword | `JD-QA-01` (80.0đ / L2), `JD-QA-03` (57.1đ / L1), `JD-QA-04` (14.3đ / L0) | 1.000 | 0.879 | 0.983 | 0.917 | 66.7% | 66.7% |
| | | Pure Dense Embedding | `JD-QA-01` (79.5đ / L2), `JD-QA-02` (61.4đ / L1), `JD-QA-04` (39.9đ / L0) | 1.000 | 0.879 | 0.983 | 0.917 | 66.7% | 66.7% |
| | | **Semantic Hybrid** | `JD-QA-01` (82.0đ / L2), `JD-QA-03` (55.0đ / L1), `JD-QA-04` (36.0đ / L0) | **1.000** | **0.879** | **0.983** | **0.917** | **66.7%** | **66.7%** |
| **Q-05** | AI & Data | Exact Keyword | `JD-AI-03` (100.0đ / L1), `JD-AI-01` (85.7đ / L2), `JD-AI-02` (80.0đ / L1) | 1.000 | 0.821 | 0.821 | 1.000 | 100.0% | 100.0% |
| | | Synonym Keyword | `JD-AI-03` (100.0đ / L1), `JD-AI-01` (85.7đ / L2), `JD-AI-02` (80.0đ / L1) | 1.000 | 0.821 | 0.821 | 1.000 | 100.0% | 100.0% |
| | | Pure Dense Embedding | `JD-AI-01` (80.0đ / L2), `JD-AI-02` (53.1đ / L1), `JD-AI-04` (35.6đ / L0) | 1.000 | 0.879 | 0.983 | 0.917 | 66.7% | 66.7% |
| | | **Semantic Hybrid** | `JD-AI-01` (85.0đ / L2), `JD-AI-02` (71.0đ / L1), `JD-AI-03` (62.0đ / L1) | **1.000** | **1.000** | **1.000** | **1.000** | **100.0%** | **100.0%** |
| **Q-06** | Fullstack Web | Exact Keyword | `JD-FS-03` (100.0đ / L1), `JD-FS-01` (90.0đ / L2), `JD-FS-02` (85.7đ / L1) | 1.000 | 0.821 | 0.838 | 1.000 | 100.0% | 75.0% |
| | | Synonym Keyword | `JD-FS-03` (100.0đ / L1), `JD-FS-01` (90.0đ / L2), `JD-FS-02` (85.7đ / L1) | 1.000 | 0.821 | 0.838 | 1.000 | 100.0% | 75.0% |
| | | Pure Dense Embedding | `JD-FS-01` (87.1đ / L2), `JD-FS-02` (72.5đ / L1), `JD-FS-03` (71.5đ / L1) | 1.000 | 1.000 | 0.990 | 0.950 | 100.0% | 75.0% |
| | | **Semantic Hybrid** | `JD-FS-01` (91.0đ / L2), `JD-FS-03` (88.0đ / L1), `JD-FS-02` (82.0đ / L1) | **1.000** | **1.000** | **1.000** | **1.000** | **100.0%** | **75.0%** |

---

## 4. PHÂN TÍCH CHUYÊN SÂU CÁC TÌNH HUỐNG THỰC NGHIỆM (DEEP-DIVE ANALYSIS)

### 4.1. Khắc phục bẫy độ phủ từ khóa bề mặt (Shallow Keyword Overlap) và thiên lệch kỹ năng phụ
Trong 3 truy vấn gồm **Q-03 (DevOps)**, **Q-05 (AI & Data Science)** và **Q-06 (Fullstack Web)**:
- **Baseline Từ khóa đảo ngược thứ tự Top 1:** Cả hai thuật toán Từ khóa (Exact và Synonym Keyword) tính điểm dựa trên tỷ lệ phần trăm các từ khóa kỹ thuật duy nhất của JD xuất hiện trong CV. Ở các vị trí phù hợp một phần (`L1`), tập từ khóa kỹ thuật yêu cầu thường ngắn và mang tính phổ quát (ví dụ: Linux, Git, Docker cơ bản), dẫn đến tỷ lệ bao phủ đạt $100\%$. Trong khi đó, các vị trí rất phù hợp thực chiến (`L2`) có danh sách yêu cầu công nghệ chuyên sâu phong phú hơn, khiến tỷ lệ bao phủ từ khóa chỉ đạt $85.7\% - 90.0\%$. Kết quả là Baseline từ khóa xếp nhầm việc làm `L1` lên trước việc làm `L2`, khiến `NDCG@3` chỉ đạt $0.821$.
- **Semantic Hybrid ưu tiên đúng năng lực cốt lõi:** Nhờ phân bổ trọng số kết hợp giữa mô hình vector ngữ nghĩa sâu (Dense Vector $45\%$) và bằng chứng kỹ năng thực chiến trong dự án (Evidence Score $45\%$), Semantic Hybrid đã nhận diện chính xác độ sâu kinh nghiệm thực tế, đẩy các vị trí `L2` (`JD-DO-01`, `JD-AI-01`, `JD-FS-01`) lên vị trí số 1 tuyệt đối. Nhờ đó, `NDCG@3` của Semantic Hybrid tại cả 3 truy vấn này đạt mức lý tưởng **1.000** (+21.8% so với từ khóa).

### 4.2. Khắc phục nhược điểm của Pure Dense Embedding bằng Luật Knockout Heuristics
- Khi chỉ sử dụng mô hình Vector nhúng thuần túy (**Pure Dense Embedding**), mô hình nơ-ron dễ bị ảnh hưởng bởi sự tương đồng về văn phong kỹ thuật tổng quát (General context similarity).
- Điển hình tại **Q-01** và **Q-05**: Pure Dense Embedding chấm điểm cho các công việc không liên quan (`L0`) ở mức khá cao ($55.91$ và $35.58$).
- **Semantic Hybrid** kích hoạt hệ thống **Knockout Heuristics**: Phát hiện ứng viên thiếu các bằng chứng kỹ năng cốt lõi bắt buộc, kích hoạt các mức chặn trần an toàn (Cap 25 khi không có kỹ năng nào, Cap 38 khi chỉ có $\le 1$ kỹ năng trên $\ge 3$ yêu cầu, Cap 40 khi chỉ liệt kê từ khóa mà thiếu dự án). Nhờ đó, điểm số của các JD lệch ngành được kéo giảm đáng kể so với Pure Dense Embedding.
- *Tuy nhiên, cơ chế này chưa bảo vệ tuyệt đối khỏi False Positive trong mọi trường hợp:* Như phân tích tại Q-01 bên dưới, nếu một JD không phù hợp vô tình chứa $\ge 2$ từ khóa phụ trợ, nó vẫn có thể thoát khỏi chốt chặn 1-evidence cap để đi vào nhánh tính điểm thông thường.

### 4.3. Phân tích trường hợp biên (Boundary Case & Trade-off) tại Q-01
- Tại truy vấn **Q-01 (Backend .NET)**, Baseline từ khóa đạt `NDCG@3 = 1.000`, trong khi Semantic Hybrid đạt `0.879`.
- **Phân tích cơ chế tính điểm thực tế từ mã nguồn (`candidate_job_matcher.py`):**
  - **Trường hợp `JD-NET-02` (Senior .NET Architect - `L1`):** JD yêu cầu 5 kỹ năng kỹ thuật (Microservices, Kubernetes, Redis, Clean Architecture, .NET). Hồ sơ ứng viên CV-NET-01 (2 năm kinh nghiệm) chỉ trùng khớp duy nhất 1 từ khóa (`.NET`). Do thỏa mãn điều kiện `total_req_count >= 3` và `len(matched_evidence) <= 1`, hệ thống kích hoạt **Quy tắc 1 (General 1-Evidence Cap)** và chặn trần điểm số tối đa ở mức **38 điểm**.
  - **Trường hợp `JD-NET-04` (Frontend Web - `L0`):** JD là vị trí Frontend (Vue.js/React), nhưng phần mô tả có câu *"xây dựng giao diện tương tác với các REST API backend"*. Bộ trích xuất từ khóa nhận diện cả `REST` và `API` thành 2 tokens kỹ thuật riêng biệt (`len(matched_evidence) == 2`). Luồng điều kiện diễn ra như sau:
    1. Có 2 bằng chứng kỹ thuật giúp `JD-NET-04` thoát khỏi chốt chặn **Quy tắc 1 (1-Evidence Cap $\le 38$)**.
    2. Trong phần mô tả kinh nghiệm của ứng viên có nhắc đến cụm *"xây dựng API cho các hệ thống doanh nghiệp"* nên từ khóa `API` được ghi nhận trong ngữ cảnh dự án (`len(proven_in_projects) >= 1`), giúp JD này tiếp tục không kích hoạt **Quy tắc 2 (Spam Cap $\le 40$ do thiếu dự án thực chiến)**.
    3. Tuy nhiên, do sự lệch mảng chuyên môn rõ rệt giữa Frontend và Backend nên hệ thống gắn cờ `role_mismatch = True`, khiến **Quy tắc 3 (Phù hợp cao)** bị loại trừ.
    4. Hệ quả là `JD-NET-04` chuyển tiếp xuống **Quy tắc 4 (Phù hợp một phần)**. Tại đây, công thức `base_score = int(round(semantic_sim * 45 + evidence_score * 45 + role_factor * 10))` tính ra **41 điểm** (nằm trong khoảng hợp lệ `[38, 62]`).
  - **Hệ quả đối với thứ tự xếp hạng:** Do danh sách chỉ có 6 JD, `JD-NET-04` (41 điểm) đứng trên `JD-NET-02` (38 điểm) và chiếm vị trí thứ 3 trong bảng xếp hạng, trực tiếp đẩy `JD-NET-02` ra khỏi Top 3.
  - **Ý nghĩa khoa học:** Trường hợp này cho thấy một giới hạn cụ thể của hệ thống trích xuất từ khóa: Việc tách cụm thuật ngữ (REST API thành REST và API) có thể tạo ra kẽ hở giúp một công việc lệch mảng vượt qua bộ lọc 1-evidence cap, dẫn đến trade-off làm giảm `NDCG@3` tại Q-01. Đây là bài học thực nghiệm quý giá để cải tiến bộ tokenizer và danh mục kỹ năng trong các phiên bản tiếp theo.

---

## 5. KIỂM ĐỊNH Ý NGHĨA THỐNG KÊ (STATISTICAL SIGNIFICANCE TESTS)

Thực hiện kiểm định giả thuyết cặp (**Paired t-test**) giữa thuật toán đề xuất **Semantic Hybrid** và 3 baseline đối chứng trên $N=6$ truy vấn:

| Cặp so sánh đối chứng | Chỉ số kiểm định | Giá trị t-statistic ($t$) | Giá trị p-value ($p$) | Nhận định thống kê |
|:---|:---:|:---:|:---:|:---|
| **Hybrid vs Exact Keyword** | NDCG@3 | 1.3252 | 0.2424 | Xu hướng cải thiện tích cực thứ tự Top 3 |
| **Hybrid vs Exact Keyword** | NDCG@5 | 2.0878 | 0.0912 | Xu hướng tiếp cận ngưỡng thăm dò ($p < 0.10$) |
| **Hybrid vs Synonym Keyword** | NDCG@3 | 1.3252 | 0.2424 | Xu hướng cải thiện tích cực thứ tự Top 3 |
| **Hybrid vs Synonym Keyword** | NDCG@5 | 2.0878 | 0.0912 | Xu hướng tiếp cận ngưỡng thăm dò ($p < 0.10$) |
| **Hybrid vs Pure Dense Embedding** | NDCG@3 | 1.2853 | 0.2550 | Cải thiện độ chính xác xếp hạng Top 3 |
| **Hybrid vs Pure Dense Embedding** | NDCG@5 | 1.8559 | 0.1226 | Ổn định ở Top 5 |
| **Hybrid vs Pure Dense Embedding** | MAP | 2.0515 | 0.0955 | Cải thiện ở ngưỡng thăm dò ($p < 0.10$) |

> [!IMPORTANT]
> **Giới hạn nghiên cứu & Tính thận trọng khoa học:**
> Do quy mô tập dữ liệu Pilot gồm $N=6$ truy vấn tình huống có chủ đích, các giá trị $p$-value (đặc biệt là các mức tiếp cận $p < 0.10$) **chỉ mang tính chất thăm dò phương pháp luận (Exploratory Analysis)** và chưa được hiệu chỉnh cho kiểm định bội (Multiple Hypothesis Testing). Kết quả này không được xem là bằng chứng xác nhận (Confirmatory Evidence) để suy rộng cho toàn bộ thị trường tuyển dụng.

---

## 6. KẾT LUẬN & ĐÓNG GÓP HỌC THUẬT

1. **Cải thiện chất lượng thứ tự xếp hạng (Ranking Order):** 
   Trên tập benchmark pilot, thuật toán **Semantic Hybrid** đạt **NDCG@3 = 0.9597** (tăng **+7.8%** so với từ khóa) và **NDCG@5 = 0.9944** (tăng **+9.2%** so với từ khóa). Kết quả này minh chứng năng lực của mô hình trong việc ưu tiên đưa các công việc phù hợp thực chiến (`L2`) lên đầu danh sách so với các baseline từ khóa.
2. **Ghi nhận khách quan sự đánh đổi (Trade-offs):**
   - Về chỉ số phân loại nhị phân tổng quát, Baseline từ khóa đạt MAP cao hơn ($0.9861$ so với $0.9722$), Precision@3 cao hơn ($94.4\%$ so với $88.9\%$) và Recall@3 cao hơn ($90.3\%$ so với $84.7\%$). Cả 4 phương pháp đều đạt MRR = 1.0000.
   - Nguyên nhân là do các thước đo nhị phân (coi mọi nhãn $\ge 1$ là liên quan bình đẳng) không phạt việc đảo lộn vị trí giữa một công việc rất phù hợp (`L2`) và một công việc chỉ phù hợp một phần (`L1`), trong khi NDCG phản ánh sát hơn mục tiêu xếp hạng theo mức độ phù hợp phân tầng.
3. **Giá trị phục vụ Khóa luận tốt nghiệp:**
   Nghiên cứu cung cấp bộ số liệu đo lường thực nghiệm có thể tái lập, phân tích rõ ràng cả ưu điểm về thứ tự xếp hạng lẫn sự đánh đổi về chỉ số nhị phân, là minh chứng khoa học khách quan và trung thực cho Chương Thực nghiệm & Đánh giá của đề tài SmartCV.
