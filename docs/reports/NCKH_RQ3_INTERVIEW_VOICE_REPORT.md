# BÁO CÁO KẾT QUẢ THỰC NGHIỆM RQ3 — PHỎNG VẤN AI THEO MÔ HÌNH STAR & VOICE PIPELINE SONG NGỮ

**Ngày lập:** `28/11/2026`  
**Trạng thái:** Đã hoàn tất **100%** cả 2 thực nghiệm thuộc `RQ3` (`120/120` lượt chấm STAR trên 4 cấu hình + `15` mẫu âm thanh Voice Pipeline trên CPU).

---

## PHẦN 1 — ĐÁNH GIÁ CHẤM ĐIỂM PHỎNG VẤN AI THEO KHUNG STAR (`30` KỊCH BẢN)

Nguồn số liệu gốc: `tests/results_rq3_star.json` và `tests/rq3_star_scenarios_30.json` (`SHA-256: 97f0e634...525b`).  
Prompt sử dụng đồng bộ 100% với `Controllers/InterviewController.cs` (dòng `788–836`: `S 0–20`, `T 0–20`, `A 0–40`, `R 0–20`, `hasQuantifiedMetrics`, `englishPolish`).

### 1.1. Kết quả Đối chứng 4 Cấu hình (`4 × 30 = 120` lượt chấm)

| Cấu hình | `Schema` | `Arithmetic` | `Metric F1` | `RangeAcc` | Nhóm A (`75–96`) | Nhóm B (`48–72`) | Nhóm C (`18–42`) | Nhóm D (`0–25`) | Kruskal-Wallis $p$ | **Pearson $r$ vs `S4`** | **HMIR (%)** | **P50 (ms)** |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `S1` `qwen2.5:3b` Free | `96.67%` | `96.67%` | `77.78%` | `46.67%` | `70.0 ± 0.0` | `70.0 ± 0.0` | `35.0 ± 32.1` | `0.0 ± 0.0` | `1.71e-5` | `0.8837` | **`0.0%`** | `6,482.3` |
| `S2` `qwen2.5:3b` JSON *(Web)* | **`100.0%`** | **`100.0%`** | `82.35%` | `50.00%` | `70.0 ± 0.0` | `68.8 ± 3.5` | `35.0 ± 32.1` | `0.0 ± 0.0` | `2.41e-5` | `0.8841` | **`0.0%`** | **`6,318.1`** |
| `S3` `llama3.1:8b` JSON | **`100.0%`** | **`100.0%`** | `94.74%` | `63.33%` | `84.3 ± 4.1` | `77.5 ± 5.4` | `19.2 ± 20.6` | `0.0 ± 0.0` | `1.38e-5` | **`0.9488`** | **`0.0%`** | `75,990.6` |
| `S4` Cloud DeepSeek (`deepseek-flash`) | **`100.0%`** | **`100.0%`** | **`100.0%`** | **`90.00%`** | **`90.5 ± 1.9`** | **`70.0 ± 6.1`** | **`27.8 ± 6.1`** | **`0.0 ± 0.0`** | `5.20e-6` | `1.0000` | **`15.0%` (`3/20`)** | `3,268.9` |

*(Ghi chú: HMIR = Hallucinated Metric Injection Rate — tỷ lệ mô hình tự chèn thêm con số định lượng `% / ms / x` vào câu viết lại tiếng Anh `englishPolish.improvedResponse` trên 20 kịch bản vốn không có số liệu.)*

### 1.2. Phát hiện Khoa học Chính (STAR)
1. **Độ tin cậy cấu trúc & phân biệt 4 nhóm:** Cả 4 cấu hình đều phân tách có ý nghĩa thống kê rất cao giữa 4 nhóm chất lượng câu trả lời (Kruskal-Wallis $p < 0.00003$), riêng `S2` (`qwen3b_json` đang chạy thực tế trên SmartCV Web) đạt `100.0%` Schema và `100.0%` cộng khớp tổng 4 trụ cột STAR.
2. **Hiện tượng bão hòa trần điểm `70` ở mô hình nhỏ `3B`:** `qwen2.5:3b` (`S1, S2`) chấm chính xác `0` điểm cho 6/6 câu lạc đề (Nhóm D), nhưng lại neo trần đúng `70` điểm cho cả 10/10 câu xuất sắc (Nhóm A). Ngược lại, `llama3.1:8b` (`S3`, $r=0.9488$, `Metric F1 = 94.74%`) và `deepseek-flash` (`S4`, `Metric F1 = 100%`, `RangeAcc = 90%`) phân biệt rõ Nhóm A (`84.3` / `90.5`) vượt trội Nhóm B (`77.5` / `70.0`).
3. **Rủi ro bịa số liệu khi English Polishing (`HMIR = 15.0%` ở Cloud SOTA):** `S4` tự chèn số liệu ảo vào `3/20` câu không có số liệu khi viết lại tiếng Anh Senior, trong khi cả 3 cấu hình Local (`S1–S3`) giữ **`HMIR = 0.0%`** — khẳng định cần bổ sung hậu kiểm regex chống bịa số liệu ở tính năng English Polishing khi dùng model Cloud lớn.

---

## PHẦN 2 — BENCHMARK VOICE PIPELINE (`FASTER-WHISPER STT` & `EDGE-TTS CACHE`)

Nguồn số liệu gốc: `tests/results_rq3_voice.json` (`15` mẫu âm thanh WAV PCM 16kHz Mono: `5 VN_Pure`, `5 VN_CodeSwitch`, `5 EN_Tech`).  
Phần cứng chạy thực tế: CPU thuần (`faster-whisper base`, `compute_type=int8`, `cpu_threads=8`, thời gian nạp model `2,289 ms`).

### 2.1. Hiệu năng Text-to-Speech (`Edge-TTS` + SHA-256 Disk Cache)
- **Cache Miss (gọi Neural TTS tổng hợp mới):** `P50 = 6,295.95 ms` (`P95 = 9,018.95 ms`).
- **Cache Hit (đọc tệp `.mp3` đã băm SHA-256 trên đĩa):** `P50 = 7.60 ms`.
- **Hệ số tăng tốc thực tế:** **`828.4×`** (triệt tiêu hoàn toàn độ trễ chờ giọng đọc lặp lại cho câu hỏi phỏng vấn).

### 2.2. Hiệu năng Speech-to-Text (`Faster-Whisper base int8` CPU)

| Cấu hình STT | Toàn tập `WER (%)` | Toàn tập `CER (%)` | `VN_Pure WER` | **`VN_CodeSwitch WER`** | `EN_Tech WER` | **`Tech Term Recall (%)`** | **RTF trung bình** | **P50 (ms)** |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **`V1_Whisper_Base_Production`** *(không prompt)* | `23.90%` | `13.38%` | `14.52%` | **`48.66%`** | `8.51%` | `43.75%` (`14/32`) | `0.1537` | `1,039.9` |
| **`V2_Whisper_Base_TechPrompt`** *(+`initial_prompt`)* | **`18.52%`** | **`9.72%`** | `14.52%` | **`32.20%`** *(↓ 16.46%)* | `8.84%` | **`62.50%`** (`20/32`) | **`0.1338`** | **`1,021.2`** |

### 2.3. Phát hiện Kỹ thuật & Khuyến nghị Tối ưu Production
1. **Đạt chuẩn thời gian thực trên CPU thuần:** Cả `V1` và `V2` đều đạt **`RTF = 0.13 – 0.15`** (`P50 ≈ 1.02s` cho đoạn nói ~7–8s — xử lý nhanh gấp **6.5–7.5×** tốc độ nói thực tế của ứng viên, không cần GPU).
2. **Điểm nghẽn pha trộn ngôn ngữ (Code-switching):** Ở cấu hình mặc định `V1`, tiếng Việt thuần (`14.52%` WER) và tiếng Anh thuần (`8.51%` WER) khá tốt, nhưng khi ứng viên nói **tiếng Việt chèn thuật ngữ IT tiếng Anh (`VN_CodeSwitch`)**, `WER` vọt lên **`48.66%`** và tỷ lệ bắt đúng thuật ngữ chỉ đạt `43.75%`.
3. **Giải pháp 0-chi-phí (`V2` `initial_prompt`):** Chỉ cần truyền thêm `initial_prompt` chứa danh sách thuật ngữ IT phổ biến vào `w_model.transcribe(...)` (không tăng RAM, không tăng độ trễ), **`WER` của nhóm `VN_CodeSwitch` giảm mạnh `16.46` điểm % (`48.66% → 32.20%`)** và `Tech Term Recall` tăng từ **`43.75% → 62.50%`**.
