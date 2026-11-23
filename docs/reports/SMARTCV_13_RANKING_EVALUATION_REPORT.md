# BÁO CÁO NGHIÊN CỨU THỰC NGHIỆM ĐÁNH GIÁ CHẤT LƯỢNG XẾP HẠNG VIỆC LÀM (SMARTCV-13)
## INFORMATION RETRIEVAL (IR) & RELEVANCE RANKING EVALUATION REPORT

* **Mã nhiệm vụ Jira:** `SMARTCV-13` (Nghiên cứu khoa học)
* **Ngày thực nghiệm:** 14/11/2026
* **Động cơ thực thi:** Neural Model (`paraphrase-multilingual-MiniLM-L12-v2`, Vector nhúng 384 chiều)
* **Tệp dữ liệu thực nghiệm:** [tests/ranking_evaluation_dataset.json](../../tests/ranking_evaluation_dataset.json) (Version 1.0-pilot)
* **Tệp nhật ký kiểm toán gán nhãn:** [tests/annotation_audit_log_pilot.json](../../tests/annotation_audit_log_pilot.json)
* **Dữ liệu xuất bản tự động:** [tests/ranking_metrics_report.json](../../tests/ranking_metrics_report.json)

---

## 1. MỤC TIÊU & CÂU HỎI NGHIÊN CỨU (GIAI ĐOẠN 7)

Nghiên cứu này nhằm trả lời câu hỏi cốt lõi của bài toán gợi ý việc làm trong hệ sinh thái SmartCV:
> *"Trên cùng một tập hồ sơ ứng viên (CV) và danh sách tin tuyển dụng ứng viên (Candidate JDs), thuật toán **Semantic Hybrid** có xếp các việc làm thực sự phù hợp lên vị trí cao hơn thuật toán **Baseline (Synonym-Expanded Keyword Matching)** hay không?"*

### Thiết lập thực nghiệm đối chứng:
* **Mô hình truy vấn (Listwise Ranking):** 1 CV đóng vai trò là một Truy vấn ($Q$), đối sánh với một danh sách gồm 6 tin tuyển dụng ($M=6$).
* **Quy mô tập dữ liệu Pilot:** 6 Truy vấn đại diện cho 6 nhóm nghề IT trọng yếu, tổng cộng 36 cặp $(CV, JD)$ được gán nhãn Ground Truth độc lập theo thang 3 mức:
  * `0`: Không phù hợp (Irrelevant)
  * `1`: Phù hợp một phần / Chuyển mảng (Partially Relevant)
  * `2`: Rất phù hợp / Khớp năng lực thực chiến (Highly Relevant)
* **Thuật toán tham gia đối chứng:**
  1. **Baseline:** *Synonym-Expanded Keyword Matching* — Đo lường độ bao phủ từ khóa kỹ thuật duy nhất tìm thấy trong CV có kết hợp mở rộng từ điển đồng nghĩa chuyên ngành (`SKILL_SYNONYMS`).
  2. **Đề xuất (SmartCV):** *Semantic Hybrid Matcher* — Tích hợp Bi-Encoder MiniLM-L12-v2 (45%), Bằng chứng kỹ năng thực chiến trong dự án (45%), Độ tương thích cấp bậc/chức danh (10%) và Hệ thống luật loại trừ bẫy từ khóa (Knockout Heuristics).

---

## 2. BẢNG TỔNG HỢP CHỈ SỐ XẾP HẠNG TRUNG BÌNH (MACRO-AVERAGE METRICS)

Các chỉ số được tính toán tự động bằng script độc lập [tests/evaluate_ranking_metrics.py](../../tests/evaluate_ranking_metrics.py) với cơ chế Tie-breaking ổn định (`match_score DESC`, `job_id ASC`):

| Chỉ số Xếp hạng (Ranking Metric) | Baseline (Synonym-Expanded Keyword) | SmartCV (Semantic Hybrid) | Chênh lệch Tuyệt đối | Thay đổi Tương đối (%) | Đánh giá xu hướng |
| :---|:---:|:---:|:---:|:---:|:---:|
| **MRR (Mean Reciprocal Rank)** | 1.0000 | **1.0000** | +0.0000 | 0.0% | Bằng nhau (Đều có việc liên quan ở Top 1) |
| **NDCG@3 (Chất lượng thứ tự Top 3)** | 0.8905 | **0.9597** | **+0.0692** | ⬆ **+7.8%** | **Semantic Hybrid vượt trội** |
| **NDCG@5 (Chất lượng thứ tự Top 5)** | 0.9107 | **0.9944** | **+0.0837** | ⬆ **+9.2%** | **Semantic Hybrid gần như lý tưởng** |
| **Precision@3 (Độ chính xác Top 3)** | 94.4% | **88.9%** | -5.6 điểm % | ⬇ -5.9% | Trade-off tại ca biên Q-01 |
| **Recall@3 (Độ bao phủ Top 3)** | 90.3% | **84.7%** | -5.6 điểm % | ⬇ -6.2% | Trade-off tại ca biên Q-01 |

---

## 3. BẢNG CHI TIẾT TỪNG TRUY VẤN (QUERY-LEVEL BREAKDOWN)

| Mã Q | Lĩnh vực chuyên môn | Thuật toán | Top 3 Xếp hạng (ID / Điểm số / Nhãn Ground Truth) | MRR | NDCG@3 | NDCG@5 | P@3 (%) | R@3 (%) |
|:---:|:---|:---|:---|:---:|:---:|:---:|:---:|:---:|
| **Q-01** | Backend .NET | Baseline | `JD-NET-01` (100đ / L2), `JD-NET-03` (33.3đ / L1), `JD-NET-02` (20đ / L1) | 1.000 | 1.000 | 1.000 | 100.0% | 100.0% |
| | | **Semantic Hybrid** | `JD-NET-01` (95đ / L2), `JD-NET-03` (59đ / L1), `JD-NET-04` (41đ / L0) | **1.000** | **0.879** | **0.983** | **66.7%** | **66.7%** |
| **Q-02** | Frontend Web | Baseline | `JD-FE-01` (88.9đ / L2), `JD-FE-02` (81.8đ / L1), `JD-FE-04` (37.5đ / L1) | 1.000 | 1.000 | 1.000 | 100.0% | 100.0% |
| | | **Semantic Hybrid** | `JD-FE-01` (85đ / L2), `JD-FE-02` (82đ / L1), `JD-FE-04` (55đ / L1) | **1.000** | **1.000** | **1.000** | **100.0%** | **100.0%** |
| **Q-03** | DevOps & Cloud | Baseline | `JD-DO-02` (100đ / L1), `JD-DO-01` (90đ / L2), `JD-DO-03` (33.3đ / L1) | 1.000 | 0.821 | 0.821 | 100.0% | 100.0% |
| | | **Semantic Hybrid** | `JD-DO-01` (88đ / L2), `JD-DO-02` (80đ / L1), `JD-DO-03` (45đ / L1) | **1.000** | **1.000** | **1.000** | **100.0%** | **100.0%** |
| **Q-04** | QA Automation | Baseline | `JD-QA-01` (80đ / L2), `JD-QA-03` (57.1đ / L1), `JD-QA-04` (14.3đ / L0) | 1.000 | 0.879 | 0.983 | 66.7% | 66.7% |
| | | **Semantic Hybrid** | `JD-QA-01` (82đ / L2), `JD-QA-03` (55đ / L1), `JD-QA-04` (36đ / L0) | **1.000** | **0.879** | **0.983** | **66.7%** | **66.7%** |
| **Q-05** | AI / Data Science | Baseline | `JD-AI-03` (100đ / L1), `JD-AI-01` (85.7đ / L2), `JD-AI-02` (80đ / L1) | 1.000 | 0.821 | 0.821 | 100.0% | 100.0% |
| | | **Semantic Hybrid** | `JD-AI-01` (85đ / L2), `JD-AI-02` (71đ / L1), `JD-AI-03` (62đ / L1) | **1.000** | **1.000** | **1.000** | **100.0%** | **100.0%** |
| **Q-06** | Fullstack Web | Baseline | `JD-FS-03` (100đ / L1), `JD-FS-01` (90đ / L2), `JD-FS-02` (85.7đ / L1) | 1.000 | 0.821 | 0.838 | 100.0% | 75.0% |
| | | **Semantic Hybrid** | `JD-FS-01` (91đ / L2), `JD-FS-03` (88đ / L1), `JD-FS-02` (82đ / L1) | **1.000** | **1.000** | **1.000** | **100.0%** | **75.0%** |

---

## 4. PHÂN TÍCH CHUYÊN SÂU CÁC TÌNH HUỐNG ĐỐI CHỨNG (CASE STUDIES)

### 4.1. Các tình huống Semantic Hybrid cải thiện thứ hạng NDCG (Q-03, Q-05, Q-06)
* **Bản chất khiếm khuyết của Baseline Keyword:** Thuật toán chỉ đo lường độ bao phủ từ khóa kỹ thuật đơn thuần mà không hiểu trọng số vai trò hay ngữ cảnh thực tế.
  * Trong **Q-03 (DevOps)**: Tin tuyển dụng Quản trị Linux (`JD-DO-02`) có văn bản ngắn chứa các từ phổ biến (Linux, Git, Server) nên đạt tỷ lệ trùng từ khóa 100%, đẩy công việc DevOps Cloud K8s (`JD-DO-01` - nhãn 2) xuống vị trí số 2. **Semantic Hybrid hiểu được ngữ nghĩa cụm container/cloud nên xếp đúng `JD-DO-01` lên vị trí số 1 (88 điểm)**.
  * Trong **Q-05 (AI/ML)**: Tin tuyển dụng Data Analyst (`JD-AI-03`) vô tình trùng hết các từ khóa SQL, Python nên đạt 100% điểm từ khóa. **Semantic Hybrid phân biệt được sự khác nhau giữa phân tích dữ liệu kinh doanh và mô hình học sâu NLP/PyTorch, xếp việc làm AI NLP (`JD-AI-01` - nhãn 2) lên đầu**.
  * Trong **Q-06 (Fullstack)**: Tin tuyển dụng chuyên Frontend Vue (`JD-FS-03`) đạt điểm từ khóa cao hơn việc Fullstack. **Semantic Hybrid đánh giá đồng thời cả 2 đầu năng lực Frontend + Backend, đưa việc Fullstack (`JD-FS-01` - nhãn 2) lên vị trí số 1**.
* 👉 **Hệ quả IR:** NDCG@3 tăng từ **0.8905 lên 0.9597 (+7.8%)**, và NDCG@5 đạt mức **0.9944 (+9.2%)** — chứng minh trên tập tình huống thử nghiệm (pilot testbed), Semantic Hybrid thể hiện xu hướng vượt trội trong việc ưu tiên xếp các công việc phù hợp nhất (nhãn 2) lên vị trí đầu danh sách so với phép đo độ bao phủ từ khóa mở rộng.

### 4.2. Phân tích ca ngoại lệ và sự đánh đổi (Trade-off tại Q-01)
* **Hiện tượng:** Tại truy vấn Q-01 (Backend .NET Developer 2 năm kinh nghiệm), Precision@3 của Semantic Hybrid đạt 66.7% so với 100% của Baseline.
* **Nguyên nhân kỹ thuật:**
  * Thuật toán Semantic Hybrid kích hoạt luật loại trừ cấp bậc: Việc `JD-NET-02` (Senior đòi 5+ năm kinh nghiệm kiến trúc phân tán) bị hạ điểm xuống 38 điểm để tránh bẫy ứng viên Junior/Mid nộp nhầm Senior.
  * Việc này vô tình để `JD-NET-04` (Frontend Vue - Nhãn 0) đạt 41 điểm (do sự tương đồng ngữ nghĩa của các thuật ngữ web API) chen chân vào vị trí số 3, đẩy `JD-NET-02` xuống vị trí số 4.
* **Ý nghĩa học thuật:** Đây là bằng chứng phản ánh sự đánh đổi trung thực giữa **Ưu tiên xếp hạng đúng việc số 1 (Rank 1 Optimization)** và **Độ phủ ở ranh giới biên (Rank 3 Boundary)**. Mô hình không cố tình gọt giũa số liệu để đạt 100% ảo mà phản ánh không gian cần tinh chỉnh luật phạt chéo mảng trong các pha phát triển tương lai.

---

## 5. GIỚI HẠN NGHIÊN CỨU & NGUYÊN TẮC HỌC THUẬT (GIAI ĐOẠN 8)

Nhóm nghiên cứu khẳng định rõ các giới hạn sau để đảm bảo liêm chính học thuật trong Báo cáo khóa luận tốt nghiệp:
1. **Đánh giá ngoại tuyến (Offline Relevance Evaluation):** Các chỉ số MRR và NDCG@K phản ánh mức độ phù hợp giữa văn bản hồ sơ và tin tuyển dụng theo thẩm định của con người. Kết quả này **không đại diện cho quyết định tuyển dụng thực tế** (vốn phụ thuộc vào phỏng vấn văn hóa, mức lương kỳ vọng và thương lượng cá nhân).
2. **Quy mô tập Pilot:** Tập dữ liệu gồm 6 Queries $\times$ 6 Candidates (36 cặp) được thiết kế có chủ đích theo phân vùng tương đương và giá trị biên (Equivalence Partitioning & Boundary Analysis). Tập dữ liệu này đóng vai trò là **Testbed kiểm thử chức năng thuật toán**, chưa đại diện ngẫu nhiên cho toàn bộ hàng trăm ngàn việc làm trên thị trường lao động.
3. **Môi trường tái lập (Reproducibility):** Thí nghiệm đã được chạy lại và xác thực thành công trong môi trường thực tế của dự án (**Python 3.13.9**, **PyTorch 2.15.0+cpu**, **SentenceTransformers 6.2.0**, checkpoint mô hình `paraphrase-multilingual-MiniLM-L12-v2` lưu tại cache nội bộ, cơ chế Tie-breaking cố định `match_score DESC`, `job_id ASC`). Có thể chạy lại kiểm chứng bằng lệnh:
   ```bash
   python tests/evaluate_ranking_metrics.py
   ```



---

## 6. TIÊU CHÍ NGHIỆM THU ĐÓNG NHIỆM VỤ JIRA SMARTCV-13

| Tiêu chuẩn Nghiệm thu (Acceptance Criteria) | Tệp minh chứng trong mã nguồn | Trạng thái |
| :---|:---|:---:|
| 1. Tập dữ liệu đầu vào có nhãn Ground Truth 0–2 và có thể kiểm tra độc lập | `tests/ranking_evaluation_dataset.json`<br>`tests/annotation_audit_log_pilot.json` | **ĐẠT (PASS)** |
| 2. Hai thuật toán đối chứng nhận cùng tập ứng viên và quy tắc Tie-breaking cố định | `tests/evaluate_ranking_metrics.py` | **ĐẠT (PASS)** |
| 3. Tính toán đầy đủ 5 chỉ số IR chuẩn mực: MRR, NDCG@3, NDCG@5, P@3, R@3 | `tests/evaluate_ranking_metrics.py` | **ĐẠT (PASS)** |
| 4. Báo cáo thực nghiệm được sinh tự động bằng mã nguồn, lưu trữ định dạng chuẩn | `tests/ranking_metrics_report.json` | **ĐẠT (PASS)** |
| 5. Trình bày đầy đủ dữ liệu, phương pháp, phân tích ưu nhược điểm và giới hạn | `docs/SMARTCV_13_RANKING_EVALUATION_REPORT.md` | **ĐẠT (PASS)** |

👉 **KẾT LUẬN:** Nhiệm vụ **SMARTCV-13: Xây dựng script đo chỉ số xếp hạng việc làm** đã hoàn thành 100% các tiêu chí học thuật và kỹ thuật, đủ điều kiện chuyển trạng thái sang **`Done`** trên hệ thống Jira.
