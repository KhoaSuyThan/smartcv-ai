# KẾ HOẠCH CHI TIẾT THỰC NGHIỆM BENCHMARK 60 CẶP TEST — RQ2 (SMARTCV NCKH)

**Mã hạng mục:** `RQ2-BENCH-60` (tiếp nối `SMARTCV-62`)  
**Tập dữ liệu đánh giá:** `SmartCV-ATS-Test` — 60 cặp CV–JD chấm mù (`0` trùng `cv_id` với 400 mẫu Train QLoRA và 50 CV Ranking v2)  
**Đối tượng so sánh:** 6 cấu hình ATS (`C1` → `C6`) trên cùng 1 máy chủ chuẩn để đồng nhất số đo độ trễ (`Latency P50/P95`) và chi phí.

---

## 1. Mục tiêu & Nguyên tắc Khoa học

1. **Chạy trước phần suy luận (Inference) của cả 6 cấu hình trên 60 cặp (`6 × 60 = 360` lượt chấm)** và lưu toàn bộ đầu ra thô + kết quả kiểm định vào checkpoint duy nhất: `Data/nckh/ats_v2/rq2_eval_checkpoint.jsonl`.
2. **Tách rời bước Chạy mô hình và bước Khóa chuẩn vàng người chấm:**
   - Hiện `Data/nckh/ats_test_60_gold.json` chưa có (đang chờ 2 thành viên chấm xong `ats_test_60_annotator_{A,B}.csv`).
   - Ngay sau khi chạy xong 360 lượt chấm, ta **có ngay** 4 trụ cột kết quả chính thức:
     - (1) **JSON Schema Compliance** (`Strict JSON %`, `Raw Schema %`, `Post-Guardrail Schema %`),
     - (2) **Evidence Grounding / Anti-Hallucination** (`Claim-level Hallucination %`, `Grounding Pass %`),
     - (3) **Latency** (`P50 / P95 / Mean ms`),
     - (4) **Economics & Privacy** (`Cost / 10.000 CV`, `Zero-Data-Egress`).
   - Khi 2 thành viên nộp xong 60 cặp CSV → khóa chuẩn vàng bằng `tests/freeze_ats_test_gold_v2.py` ($r \ge 0.80$) → chạy lại `evaluate_ats_rq2.py` đọc trực tiếp từ checkpoint để tính ngay trụ cột (5) **Human Alignment** (`Pearson r`, `Spearman ρ`, `MAE`, `RMSE`, Bootstrap 95% CI, Paired $t$-test / Wilcoxon) trong **~1 giây** mà **không cần chạy lại Ollama/DeepSeek**.
3. **Đồng nhất phần cứng đo Latency:** Chạy toàn bộ `C1–C5` trên **cùng 1 máy tính** (Windows AMD64, 16 luồng CPU, 15.42 GB RAM, 0 MB VRAM) để cột `P50/P95` giữa `3B` và `8B` có giá trị so sánh khoa học tuyệt đối.

---

## 2. Phát hiện Kỹ thuật từ Smoke Test cần xử lý TRƯỚC khi chạy 60 cặp

Qua lần chạy Smoke Test 3 cặp ngày `26/11/2026`, phát hiện **3 điểm kỹ thuật bắt buộc phải chỉnh trong `tests/evaluate_ats_rq2.py`** trước khi bấm chạy 60 cặp (để tránh phải chạy lại tốn 3–4 giờ):

| # | Vấn đề phát hiện | Nguyên nhân gốc | Giải pháp chỉnh trong `evaluate_ats_rq2.py` |
| :-: | :--- | :--- | :--- |
| **1** | `C4` (`smartcv-ats-3b` QLoRA) đạt `Strict JSON = 100%` và **`Hallucination = 0.0%`**, nhưng `Schema = 33.3%` (2/3 cặp lệch tổng `sub_scores` vs `match_score`) | Ollama khi truyền `format=ATS_OLLAMA_JSON_SCHEMA` tự sắp xếp các khóa JSON theo **thứ tự bảng chữ cái A→Z** (`gaps_and_suggestions` → `match_score` → ... → `sub_scores` ở cuối). Điều này **đảo ngược** thứ tự `sub_scores → match_score` mà `smartcv-ats-3b` vừa học từ 400 mẫu Train. | Chuyển `C4 (qwen3b_qlora)` sang `"schema_mode": "json_object"` (`format: "json"`, giống `C6` DeepSeek `response_format={"type": "json_object"}`) để mô hình sinh đúng thứ tự `sub_scores → match_score` đã học. Giữ `C2 = none`, `C3 = gbnf_schema`, `C5 = json_object` (công bằng với `C4`/`C6`). |
| **2** | Chưa tách biệt giữa lỗi cộng nhầm 3B thô vs độ ổn định thực tế trên Production | Bài báo cần báo cáo trung thực **cả hai**: độ tuân thủ thô của LLM (`raw_schema_valid_pct`) và độ tuân thủ sau tầng hậu xử lý nhẹ (`post_guard_schema_valid_pct`: cộng lại `match_score = sum(sub_scores)` và căn `recommendation` theo ngưỡng). | Giữ nguyên `validate_ats_sample` (đo trung thực Raw), bổ sung thêm chỉ số `post_guard_schema_valid_pct` song song trong báo cáo tổng hợp. |
| **3** | Chạy từng cấu hình lẻ sẽ ghi đè `results_rq2_ats.json` chỉ còn cấu hình vừa chạy; `C6` chạy tuần tự mất 4p; chưa có ETA | Script hiện chỉ tóm tắt đúng các cấu hình trong `--configs` và chạy `C6` 1 luồng. | Thêm: (a) `--cloud-workers 4` cho `C6` (60 cặp chỉ còn **~45–60 giây**); (b) `--rerun-configs` để ghi đè lại riêng `C4` (3 cặp cũ ở Smoke Test dùng GBNF); (c) `--report-all-completed` để tự tổng hợp mọi cấu hình đã đủ 60/60 cặp trong checkpoint vào `tests/results_rq2_ats.json`; (d) in tiến độ + ETA còn lại theo từng cặp. |

*(Ghi chú về `C1_Rule_Based_ATS`: Trong Smoke Test cả 3 cặp đầu ra điểm `30` là do đặc tính có thật của `AiMatchService/ats_scorer.py` — bị sàn `30` khi trượt Knockout Rule hoặc JD thiếu danh sách kỹ năng cứng trích sẵn. **Giữ nguyên `ats_scorer.py`**, không sửa để bảo toàn tính khách quan của baseline `C1`.)*

---

## 3. Ma trận 6 Cấu hình Đối chứng chính thức

| Mã | Config Key | Mô hình / Cơ chế | `schema_mode` | Quyền riêng tư | Ước tính Thời gian (60 cặp) | Ước tính Chi phí (60 cặp) |
| :-: | :--- | :--- | :--- | :--- | :---: | :---: |
| **C1** | `rule_based` | `AiMatchService/ats_scorer.py` + MiniLM | Rule JSON | 100% Local | **< 10 giây** | `\$0.00` |
| **C6** | `cloud_sota` | DeepSeek `deepseek-flash` (non-thinking, PII-v2) | `json_object` | Cloud API (PII-v2) | **~1 phút** (`--cloud-workers 4`) | **~\$0.04 – \$0.06** |
| **C4** | `qwen3b_qlora` | Ollama `smartcv-ats-3b` (QLoRA Q4_K_M 1.9 GB) | `json_object` | 100% Local | **~40 – 50 phút** | `\$0.00` |
| **C3** | `qwen3b_schema` | Ollama `qwen2.5:3b` + Structured GBNF Schema | `gbnf_schema` | 100% Local | **~30 – 40 phút** | `\$0.00` |
| **C2** | `qwen3b_base` | Ollama `qwen2.5:3b` zero-shot prompt thường | `none` | 100% Local | **~40 – 50 phút** | `\$0.00` |
| **C5** | `llama8b_local` | Ollama `llama3.1:8b` (Cross-Family 8B, 4.9 GB) | `json_object` | 100% Local | **~1.5 – 2 giờ** | `\$0.00` |

> **Tổng thời gian toàn bộ 6 cấu hình:** ~`3.5 – 4.5 giờ` (chia làm nhiều đợt độc lập nhờ Checkpoint/Resume; không cần chạy liền một mạch).  
> **Tổng chi phí API cho cả 60 cặp:** chỉ ~`\$0.04 – \$0.06` (trong số dư `\$1.72` hiện có).

---

## 4. Lộ trình Thực thi Chi tiết theo 5 Pha

### Pha 0 — Chuẩn bị & Nâng cấp `evaluate_ats_rq2.py` (~10 phút)
1. Cập nhật `tests/evaluate_ats_rq2.py`:
   - Phân loại rõ `schema_mode` (`none`, `gbnf_schema`, `json_object`) cho từng cấu hình; đặt `C4 (qwen3b_qlora)` và `C5 (llama8b_local)` dùng `json_object` (`format: "json"`), giữ `C3` dùng `gbnf_schema` và `C2` dùng `none`.
   - Thêm cột `post_guard_schema_valid_pct` (song song `raw_schema_valid_pct` và `strict_raw_json_pct`).
   - Thêm `--cloud-workers` (mặc định `4` cho `C6`), `--rerun-configs` (cho phép chạy lại riêng 1 config đã có trong checkpoint), `--report-all-completed` (tổng hợp toàn bộ cấu hình đã có vào `results_rq2_ats.json`) và hiển thị ETA theo thời gian thực.
   - Bổ sung retry nhẹ (tối đa 2 lần) nếu Ollama tạm thời timeout trên câu quá dài (`timeout=240s` cho `8B`).
2. Cập nhật đơn giá tham khảo `deepseek-flash` (ghi nhận cả bảng giá niêm yết và chi phí thực đo có Context Caching) + thêm unit test trong `tests/test_evaluate_ats_rq2.py` (đạt 100% PASS).
3. Chạy kiểm chứng nhanh **3 cặp Smoke Test lại cho `C4`** (`--configs qwen3b_qlora --limit 3 --rerun-configs qwen3b_qlora`, mất ~2 phút) để xác nhận `C4` với `format="json"` giữ **`Hallucination = 0.0%`** và nâng **`Raw Schema`** lên **`~100%`**!

### Pha 1 — Chạy ngay cặp nhanh: `C1 (Rule-based)` + `C6 (Cloud DeepSeek)` (~1–2 phút)
- Điều kiện: đã nạp biến môi trường `$env:DEEPSEEK_API_KEY`.
- Lệnh chạy:
  ```powershell
  AiMatchService\venv\Scripts\python.exe tests/evaluate_ats_rq2.py --configs rule_based,cloud_sota --cloud-workers 4 --report-all-completed
  ```
- Đầu ra kiểm tra ngay: đủ `60/60` cặp cho `C1` và `C6`, kiểm tra phân bố điểm `match_score` của `C6` trên 60 cặp (xác nhận trải đều `Weak / Potential / Strong Fit`), kiểm tra `Hallucination %` và chi phí thực tế.

### Pha 2 — Chạy mô hình đề xuất chính: `C4 (smartcv-ats-3b QLoRA)` (~40–50 phút)
- Điều kiện: đóng bớt tab/ứng dụng nặng CPU để đo Latency ổn định, đảm bảo Ollama đang chạy nền.
- Lệnh chạy:
  ```powershell
  AiMatchService\venv\Scripts\python.exe tests/evaluate_ats_rq2.py --configs qwen3b_qlora --report-all-completed
  ```
- Kiểm tra ngay sau Pha 2:
  - So sánh trực diện **`C4 (Local 3B QLoRA)` vs `C6 (Cloud DeepSeek)`** trên đủ 60 cặp (`Schema %`, `Hallucination %`, và thậm chí đo luôn độ tương đồng điểm giữa Student `C4` và Teacher `C6`!).
  - Nếu rớt điện hoặc phải dừng giữa chừng (ví dụ ở cặp 35/60): bấm `Ctrl+C`, lần sau chạy y hệt lệnh đó sẽ nối tiếp từ cặp `36/60`.

### Pha 3 — Chạy 2 cấu hình đối chứng cùng họ 3B: `C3 (Schema)` & `C2 (Base)` (~70–90 phút, tách làm 2 đợt)
- **Đợt 3a (`C3`, ~30–40 phút):**
  ```powershell
  AiMatchService\venv\Scripts\python.exe tests/evaluate_ats_rq2.py --configs qwen3b_schema --report-all-completed
  ```
- **Đợt 3b (`C2`, ~40–50 phút):**
  ```powershell
  AiMatchService\venv\Scripts\python.exe tests/evaluate_ats_rq2.py --configs qwen3b_base --report-all-completed
  ```
- Kết quả đạt được sau Pha 3: Hoàn tất **Ablation Ladder 3B đầy đủ** (`C2 Base → C3 +Schema → C4 +QLoRA`) trên đủ 60 cặp Test.

### Pha 4 — Chạy cấu hình đối chứng khác họ 8B: `C5 (llama3.1:8b)` (~1.5–2 giờ)
- Lưu ý trước khi chạy: `llama3.1:8b` chiếm ~`5.5–6.0 GB` RAM, nên đóng IDE/trình duyệt thừa nếu RAM trống < 7 GB (đặc biệt để Ollama tự dỡ `qwen2.5:3b` ra khỏi RAM trước khi nạp `llama3.1:8b`).
- Lệnh chạy:
  ```powershell
  AiMatchService\venv\Scripts\python.exe tests/evaluate_ats_rq2.py --configs llama8b_local --report-all-completed
  ```
- Sau Pha 4: `tests/results_rq2_ats.json` đã có đầy đủ **6/6 cấu hình × 60 cặp = 360 lượt đánh giá** ở chế độ Preview (`has_human_gold_labels = false`).

### Pha 5 — Nghiệm thu, Khóa Chuẩn Vàng & Báo cáo `RQ2`
1. **Ngay sau Pha 4 (Preview Audit — chưa cần đợi nhóm chấm CSV):**
   - Kiểm tra 100% đủ `60` cặp cho cả 6 cấu hình (`360` bản ghi hợp lệ trong checkpoint).
   - Viết bản nháp báo cáo kỹ thuật `docs/reports/NCKH_RQ2_ATS_BENCHMARK_REPORT.md` phần 4 trụ cột đã có số liệu thật (JSON Schema, Hallucination, Latency, Cost/10k CV) và cập nhật `CHANGELOG.md` + `AI_USAGE_LOG.md`.
2. **Ngay khi 2 thành viên nộp xong `ats_test_60_annotator_{A,B}.csv`:**
   - Bước 5a: Kiểm tra đồng thuận & khóa chuẩn vàng (`Gate Pearson r >= 0.80`):
     ```powershell
     AiMatchService\venv\Scripts\python.exe tests/freeze_ats_test_gold_v2.py --annotator-a Data/nckh/ats_v2/ats_test_60_annotator_A.csv --annotator-b Data/nckh/ats_v2/ats_test_60_annotator_B.csv --freeze
     ```
   - Bước 5b: Tổng hợp toàn bộ 5 trụ cột + kiểm định thống kê MAE trong **1 giây** (đọc lại 360 kết quả từ checkpoint, 0 gọi lại LLM):
     ```powershell
     AiMatchService\venv\Scripts\python.exe tests/evaluate_ats_rq2.py --configs rule_based,qwen3b_base,qwen3b_schema,qwen3b_qlora,llama8b_local,cloud_sota
     ```
   - Bước 5c: Cập nhật bảng Alignment (`Pearson r`, `Spearman ρ`, `MAE`, `RMSE`, `p-value`) vào `docs/reports/NCKH_RQ2_ATS_BENCHMARK_REPORT.md` và chốt hoàn toàn `RQ2`.

---

## 5. Rủi ro & Biện pháp Phòng ngừa

| Rủi ro | Biện pháp xử lý |
| :--- | :--- |
| **Ollama `llama3.1:8b` (`C5`) bị timeout `180s` trên CV dài** | Tăng timeout lên `240s` cho mô hình `8B` + auto-retry 1 lần khi gặp `ReadTimeout`. |
| **Máy tính tắt/ngủ giữa chừng khi chạy 60 cặp CPU** | Mọi cặp xong được `flush()` ngay vào `rq2_eval_checkpoint.jsonl`; chỉ cần chạy lại đúng lệnh cũ để nối tiếp. Khi chạy nên tạm tắt chế độ tự Sleep của Windows. |
| **Lỗi symlink HF cache của MiniLM ở `C1`** | Đã có cơ chế fallback đọc điểm `minilm_cosine` tính sẵn từ `ats_test_60_provenance_hidden.json` (tuy nhiên vẫn kiểm tra `C1` chạy mượt không lỗi). |
| **Rò rỉ PII khi gọi `C6` DeepSeek** | Giữ nguyên `assert_no_raw_pii_before_egress` chặn 100% Email/SĐT thô trước khi gửi request. |

---

## 6. Tiêu chí Hoàn thành (Definition of Done)

- [ ] `tests/evaluate_ats_rq2.py` nâng cấp xong Pha 0, unit tests `tests/test_evaluate_ats_rq2.py` đạt **100% PASS**, và Smoke Test 3 cặp của `C4` xác nhận `format="json"` khắc phục lỗi đảo thứ tự `sub_scores`.
- [ ] `Data/nckh/ats_v2/rq2_eval_checkpoint.jsonl` chứa đủ `360` bản ghi (`6 cấu hình × 60 cặp`).
- [ ] `tests/results_rq2_ats.json` tổng hợp đủ 6 cấu hình (`C1–C6`) với SHA-256 dataset khớp tuyệt đối.
- [ ] Cập nhật `CHANGELOG.md` và `AI_USAGE_LOG.md` sau khi hoàn thành từng mốc.
