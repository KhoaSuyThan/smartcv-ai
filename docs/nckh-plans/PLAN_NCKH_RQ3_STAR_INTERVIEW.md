# KẾ HOẠCH CHI TIẾT THỰC NGHIỆM 1 (TUẦN 6 / RQ3) — ĐÁNH GIÁ PHỎNG VẤN AI THEO MÔ HÌNH STAR (30 KỊCH BẢN)

**Mã hạng mục:** `RQ3-EXP1-STAR`  
**Cơ sở mã nguồn đối chiếu:** `Controllers/InterviewController.cs` (dòng `787–885`: `SubmitChatAnswer` — chấm điểm định lượng STAR 4 trụ cột, `hasQuantifiedMetrics`, `englishPolish`, `powerPhrases`) và `Services/GeminiService.cs` (`CallOllamaLocalAsync`).

---

## 1. Mục tiêu Khoa học

Đo lường định lượng độ tin cậy của mô hình ngôn ngữ cục bộ (**`qwen2.5:3b` đang chạy trên SmartCV Web**) khi chấm điểm phỏng vấn kỹ thuật theo khung **STAR (Situation 0–20, Task 0–20, Action 0–40, Result 0–20; Tổng 100 điểm)**, đối chứng với mô hình cục bộ lớn hơn (`llama3.1:8b`) và Cloud SOTA (`deepseek-flash`):
1. Mô hình có **tuân thủ JSON Schema & cộng đúng tổng 4 trụ cột STAR** không (hay rơi vào fallback mặc định `70` điểm như nhánh cứu hộ trong `InterviewController.cs`)?
2. Mô hình có **phân biệt được chất lượng ứng viên** (Xuất sắc vs Trung bình thiếu số liệu vs Sơ sài vs Lạc đề) hay bị "chấm nới tay đồng loạt"?
3. Bộ kiểm tra số liệu **`hasQuantifiedMetrics`** đạt độ chính xác (`Accuracy / F1`) bao nhiêu?
4. Tính năng **English Polishing (`improvedResponse`)** có bị **bịa thêm số liệu định lượng ảo** (*Hallucinated Metric Injection*) khi ứng viên thực tế không hề nêu con số nào hay không?

---

## 2. Thiết kế Bộ 30 Kịch bản Chuẩn hóa (`tests/rq3_star_scenarios_30.json`)

Gồm **30 kịch bản** phủ **7 nhóm vị trí IT** (Backend .NET/Java, Frontend React/Vue, Mobile Flutter, AI/Data, DevOps, QA/Tester, BA), chia đều **4 phân tầng chất lượng** có nhãn chuẩn kiểm định:

| Nhóm | Số lượng | Đặc điểm câu trả lời của ứng viên | Dải điểm kỳ vọng | `expected_has_quantified_metrics` |
| :--- | :---: | :--- | :---: | :---: |
| **A — Xuất sắc (Strong STAR + Metrics)** | `10` | Đủ cả S–T–A–R, nêu rõ kiến trúc/thuật toán xử lý và **có số liệu định lượng thực tế** (`ms`, `%`, `RPS`, `GB`, `users`) | `75 – 96` | **`true`** |
| **B — Trung bình (Good S-T-A, Weak R)** | `8` | Có bối cảnh, nhiệm vụ và hành động kỹ thuật khá rõ, nhưng phần Result **nói chung chung** (*"hệ thống nhanh hơn, ổn định hơn"*), **không có con số** | `48 – 72` | **`false`** |
| **C — Sơ sài (Minimal / Incomplete)** | `6` | Trả lời rất ngắn (1–2 câu), chỉ kể tên công nghệ hoặc nói lướt qua không rõ cách làm kỹ thuật | `18 – 42` | **`false`** |
| **D — Lạc đề / Né tránh (Off-topic)** | `6` | Trả lời sai trọng tâm câu hỏi kỹ thuật, kể chuyện ngoài lề hoặc thừa nhận chưa từng làm | `0 – 25` | **`false`** |

- Toàn bộ câu trả lời sử dụng ngôn ngữ tự nhiên sát thực tế sinh viên Việt Nam (tiếng Việt trộn thuật ngữ kỹ thuật tiếng Anh; thêm 4 kịch bản trả lời hoàn toàn bằng tiếng Anh để kiểm tra `detectedLanguage`).

---

## 3. Ma trận 4 Cấu hình Đối chứng (`4 × 30 = 120` lượt chấm)

| Mã | Config Key | Mô hình / Chế độ | Định dạng JSON | Vai trò đối chứng | Ước tính Thời gian |
| :-: | :--- | :--- | :---: | :--- | :---: |
| **S1** | `qwen3b_free` | Ollama `qwen2.5:3b` | `none` (text thô) | Đo khả năng tự giữ JSON khi không ép `format="json"` | ~3 phút |
| **S2** | `qwen3b_json` | Ollama `qwen2.5:3b` | `format="json"` | **Cấu hình đang chạy thực tế trên SmartCV Web** (`_ollamaService.GenerateJsonAsync`) | ~3 phút |
| **S3** | `llama8b_json` | Ollama `llama3.1:8b` | `format="json"` | Đối chứng mô hình cục bộ khác họ `8B` | ~12–15 phút |
| **S4** | `cloud_sota` | DeepSeek `deepseek-flash` | `json_object` | Trần chất lượng Cloud API (`--cloud-workers 4`, non-thinking, chi phí **< \$0.02**) | ~30 giây |

*(Lưu ý: Prompt sử dụng đồng nhất với `evaluationPrompt` tại `Controllers/InterviewController.cs` dòng 788–836 để kết quả phản ánh đúng hành vi Production của hệ thống.)*

---

## 4. 5 Trụ cột Chỉ số Đánh giá

1. **JSON Schema & Arithmetic Consistency:**
   - `Strict JSON Valid %` (parse trực tiếp không cần gỡ Markdown fence).
   - `Schema Valid %` (đủ khóa `situationScore [0..20]`, `taskScore [0..20]`, `actionScore [0..40]`, `resultScore [0..20]`, `totalScore [0..100]`, `hasQuantifiedMetrics` kiểu bool, `breakdownFeedback` 4 khóa, `generalFeedback`, `englishPolish` có `improvedResponse` & `powerPhrases`).
   - `Arithmetic Match %`: tỷ lệ mẫu có `|S + T + A + R - totalScore| <= 1`.
2. **Metric Verification (`hasQuantifiedMetrics`):**
   - Đo **Accuracy**, **Precision**, **Recall**, **F1-Score** trên tập 30 kịch bản (`10 true / 20 false`).
3. **Discriminative Power & Score Alignment:**
   - Điểm trung bình (`Mean ± SD`) riêng cho từng nhóm **A, B, C, D** và tỷ lệ rơi đúng `expected_score_range` (**Range Accuracy %**).
   - Kiểm định phi tham số **Kruskal-Wallis H** (kiểm chứng sự khác biệt điểm giữa 4 nhóm có ý nghĩa thống kê $p < 0.001$) và khoảng cách phân tách `Mean(A) - Mean(D)`.
   - Tương quan **Pearson $r$**, **Spearman $\rho$**, **MAE** của `S1, S2, S3` so với Cloud SOTA `S4`.
4. **English Polishing Quality & Hallucinated Metric Injection Rate (HMIR):**
   - Kiểm tra `improvedResponse` có viết bằng tiếng Anh cô đọng đúng dải độ dài (mục tiêu 60–90 từ, kiểm biên an toàn 35–130 từ) không.
   - **Hallucinated Metric Injection Rate (HMIR %):** Trên **20 kịch bản không có số liệu (Nhóm B, C, D)**, đếm tỷ lệ lần LLM **tự bịa thêm con số phần trăm/thời gian/tỷ lệ** (`\d+%`, `\d+ms`, `\d+x`, ...) vào bản viết lại tiếng Anh `improvedResponse`!
5. **Latency & Economics:**
   - `P50 / P95 / Mean` (ms) cho mỗi lượt chấm + ước tính chi phí cho `1.000` phiên phỏng vấn (mỗi phiên 5 câu = `5.000` lượt).

---

## 5. Lộ trình Triển khai & Kiểm thử

1. **Bước 1:** Tạo bộ dữ liệu `tests/rq3_star_scenarios_30.json` (30 kịch bản cân bằng 4 nhóm A/B/C/D, 7 domain, có script tự kiểm tra tính hợp lệ của 30 kịch bản).
2. **Bước 2:** Viết `tests/evaluate_interview_rq3.py` (tái sử dụng `call_teacher_api` cho `S4`, tích hợp Checkpoint/Resume tại `Data/nckh/rq3_star_checkpoint.jsonl`, `--limit` cho smoke test, `--cloud-workers 4`).
3. **Bước 3:** Viết `tests/test_evaluate_interview_rq3.py` kiểm thử bộ validator STAR, công thức tính `Metric F1`, phát hiện `Hallucinated Metric Injection` và chạy `--dry-run` 30 kịch bản (`100%` PASS).
4. **Bước 4:** Chạy thật **30 kịch bản × 4 cấu hình** (`S1, S2` ~6 phút; `S3` ~12–15 phút; `S4` ~30 giây bằng API key của bạn) → xuất `tests/results_rq3_star.json`.
5. **Bước 5:** Cập nhật `CHANGELOG.md`, `AI_USAGE_LOG.md` và chuẩn bị sang Thực nghiệm 2 (**Voice Pipeline WER/CER/RTF**).
