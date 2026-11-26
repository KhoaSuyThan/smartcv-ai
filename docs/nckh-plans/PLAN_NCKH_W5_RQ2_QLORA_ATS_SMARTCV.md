# KẾ HOẠCH TRIỂN KHAI CHI TIẾT TUẦN 5 (NCKH RQ2): HUẤN LUYỆN QLORA `Qwen2.5-3B` & ĐỐI CHỨNG 6 CẤU HÌNH ATS

> **Trụ cột nghiên cứu:** RQ2 — *Đánh giá ATS có cấu trúc JSON, Chống bịa bằng chứng (Grounding), Tinh chỉnh QLoRA Local LLM & Đối chứng Cloud SOTA*  
> **Ngày lập kế hoạch:** 25/11/2026  
> **Trạng thái nền tảng đầu vào:** Đã hoàn tất Tuần 1 (`SMARTCV-59`), Tuần 2 (`SMARTCV-60`), Tuần 3–4–6 (`SMARTCV-61` gồm `ats_grounding_validator.py`, Group Split 60/450 không rò rỉ `cv_id` và `generate_ats_train_deepseek.py`).  
> **Phạm vi Database:** **Không thay đổi cấu trúc CSDL** (0 migration SQL).  
> **Quy chuẩn bảo mật API Key:** Tuyệt đối **không lưu cứng (hardcode)** API Key trong mã nguồn/Git; đọc hoàn toàn từ biến môi trường (`$env:DEEPSEEK_API_KEY` / `$env:GROQ_API_KEY` / `$env:GROK_API_KEY`).

---

## 1. MỤC TIÊU KHOA HỌC & CÂU HỎI NGHIÊN CỨU (RQ2)

Thực nghiệm RQ2 giải quyết **3 câu hỏi phản biện trực tiếp của hội đồng** đối với Module 2 (ATS Evaluator):
1. **Hiệu quả của QLoRA trên mô hình nhỏ cục bộ (`3B`):** So với mô hình gốc `Qwen2.5-3B Base` và `Qwen2.5-3B + Structured JSON Schema`, tinh chỉnh QLoRA 4-bit trên tập dữ liệu sạch Grounding (~400 mẫu) cải thiện bao nhiêu ở **JSON Schema Compliance (%)**, **Pearson $r$ / Spearman $\rho$ / MAE** so với chuyên gia, và **giảm Hallucination Rate (%)** xuống mức nào?
2. **Đánh đổi 3B Fine-tuned vs 8B Zero-shot cùng chạy cục bộ:** Mô hình **`smartcv-ats-3b` (3.1B QLoRA, ~2.1 GB RAM)** có đạt chất lượng ngang hoặc vượt mô hình lớn hơn khác họ **`llama3.1:8b` (8.0B Zero-shot, ~4.9 GB RAM)** trong khi tiết kiệm hơn 50% RAM và nhanh gấp ~2–3× trên CPU hay không?
3. **Đánh đổi Local Fine-tuned vs Cloud SOTA (`DeepSeek`):** Khoảng cách độ chính xác giữa `smartcv-ats-3b` chạy **100% offline (0 USD / 0 dữ liệu rời máy)** so với `DeepSeek` Cloud API là bao nhiêu, từ đó định lượng rõ bài toán **Chi phí / 10.000 CV — Độ trễ — Quyền riêng tư (Nghị định 13/2023/NĐ-CP)**.

---

## 2. KIỂM KÊ TÀI NGUYÊN THỰC TẾ TRÊN MÁY & LỰA CHỌN MODEL LOCAL

### 2.1. Phần cứng & Môi trường thực thi
* **Máy cục bộ (suy luận & benchmark):** Windows, CPU AMD64 **16 luồng logic**, **15.42 GB RAM vật lý**, **0 MB GPU VRAM** (đo thực tế từ `results_rq4_e2e.json`).
* **Môi trường huấn luyện QLoRA:** **Google Colab Free (GPU T4 16 GB VRAM)** hoặc **Kaggle GPU T4/P100** — chi phí **0 đồng**, thời gian huấn luyện ~10–18 phút cho 400 mẫu × 3 epochs.

### 2.2. Kiểm kê 4 model Ollama hiện có trên `http://127.0.0.1:11434` & Quyết định chọn lọc

| Model Ollama đang cài sẵn | Tham số / Lượng tử hóa | Dung lượng đĩa | Vai trò trong thực nghiệm RQ2 | Lý do chọn / loại |
| :--- | :---: | :---: | :--- | :--- |
| **`qwen2.5:3b`** | `3.1B` / `Q4_K_M` | `1.93 GB` | **Model nền CHÍNH** (`C2 Base`, `C3 +Schema`, nguồn fine-tune **`C4 smartcv-ats-3b`**) | Ăn `~2.13 GB RAM`, chạy `~14 tok/s` thuần CPU, tiếng Việt & JSON tốt, khớp 100% Thuyết minh. |
| **`llama3.1:8b`** | `8.0B` / `Q4_K_M` | `4.92 GB` | **Local 8B Cross-Family Baseline (`C5`)** | Khác họ Meta Llama, lớn gấp ~2.6× `3B`; đối chứng cực mạnh để chứng minh hiệu quả của `3B-QLoRA` so với `8B Zero-shot`. |
| `qwen2.5-coder:7b` | `7.6B` / `Q4_K_M` | `4.68 GB` | *(Tùy chọn mở rộng `C5b` nếu muốn so cùng họ Qwen 7B)* | Không bắt buộc ở vòng chính để tiết kiệm thời gian chạy CPU; script vẫn cho bật qua `--configs`. |
| `deepseek-r1:7b` | `7.6B` / `Q4_K_M` (`thinking`) | `4.68 GB` | **KHÔNG dùng cho ATS JSON** | Sinh chuỗi `<think>...</think>` rất dài trên CPU (mất ~60–90s/mẫu) và dễ làm vỡ JSON Schema thuần; phù hợp hơn nếu dùng làm giám khảo suy luận ở RQ3. |

### 2.3. Dữ liệu đầu vào đã khóa Group Split (`tests/ats_datasets_v2_manifest.json`)
* **Chống rò rỉ dữ liệu tuyệt đối:** `overlap_cv_ids_test_vs_train = 0`, `overlap_cv_ids_test_vs_ranking_v2 = 0`, `overlap_cv_ids_train_vs_ranking_v2 = 0`.
* **Tập kiểm thử vàng (`SmartCV-ATS-Test`):** **60 cặp** (`10 nhóm nghề × 6`, `29 EN / 31 VI`, chia đều `20 High / 20 Medium / 20 Low`) tại `Data/nckh/ats_v2/ats_test_60_annotator_{A,B}.csv`.
* **Tập ứng viên huấn luyện (`SmartCV-ATS-Train-Candidates`):** **450 cặp** (`150 High / 150 Medium / 150 Low`, CV đã sạch PII v2) tại `Data/nckh/ats_v2/ats_train_450_candidates.json`.

---

## 3. KIẾN TRÚC LUỒNG DỮ LIỆU & THỰC NGHIỆM RQ2

```mermaid
flowchart TD
    A["450 cặp CV sạch PII v2 + JD V4\n(ats_train_450_candidates.json)"] --> B["generate_ats_train_deepseek.py\n(PII Egress Guard + Checkpoint/Resume)"]
    B --> C["DeepSeek Cloud API\n(deepseek-flash / deepseek-chat)"]
    C --> D["ats_grounding_validator.py\n(JSON Schema + Substring Quote Check)"]
    D -- "Fail Schema / Bịa quote" --> E["Loại bỏ & ghi log lỗi\n(retry tối đa 1 lần)"]
    D -- "Pass 100%" --> F["Data/nckh/ats_train_400_verified.jsonl\n(ChatML ~400 mẫu, tách 90/10 theo cv_id)"]
    F --> G["Colab / Kaggle GPU T4 Free\nnotebooks/train_qwen25_ats_qlora.ipynb"]
    G --> H["smartcv-ats-3b-q4_k_m.gguf\n+ qlora_training_metrics.json"]
    H --> I["Modelfile.smartcv-ats-3b\n-> ollama create smartcv-ats-3b"]
    I --> J["tests/evaluate_ats_rq2.py\n(Đối chứng 6 cấu hình C1..C6 trên 60 cặp Gold Test)"]
    K["2 người chấm mù 60 cặp\n(Pearson r >= 0.80 -> ats_test_60_gold.json)"] --> J
    J --> L["tests/results_rq2_ats.json\n+ Báo cáo RQ2 & Biểu đồ"]
```

---

## 4. KẾ HOẠCH TRIỂN KHAI CHI TIẾT 4 GIAI ĐOẠN

### GIAI ĐOẠN 1 — Đồng bộ Teacher Distillation & Sinh ~400 mẫu `SmartCV-ATS-Train`
1. **Cập nhật [tests/generate_ats_train_deepseek.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/generate_ats_train_deepseek.py):**
   * Đồng bộ `DEFAULT_BASE_URL = "https://api.deepseek.com/v1/chat/completions"` và `DEFAULT_MODEL = "deepseek-flash"` theo đúng [Services/AiProviderCatalog.cs](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Services/AiProviderCatalog.cs#L140-L161) *(vẫn cho đổi linh hoạt bằng `--model deepseek-chat` hoặc chuyển sang Groq/Grok bằng `--base-url` & `--api-key-env`)*.
   * Bổ sung xuất tự động **tập kiểm duyệt ngẫu nhiên 20% (~80 mẫu)** (`Data/nckh/ats_v2/ats_train_human_spotcheck_20pct.csv`) để thành viên nhóm kiểm chứng nhanh bằng mắt theo đúng cam kết trong `PLAN_NCKH_MASTER_8_WEEKS_SMARTCV.md`.
2. **Quy trình chạy thực tế trên máy bạn (2 nấc kiểm soát chi phí):**
   * **Nấc 1 — Pilot 10 mẫu (< \$0.01):**
     ```powershell
     $env:DEEPSEEK_API_KEY="sk-..."
     AiMatchService\venv\Scripts\python.exe tests/generate_ats_train_deepseek.py --limit 10
     ```
     *Kiểm tra nhanh `tests/ats_train_generation_report.json`:* xác nhận `schema_pass_rate_pct >= 90%`, `grounding_pass_rate_pct >= 80%`, kiểm tra trích dẫn thực tế trong `ats_train_400_verified.jsonl`.
   * **Nấc 2 — Full 400 mẫu hợp lệ (~10–15 phút, dự trù \$0.20–\$0.45):**
     ```powershell
     AiMatchService\venv\Scripts\python.exe tests/generate_ats_train_deepseek.py --target-valid 400
     ```
     Nhờ cơ chế **Checkpoint/Resume**, 10 mẫu ở Nấc 1 tự động được bỏ qua không gọi lại API.

---

### GIAI ĐOẠN 2 — Notebook Huấn Luyện QLoRA 4-bit & Đóng Gói Ollama
1. **Tạo `notebooks/train_qwen25_ats_qlora.ipynb` (chạy 1-click trên Google Colab Free T4 16GB VRAM hoặc Kaggle T4):**
   * **Cell 1 — Cài môi trường & Kiểm tra GPU:** xác minh CUDA + VRAM (`nvidia-smi`), cài `unsloth`, `trl`, `datasets`, `accelerate`, `bitsandbytes`.
   * **Cell 2 — Nạp dữ liệu & Group Split 90/10 nội bộ theo `cv_id`:**
     * Upload/đọc `ats_train_400_verified.jsonl` (~400 mẫu ChatML).
     * Chia cố định `seed = 2026`: **90% Train (~360 mẫu)** + **10% Validation (~40 mẫu)** đảm bảo tách biệt `cv_id`, xác nhận 0 mẫu nào có chiều dài vượt `max_seq_length = 4096`.
   * **Cell 3 — Cấu hình QLoRA 4-bit chuẩn Dettmers et al. (NeurIPS 2023 [11]):**
     * Base Model: `unsloth/Qwen2.5-3B-Instruct-bnb-4bit` (`load_in_4bit = True`, NF4 double quantization).
     * LoRA Adapter: `r = 16`, `lora_alpha = 32`, `lora_dropout = 0.0`, `target_modules = ["q_proj", "k_proj", "v_proj", "o_proj", "gate_proj", "up_proj", "down_proj"]`, `use_gradient_checkpointing = "unsloth"`.
     * Prompt Template: Qwen2.5 ChatML chuẩn (`get_chat_template(..., chat_template="qwen-2.5")`) kết hợp **`train_on_responses_only`** để gradient chỉ cập nhật trên phần JSON trả lời của assistant (tăng mạnh độ chính xác JSON Schema & giảm hiện tượng học vẹt đề bài!).
   * **Cell 4 — Huấn luyện `SFTTrainer` & Ghi nhận Loss Curve:**
     * `per_device_train_batch_size = 2`, `gradient_accumulation_steps = 4` (effective batch = `8`), `num_train_epochs = 3`, `learning_rate = 2e-4`, `lr_scheduler_type = "cosine"`, `warmup_ratio = 0.05`, `optim = "adamw_8bit"`, `eval_strategy = "steps"`, `eval_steps = 20`, `logging_steps = 5`, `seed = 2026`.
     * Xuất trọn bộ lịch sử Training Loss, Eval Loss, thời gian train, peak GPU VRAM và toàn bộ hyperparameters ra **`qlora_training_metrics.json`** (dùng vẽ biểu đồ Loss Curve 300 DPI ở Tuần 7!).
   * **Cell 5 — Kiểm định nhanh trên tập Validation 10% ngay trên Colab:**
     * Sinh thử 10 mẫu Validation, kiểm tra tỷ lệ JSON hợp lệ trước khi xuất GGUF.
   * **Cell 6 — Hợp nhất & Lượng tử hóa sang GGUF `Q4_K_M`:**
     * Gọi `model.save_pretrained_gguf("smartcv_ats_3b_gguf", tokenizer, quantization_method="q4_k_m")` $\rightarrow$ tải tệp **`smartcv-ats-3b-q4_k_m.gguf`** (~1.9–2.0 GB) và `qlora_training_metrics.json` về máy cục bộ (lưu GGUF trong `Data/nckh/models/` đã gitignored).
2. **Tạo `Modelfile.smartcv-ats-3b` (tại thư mục gốc hoặc `AiMatchService/Modelfile.smartcv-ats-3b`):**
   * Định nghĩa `FROM ./Data/nckh/models/smartcv-ats-3b-q4_k_m.gguf`, `SYSTEM` prompt chuẩn ATS 4 tiêu chí, `PARAMETER temperature 0.1`, `PARAMETER top_p 0.9`, `PARAMETER num_ctx 4096`.
   * Nạp vào Ollama cục bộ bằng 1 lệnh duy nhất:
     ```powershell
     & "$env:LOCALAPPDATA\Programs\Ollama\ollama.exe" create smartcv-ats-3b -f Modelfile.smartcv-ats-3b
     ```

---

### GIAI ĐOẠN 3 — Công cụ Chốt Chuẩn Vàng 60 cặp `SmartCV-ATS-Test` (Human Ceiling)
1. **Tạo `tests/freeze_ats_test_gold_v2.py`:**
   * Đọc 2 tệp chấm độc lập `ats_test_60_annotator_A.csv` và `ats_test_60_annotator_B.csv` (mỗi người chấm 60 cặp theo Rubric `40 + 30 + 20 + 10 = 100`, mất ~30–40 phút/người).
   * Tự kiểm tra tổng 4 tiêu chí khớp `total_match_score_100`.
   * Tính **Pearson $r$**, **Spearman $\rho$**, **ICC(2,1)** và **MAE** giữa 2 người chấm qua `compute_human_ats_agreement()` (Cổng nghiệm thu: **$r \ge 0.80$**).
   * Xuất tự động danh sách các cặp lệch nhau $> 15$ điểm (`disagreements_ats_60.csv`) để 2 người đối chiếu lại; với các cặp đồng thuận, chốt điểm chuẩn vàng bằng trung bình làm tròn và khóa cứng **`Data/nckh/ats_test_60_gold.json`** (+ SHA-256) và `Data/nckh/ats_test_60_audit_log.json`.

---

### GIAI ĐOẠN 4 — Bộ Benchmark Đối Chứng 6 Cấu Hình (`tests/evaluate_ats_rq2.py`)

#### 4.1. Ma trận 6 cấu hình đối chứng

| Mã | Tên cấu hình | Model / Động cơ | Chế độ sinh JSON | Dự kiến tốc độ CPU / 60 cặp |
| :---: | :--- | :--- | :--- | :---: |
| **`C1`** | `rule_based` | `AiMatchService/ats_scorer.py` + `MiniLM` | Rule-based deterministic | `< 5 giây` |
| **`C2`** | `qwen3b_base` | Ollama `qwen2.5:3b` | Prompt thường (không ép `format`) | `~6–8 phút` |
| **`C3`** | `qwen3b_schema` | Ollama `qwen2.5:3b` | Ollama Structured JSON Schema (`format` schema) + Post-Guardrails | `~6–8 phút` |
| **`C4`** | `qwen3b_qlora` *(Đề xuất)* | Ollama **`smartcv-ats-3b`** (QLoRA `Q4_K_M`) | Prompt chuẩn + Structured JSON Schema | `~6–8 phút` |
| **`C5`** | `llama8b_local` | Ollama **`llama3.1:8b`** (`Q4_K_M`, khác họ) | Ollama Structured JSON Schema | `~18–25 phút` |
| **`C6`** | `cloud_sota` | Cloud API **DeepSeek** (`deepseek-flash` / `deepseek-chat`) | `response_format={"type": "json_object"}` (trên CV đã sạch PII v2) | `~2–3 phút` (~\$0.05) |

#### 4.2. Năm (05) nhóm chỉ số đo lường & Kiểm định thống kê
1. **JSON Schema Compliance (%):**
   * `strict_raw_json_valid_pct`: tỷ lệ đầu ra là JSON nguyên bản sạch không cần gỡ Markdown fence.
   * `schema_valid_pct`: tỷ lệ thỏa mãn toàn bộ JSONSchemaBench (đủ 7 khóa, đúng kiểu, đúng miền `0..40/30/20/10`, tổng khớp `match_score` sai số $\le 2$).
2. **Độ tương đồng với chuyên gia (Alignment — tính khi có `ats_test_60_gold.json`):**
   * **Pearson $r$**, **Spearman $\rho$**, **MAE** (Mean Absolute Error trên thang 0–100), **RMSE**, kèm **Bootstrap 95% CI** (1.000 resamples, `seed=2026`).
   * **Kiểm định ý nghĩa thống kê (`scipy.stats`):** Paired $t$-test & Wilcoxon Signed-Rank Test trên vector sai số tuyệt đối $| \hat{y}_i - y_i |$ so sánh **`C4 (QLoRA)`** với từng cấu hình `C1, C2, C3, C5, C6`.
3. **Hallucination / Ungrounded Claim Rate (%):**
   * `claim_level_hallucination_pct`: tỷ lệ mục `matched_skills` bịa đặt (trích dẫn `evidence_quote` hoặc tên kỹ năng không tồn tại trong CV gốc).
   * `sample_level_grounding_pass_pct`: tỷ lệ hồ sơ có **0** tuyên bố bịa đặt.
4. **Latency & Kinh tế (Cost / 10.000 CV):**
   * Độ trễ HTTP End-to-End (`P50 / P95 / Mean ms` mỗi CV).
   * Chi phí tính theo số token thực đo quy đổi sang **USD / 10.000 CV** (`\$0.00` cho `C1–C5` Local; tính theo đơn giá thực tế của DeepSeek cho `C6`).
5. **Quyền riêng tư (Privacy Guarantee):**
   * `Zero-Data-Egress (100% On-Premise)` cho `C1–C5` vs `Cloud API (PII-v2 Redacted)` cho `C6`.

#### 4.3. Tính năng kỹ thuật bắt buộc trong `tests/evaluate_ats_rq2.py`
* **Checkpoint / Resume theo `(config_name, pair_id)`** tại `Data/nckh/ats_v2/rq2_eval_checkpoint.jsonl` $\rightarrow$ có thể chạy từng cấu hình riêng lẻ (vd chạy `C1, C2, C3, C5, C6` trước, rồi sau khi train xong QLoRA trên Colab chỉ cần chạy bổ sung `--configs qwen3b_qlora`, script tự gộp thành bảng tổng hợp 6 cấu hình hoàn chỉnh!).
* **Chế độ Preview trước khi có nhãn 60 cặp người chấm:** Cho phép chạy `--limit 5` trên `ats_test_60_annotator_A.json` để kiểm chứng ngay trên máy cục bộ các chỉ số độc lập nhãn (`Schema %`, `Hallucination %`, `Latency ms`, `Cost/10k CV`).

---

## 5. KẾ HOẠCH KIỂM THỬ TỰ ĐỘNG & XÁC MINH THỰC TẾ

Tạo bộ kiểm thử **`tests/test_evaluate_ats_rq2.py`** kiểm định 5 hạng mục bắt buộc:
1. **Cấu trúc Notebook QLoRA (`notebooks/train_qwen25_ats_qlora.ipynb`):** Hợp lệ chuẩn `nbformat v4`, đủ cấu hình NF4 `r=16`, `alpha=32`, `train_on_responses_only`, Group Split 90/10 theo `cv_id`, xuất `qlora_training_metrics.json` và GGUF `Q4_K_M`, 0 lỗi cú pháp Python bên trong mọi code cell (`ast.parse`).
2. **Cấu trúc `Modelfile.smartcv-ats-3b`:** Đủ chỉ thị `FROM`, `SYSTEM`, `PARAMETER temperature`, `PARAMETER num_ctx`.
3. **Toán học & Checkpoint của `tests/evaluate_ats_rq2.py`:** Xác minh tính đúng `MAE`, `RMSE`, `Pearson r`, `Spearman ρ`, `claim_level_hallucination_pct`, `Cost/10k CV`, và Resume không gọi lặp cặp đã có trong checkpoint.
4. **Công cụ khóa nhãn người chấm `tests/freeze_ats_test_gold_v2.py`:** Kiểm thử synthetic 2 người chấm CSV $\rightarrow$ chặn khóa nếu $r < 0.80$, xuất ca lệch $> 15$ điểm, khóa thành công + khớp SHA-256 khi $r \ge 0.80$.
5. **Kiểm thử sống (Live Smoke Test 3–5 cặp trên Ollama cục bộ thật):** Chạy thật `evaluate_ats_rq2.py --configs rule_based,qwen3b_base,qwen3b_schema --limit 3` để xác nhận kết nối `http://127.0.0.1:11434`, Structured JSON Format của Ollama và bộ đo `ats_grounding_validator.py` hoạt động trơn tru 100%.

---

## 6. DANH SÁCH TỆP DỰ KIẾN TẠO MỚI / CẬP NHẬT & RỦI RO PHÒNG THỦ

### 6.1. Tệp thay đổi (đề xuất tạo 1 nhánh mới `SMARTCV-62-rq2-qlora-ats-bench`)
* **Cập nhật:** `tests/generate_ats_train_deepseek.py` (đồng bộ `deepseek-flash` & xuất mẫu spot-check 20%), `CHANGELOG.md`, `AI_USAGE_LOG.md`.
* **Tạo mới (commit Git):**
  * `notebooks/train_qwen25_ats_qlora.ipynb`
  * `Modelfile.smartcv-ats-3b`
  * `tests/freeze_ats_test_gold_v2.py`
  * `tests/evaluate_ats_rq2.py`
  * `tests/test_evaluate_ats_rq2.py`
  * `tests/results_rq2_ats_smoke.json` *(kết quả kiểm thử sống 3–5 cặp trên Ollama thật)*
* **Tệp dữ liệu lớn/nhạy cảm (nằm trong `/Data/nckh/` đã gitignored):** `ats_train_400_verified.jsonl`, `ats_test_60_gold.json`, `models/smartcv-ats-3b-q4_k_m.gguf`, `ats_v2/rq2_eval_checkpoint.jsonl`.

### 6.2. Rủi ro kỹ thuật & Phương án xử lý sẵn
1. **Rủi ro thiên vị chưng cất (Distillation Bias):** Nếu hội đồng hỏi *"dùng DeepSeek sinh train rồi so với DeepSeek có bị thiên vị không?"* $\rightarrow$ Trả lời cứng bằng dữ liệu: tập **60 cặp Test là 100% nhãn con người chấm mù theo Rubric cố định** ($r \ge 0.80$), hoàn toàn tách biệt `cv_id` với tập Train, đồng thời có đối chứng chéo **`llama3.1:8b`** khác họ.
2. **Rủi ro tràn VRAM khi train trên Colab T4 16GB:** Giữ `max_seq_length = 4096`, `per_device_train_batch_size = 2`, `gradient_accumulation_steps = 4`, 4-bit NF4 + Unsloth gradient checkpointing (chỉ chiếm ~6–8 GB VRAM trên T4 16GB, cực kỳ an toàn).
3. **Rủi ro timeout trên CPU khi chạy 60 cặp `llama3.1:8b`:** Đặt `timeout = 180s` cho Ollama HTTP + lưu checkpoint sau MỖI cặp nên không bao giờ mất dữ liệu giữa chừng.

---

## 7. CỔNG NGHIỆM THU (DEFINITION OF DONE — TUẦN 5 / RQ2)
- [ ] `generate_ats_train_deepseek.py` đồng bộ `deepseek-flash`, chạy sinh được $\ge 380\text{–}400$ mẫu vượt qua 100% Schema + Grounding (`ats_train_400_verified.jsonl`).
- [ ] `notebooks/train_qwen25_ats_qlora.ipynb` & `Modelfile.smartcv-ats-3b` hoàn chỉnh, qua kiểm tra cú pháp & cấu trúc tự động.
- [ ] `freeze_ats_test_gold_v2.py` và `evaluate_ats_rq2.py` hoạt động hoàn chỉnh (đã kiểm chứng live smoke test trên Ollama cục bộ + 100% unit tests `test_evaluate_ats_rq2.py` PASS).
- [ ] Sau khi bạn train xong trên Colab T4 (~15 phút) và 2 bạn chấm xong 60 cặp ATS Test: chạy `evaluate_ats_rq2.py` thu trọn bảng **6 cấu hình × 5 chỉ số** lưu vào `tests/results_rq2_ats.json`.
