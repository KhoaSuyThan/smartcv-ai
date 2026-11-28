# BÁO CÁO KẾT QUẢ THỰC NGHIỆM RQ1 — ĐÁNH GIÁ XẾP HẠNG CV–JD (`SmartCV-Rank-v2.0`)

**Ngày lập:** `28/11/2026`  
**Trạng thái:** **HOÀN TẤT 100% CHÍNH THỨC** — Đã khóa Chuẩn vàng 2 chuyên gia + phân xử 114 ca bất đồng (`Data/nckh/ranking_dataset_v2_600.json`, SHA-256 `9788bc64...dae1a27f`) và đánh giá đủ **8 phương pháp** + **5 cấu hình Ablation** trên **50 truy vấn CV × 12 JD = 600 cặp**.

---

## 1. Độ tin cậy Bộ dữ liệu Chuẩn vàng (`600` cặp)

Nguồn: `tests/compute_ranking_kappa_v2.py` (chấm mù độc lập 3 mức `0/1/2` giữa 2 thành viên và phân xử 114 dòng bất đồng tại `Data/nckh/annotation_v2/ranking_disagreements_to_adjudicate.csv`):

| Chỉ số kiểm định | Giá trị thực đo |
| :--- | :---: |
| **Quadratic Weighted Kappa ($\kappa_w$)** | **`0.8661`** *(mức Rất tốt / Almost Perfect)* |
| **Cohen's Kappa ($\kappa$)** | `0.7031` |
| **Raw Agreement** | `81.0%` (`486 / 600` cặp) |
| **Adjacent Agreement ($\|\Delta\| \le 1$)** | `99.67%` |
| **Bất đồng cực đoan (`0` vs `2`)** | `2` cặp |

---

## 2. Kết quả Đối chứng 8 Phương pháp Xếp hạng (`50` queries / `600` pairs)

Nguồn số liệu: `tests/results_rq1_ranking_v2.json`.

| Phương pháp | **NDCG@3** | **NDCG@5** | **MRR** | **MAP** | **P@3** | **R@5** |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| `BL1_Exact_Keyword` | `0.5257` | `0.6157` | `0.7835` | `0.7760` | `0.7067` | `0.5642` |
| `BL2_Synonym_Keyword` | `0.5325` | `0.6203` | `0.8019` | `0.7812` | `0.7200` | `0.5655` |
| `BL3_Okapi_BM25` | `0.5073` | `0.5546` | `0.7883` | `0.7224` | `0.6467` | `0.4823` |
| `BL4_Dense_MiniLM` | `0.6663` | `0.7060` | `0.8550` | `0.8131` | `0.7733` | `0.5844` |
| `BL5_Dense_multilingual_e5_small` | `0.6452` | `0.6971` | **`0.8850`** | `0.8269` | `0.8067` | `0.5933` |
| `BL6_RRF_BM25_MiniLM` | **`0.6855`** | **`0.7131`** | `0.8783` | `0.8234` | **`0.8333`** | `0.5983` |
| `BL7_Hybrid_v2_0` | `0.5781` | `0.6442` | `0.8269` | `0.7970` | `0.7467` | `0.5707` |
| **`Proposed_Hybrid_v2_1`** | `0.6339` | `0.6961` | `0.8767` | **`0.8316`** | `0.8067` | **`0.5995`** |

### Kiểm định Ý nghĩa Thống kê (`Proposed_Hybrid_v2_1` vs Baselines)

- **Vượt có ý nghĩa thống kê ($p < 0.05$ trên cả Paired $t$-test & Wilcoxon):**
  - `vs BL1_Exact_Keyword`: `NDCG@3` `+0.1082` ($p=0.0035$), `NDCG@5` `+0.0803` ($p=0.0014$), `MRR` `+0.0931` ($p=0.0312$), `MAP` `+0.0556` ($p=0.0024$).
  - `vs BL2_Synonym_Keyword`: `NDCG@3` `+0.1014` ($p=0.0038$), `NDCG@5` `+0.0758` ($p=0.0015$), `MAP` `+0.0504` ($p=0.0041$).
  - `vs BL3_Okapi_BM25`: `NDCG@3` `+0.1267` ($p=0.0057$), `NDCG@5` `+0.1415` ($p=0.0016$), `MAP` `+0.1092` ($p=0.00019$).
  - `vs BL7_Hybrid_v2_0`: `NDCG@3` **`+0.0558`** ($p=0.0463$ / Wilcoxon $p=0.0426$).
- **So với Dense/RRF thuần túy (`BL4`, `BL5`, `BL6`):** Khác biệt trên `NDCG@3`, `NDCG@5`, `MRR`, `MAP` đều **không có ý nghĩa thống kê** ($p > 0.16$), trong đó `Proposed_Hybrid_v2_1` dẫn đầu toàn bảng về **`MAP = 0.8316`** và **`R@5 = 0.5995`**, còn `BL6_RRF_BM25_MiniLM` đạt cao nhất ở `NDCG@3 = 0.6855` và `P@3 = 0.8333`.

---

## 3. Nghiên cứu Thành phần (Ablation Study — 5 Cấu hình)

Nguồn số liệu: `tests/results_rq1_ablation.json`.

| Cấu hình Ablation | **MRR** | **NDCG@3** | **NDCG@5** | **MAP** | **P@3** | **R@5** | $\Delta \text{NDCG@3}$ (`Full - Ablated`) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **`Full_v2_1`** | `0.8767` | `0.6339` | `0.6961` | `0.8316` | `0.8067` | `0.5995` | `—` |
| `wo_Knockout_Rules` | `0.9067` | `0.6516` | `0.7061` | `0.8455` | `0.8067` | `0.6178` | `-0.0176` ($p=0.3955$, NS) |
| `wo_Project_Evidence` | **`0.9300`** | **`0.6775`** | **`0.7188`** | **`0.8561`** | **`0.8267`** | `0.6166` | `-0.0435` (Paired $t$ $p=0.0332$) |
| `wo_Role_Alignment` | `0.8733` | `0.6280` | `0.6914` | `0.8280` | `0.8000` | `0.5961` | `+0.0059` ($p=0.3222$, NS) |
| `wo_Longest_Match_Tokenizer` | `0.8269` | `0.5781` | `0.6442` | `0.7970` | `0.7467` | `0.5707` | **`+0.0558`** ($p=0.0463$, S) |

---

## 4. Nhận định Khoa học Trung thực từ Thực nghiệm `RQ1`

1. **Longest-Match Tokenizer là đóng góp kỹ thuật vững chắc nhất của `v2.1`:** Khi tắt Longest-Match Tokenizer (quay về `BL7_Hybrid_v2_0`), `NDCG@3` giảm có ý nghĩa thống kê `-0.0558` ($p=0.0463$), `NDCG@5` giảm `-0.0519` ($p=0.0328$), `MAP` giảm `-0.0346` ($p=0.0169$), khẳng định tách token kỹ năng ghép (như `C#`, `.NET Core`, `ASP.NET`) giúp sửa trực tiếp điểm mù từ vựng của `v2.0`.
2. **Hạn chế của Luật phạt cứng (`Project_Evidence` & `Knockout_Rules`) trên tập Hard-Negative:** Việc bỏ `Project_Evidence` giúp `NDCG@3` tăng lên `0.6775` (tiệm cận `BL6_RRF_BM25_MiniLM = 0.6855`) và bỏ `Knockout_Rules` nâng `NDCG@3` lên `0.6516`. Nguyên nhân: nhiều CV sinh viên thực tế viết gọn phần dự án hoặc thiếu từ khóa điều kiện cứng trong JD, khiến hệ số phạt rule đẩy một số cặp phù hợp (`label=1, 2`) xuống dưới ngưỡng `Top-3`, là phát hiện quan trọng để hiệu chỉnh trọng số mềm ở hướng phát triển tiếp theo.
