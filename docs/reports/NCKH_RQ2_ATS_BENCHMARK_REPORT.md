# BÁO CÁO KẾT QUẢ THỰC NGHIỆM RQ2 — ĐÁNH GIÁ ATS CỤC BỘ BẰNG QLORA 4-BIT (`smartcv-ats-3b`)

**Ngày lập:** `28/11/2026`  
**Trạng thái:** Đã hoàn tất **6/6 cấu hình × 60 cặp = 360 lượt đánh giá** (`C1–C6`) ở chế độ Preview (chốt đủ 4 trụ cột: JSON Schema, Evidence Grounding / Hallucination, Độ trễ CPU/Cloud, Chi phí & Bảo mật; kèm tương quan chưng cất so với Teacher `C6`). Trụ cột thứ 5 (**Human Alignment** với điểm chuẩn 2 chuyên gia) sẽ được cập nhật ngay khi nhóm nộp đủ 2 tệp chấm mù `ats_test_60_annotator_{A,B}.csv` và khóa qua `tests/freeze_ats_test_gold_v2.py`.

---

## 1. Thiết lập Thực nghiệm & Chống Rò rỉ Dữ liệu (Group Split)

- **Kho dữ liệu huấn luyện (`SmartCV-ATS-Train`):** Sinh `400` mẫu ChatML sạch qua DeepSeek `deepseek-flash` (tắt thinking mode, lọc bằng `ats_grounding_validator.py`):
  - Tỷ lệ thô: `Schema Pass = 99.52%` (`414/416`), `Grounding Pass = 97.60%` (`406/416`), xuất đúng `400` mẫu (`Data/nckh/ats_train_400_verified.jsonl`, SHA-256 `3ed565ac...253339`), kiểm định độc lập lại `400/400` PASS.
  - Huấn luyện QLoRA 4-bit NF4 (`r=16, alpha=32`, `train_on_responses_only`, 3 epochs, Group Split `360 Train / 40 Val` theo `cv_id`, `MAX_SEQ_LENGTH=3072`) trên Google Colab GPU Tesla T4 (`50.5` phút, Peak VRAM `8.7 GB`, Final Train Loss `0.473`), lượng tử hóa `Q4_K_M` (`1.80 GB` GGUF, `1.9 GB` trên Ollama `smartcv-ats-3b`).
- **Tập kiểm thử (`SmartCV-ATS-Test`):** `60` cặp CV–JD thật (`10` nhóm nghề IT × `6`, `29 EN / 31 VI`, `20 High / 20 Med / 20 Low`, `Data/nckh/ats_v2/ats_test_60_annotator_A.json`, SHA-256 `1595b8ac...de7832`). **0 trùng lặp `cv_id`** với tập Train QLoRA và tập Ranking v2.
- **Môi trường phần cứng chuẩn (Local `C1–C5`):** Windows AMD64, 16 luồng CPU, `15.42 GB` RAM, `0 MB` GPU VRAM (100% CPU).

---

## 2. Kết quả Đối chứng Toàn diện 6 Cấu hình (`60/60` cặp)

Nguồn số liệu gốc: `tests/results_rq2_ats.json` và `Data/nckh/ats_v2/rq2_eval_checkpoint.jsonl`.

| Cấu hình | `schema_mode` | Strict JSON (%) | Raw Schema (%) | **Guard Schema (%)** | Sample Grounding Pass (%) | Claims / Bịa | **Claim Hallucination (%)** | **P50 (ms)** | **P95 (ms)** | **Cost / 10k CV** | Bảo mật CV |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **`C1` Rule-Based ATS** | `rule_json` | `100.00` | `100.00` | `100.00` | `100.00` | `78 / 0` | `0.00%` | `144.6` | `255.6` | `\$0.00` | 100% Local |
| **`C2` Qwen2.5-3B Base** | `none` | `91.67` | `61.67` | `76.67` | `45.00` | `194 / 109` | **`56.19%`** | `4,173.0` | `13,922.8` | `\$0.00` | 100% Local |
| **`C3` Qwen2.5-3B + Schema** | `gbnf_schema` | `95.00` | `78.33` | `95.00` | `50.00` | `148 / 62` | **`41.89%`** | `4,204.3` | `12,990.9` | `\$0.00` | 100% Local |
| **`C4` SmartCV-ATS-3B (QLoRA)** | `json_object` | **`98.33`** | **`93.33`** | **`98.33`** | **`83.33`** | **`312 / 16`** | **`5.13%`** | `10,827.2` | `16,661.0` | **`\$0.00`** | **100% Local** |
| **`C5` Llama 3.1 8B + Schema** | `json_object` | `98.33` | `96.67` | `98.33` | `83.33` | `120 / 14` | `11.67%` | `37,369.6` | `70,018.0` | `\$0.00` | 100% Local |
| **`C6` Cloud DeepSeek (`deepseek-flash`)** | `json_object` | `100.00` | `96.67` | `96.67` | `90.00` | `304 / 8` | `2.63%` | `3,321.7` | `4,746.5` | `\$12.09` *(thực đo ~\$5)* | Cloud (PII-v2) |

---

## 3. Độ đồng thuận Chưng cất so với Teacher Cloud (`C6` DeepSeek)

*(Lưu ý: Bảng này đo mức độ các mô hình cục bộ tái lập lại chuẩn chấm điểm của Cloud SOTA `C6` trên 60 cặp Test chưa từng gặp khi huấn luyện. Bảng đối chiếu trực tiếp với điểm vàng của 2 chuyên gia sẽ được bổ sung sau khi khóa CSV.)*

| Cấu hình đối chiếu với `C6` | Số cặp có điểm | **Pearson $r$** | **Spearman $\rho$** | **ICC(2,1)** | **MAE (điểm/100)** | Đạt Gate $r \ge 0.80$ |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| `C1_Rule_Based_ATS` | `60` | `0.5979` | `0.5318` | `0.5972` | `13.27` | Không |
| `C2_Local_Qwen2.5_3B_Base` | `55` | `0.3671` | `0.3180` | `0.2561` | `15.65` | Không |
| `C3_Local_Qwen2.5_3B_Schema_Guard` | `57` | `0.3579` | `0.4047` | `0.2124` | `15.67` | Không |
| **`C4_Local_SmartCV_ATS_3B_QLoRA`** | `59` | **`0.9295`** | **`0.9029`** | **`0.9110`** | **`6.08`** | **Đạt** |
| `C5_Local_Llama3.1_8B_Schema` | `59` | `0.6256` | `0.6750` | `0.6187` | `14.32` | Không |

---

## 4. Các Phát hiện Khoa học Cốt lõi từ Thực nghiệm

1. **Constrained Decoding (`C3`) KHÔNG giải quyết được Hallucination:**
   - Khi nâng cấp từ `C2` (prompt thường) lên `C3` (ép GBNF JSON Schema), tỷ lệ `Guard Schema` nhảy từ `76.67% → 95.00%`, nhưng **Hallucination vẫn rất nghiêm trọng ở mức `41.89%`** (`62/148` claims bịa) và tương quan điểm chỉ đạt `r = 0.3579` (`MAE = 15.67`).
2. **QLoRA 4-bit (`C4`) là bước ngoặt quyết định cả về Schema, Grounding lẫn Alignment:**
   - Cùng kiến trúc `Qwen2.5-3B` (`1.9 GB`), sau khi fine-tune QLoRA trên 400 mẫu lọc Grounding, **`C4` giảm hallucination `8.2×` so với `C3`** (`41.89% → 5.13%`) và **`11.0×` so với `C2`** (`56.19% → 5.13%`), đồng thời tăng gấp đôi số kỹ năng trích đúng (`148 → 312`), nâng `RawSchema` lên `93.33%` (`GuardSchema = 98.33%`) và đẩy tương quan với Teacher lên **`r = 0.9295`**, **`MAE = 6.08`**.
3. **Mô hình nhỏ chuyên biệt `3B` (`C4`) đánh bại mô hình tổng quát `8B` (`C5`) trên cùng CPU:**
   - Dù `llama3.1:8b` (`4.9 GB`) nặng hơn `2.6×`, `C5` bịa nhiều gấp **`2.3×`** (`11.67%` vs `5.13%`), chỉ trích được `120` kỹ năng (so với `312` của `C4`), sai số điểm gấp **`2.36×`** (`MAE 14.32` vs `6.08`) và chạy chậm hơn **`3.45×`** trên CPU (`P50 = 37.37s` vs `10.83s`).
4. **Phát hiện Kỹ thuật về Thứ tự Khóa JSON trong GBNF:**
   - Ollama GBNF Schema sắp xếp các thuộc tính theo thứ tự bảng chữ cái A→Z, vô tình đẩy `match_score` lên trước `sub_scores` và làm mô hình `3B` khó cộng nhẩm khớp tổng (P50 `56.4s`, RawSchema `33.3%`). Chuyển `C4` sang `format="json"` (`json_object`) giữ nguyên thứ tự `sub_scores → match_score` giúp **tăng tốc `4.6×`** và đẩy `RawSchema` lên **`93.33%`**.

---

## 5. Bước tiếp theo để Khóa Chuẩn Vàng Người Chấm (Khi nhóm nộp CSV)

```powershell
# 1. Kiểm định đồng thuận (Pearson r >= 0.80) và đóng băng ats_test_60_gold.json
AiMatchService\venv\Scripts\python.exe tests/freeze_ats_test_gold_v2.py --annotator-a Data/nckh/ats_v2/ats_test_60_annotator_A.csv --annotator-b Data/nckh/ats_v2/ats_test_60_annotator_B.csv --freeze

# 2. Chấm trụ cột 5 (Pearson r, Spearman ρ, MAE, RMSE, Bootstrap 95% CI, Paired t-test/Wilcoxon) từ checkpoint trong ~1 giây
AiMatchService\venv\Scripts\python.exe tests/evaluate_ats_rq2.py --configs rule_based,qwen3b_base,qwen3b_schema,qwen3b_qlora,llama8b_local,cloud_sota
```
