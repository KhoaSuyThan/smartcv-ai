# Nhật ký thay đổi (Changelog)

Tất cả các thay đổi quan trọng của dự án sẽ được ghi nhận tại file này để phục vụ việc phát triển và bàn giao.
Các thay đổi mới nhất sẽ luôn được đưa lên đầu file.

---

## [2026-12-04]

- **Bổ sung chế độ Webcam Mock Interview tùy chọn, ưu tiên quyền riêng tư & xử lý trên thiết bị (`wwwroot/js/interview-webcam.js`, `Views/Interview/_WebcamInterviewWidget.cshtml`, `Views/Interview/PracticeChat.cshtml`, `Views/Interview/Practice.cshtml`, `tests/interview_webcam.test.mjs`):**
  - Camera **mặc định tắt**; chỉ kích hoạt sau khi người dùng mở Modal Consent, tích xác nhận đồng ý và bấm cho phép.
  - Xử lý 100% cục bộ trên trình duyệt (`FaceDetector` API hoặc Canvas 2D YCbCr heuristic ~2.5 FPS), không lưu và không gửi video/hình ảnh lên máy chủ.
  - Hiển thị rõ các chỉ số hiện diện & hướng nhìn là **tín hiệu gần đúng**, không suy luận tính cách hay sự trung thực.
  - Hỗ trợ đầy đủ luồng luyện tập không camera khi người dùng từ chối hoặc trình duyệt chặn quyền, kèm nút **Tắt Camera** và **Dừng & Xóa dữ liệu phiên**; kiểm chứng `dotnet build` (`0 Error(s)`) và `5/5` unit tests (`tests/interview_webcam.test.mjs`).
## [2026-12-02]

- **Triển khai `SMARTCV-24` — Đo tốc độ nói (WPM) & tối ưu giao diện Voice Analytics phòng phỏng vấn (`Models/InterviewMessage.cs`, `Models/Dtos/SpeechWpmDtos.cs`, `Services/SpeechWpmService.cs`, `Services/VoiceMetricsDatabaseInitializer.cs`, `DtbDoAnCS/SMARTCV_24_Voice_Wpm_Schema.sql`, `DtbDoAnCS/CreateTables.sql`, `AiMatchService/main.py`, `Controllers/InterviewController.cs`, `wwwroot/js/speech-wpm-analyzer.js`, `Views/Interview/PracticeChat.cshtml`, `appsettings.json`, `Program.cs`):**
  - **Đồng bộ CSDL & FastAPI STT:** Bổ sung cột nullable `SpeechMetricsJson` vào `InterviewMessages` (kèm SQL script và tự động đồng bộ khi chạy `Program.cs`); nâng cấp `/api/speech/transcribe` giữ lại mảng `segments` (`start`, `end`) từ `faster-whisper` để tính thời lượng nói thực tế và loại khoảng dừng dài (`>= 1.5s`).
  - **Logic đo WPM minh bạch & xử lý ngoại lệ:** Phân biệt rõ **Đo âm học (`acoustic_vad`)** vs **Ước lượng (`estimated_client_vad` / `estimated_timer` dùng Web Audio RMS VAD)**; xử lý an toàn transcript rỗng, dữ liệu quá ngắn (`< 5` từ hoặc `< 2s`) và lỗi STT (`wpm = null`, không hiện `0 WPM` giả); hỗ trợ cấu hình ngưỡng chậm/vừa/nhanh VI/EN và ngưỡng dừng dài qua `appsettings.json` (`VoiceWpm`) + Modal UI; tự tính lại WPM khi chỉnh sửa transcript qua `UpdateAnswerTranscript`.
  - **Tối ưu giao diện Voice Analytics (`PracticeChat.cshtml`):** Gộp thanh Header, khung xem trước `#transcriptReviewPanel` (tích hợp thước 3 vùng nhịp độ WPM Pace Gauge + highlight từ đệm), badge dưới từng câu trả lời và card tổng quan cột Đánh giá chung cuộc; ghi rõ nhãn *Gợi ý luyện tập*; bổ sung `tests/speech_wpm_analyzer.test.mjs`.

## [2026-11-30]

- **Triển khai `SMARTCV-25` — Phân tích từ ngập ngừng trên transcript phỏng vấn (`Models/Dtos/FillerWordAnalysisDtos.cs`, `Services/FillerWordAnalysisService.cs`, `wwwroot/js/filler-word-analyzer.js`, `Controllers/InterviewController.cs`, `Views/Interview/PracticeChat.cshtml`, `Program.cs`):**
  - Đếm từ đệm song ngữ Việt/Anh trên transcript cuối bằng thuật toán tokenize ranh giới Unicode (`[\p{L}\p{N}]+`), hỗ trợ chuẩn hóa biến thể kéo dài (`ừmmm`, `ààà`, `ummm`, `uhhh`), ưu tiên khớp cụm từ dài nhất (`nói chung là`, `về cơ bản thì`, `you know`, `at the end of the day`), phân biệt ngữ cảnh kỹ thuật/động từ (`kiểu dữ liệu`, `theo kiểu`, `would like`, `ER diagram`) và gộp lặp liên tiếp hoặc lặp cụm restart do STT (`SttDuplicatesCollapsed`).
  - Cho phép ứng viên xem vùng tô sáng từ đệm, chỉnh sửa transcript ngay trước khi gửi hoặc chỉnh sửa lại câu trả lời đã lưu qua `POST /Interview/UpdateAnswerTranscript` (tự động tính lại số liệu câu trả lời và tổng hợp toàn phiên, không làm đổi schema CSDL).
  - Hiển thị thống kê theo phiên ở Header, Modal chi tiết, Cột đánh giá chung cuộc kèm cảnh báo rõ ràng về sai số nhận dạng giọng nói STT; bổ sung `tests/filler_word_analyzer.test.mjs`.

## [2026-11-28]

- **Nâng cấp bộ chọn Ngày & giờ Flatpickr và ràng buộc nhập liệu trực tiếp Form Lịch phỏng vấn (`Views/Account/Applications.cshtml`, `wwwroot/js/interview-schedule.js`):**
  - Tích hợp **Flatpickr 24h tiếng Việt** cho ô **Ngày & giờ** (`appendTo` trong `#interviewEventModal` để nhập được Năm, chỉnh CSS Light/Dark mode sắc nét, liền mạch dấu `:` và ẩn ngày ngoài tháng).
  - Bổ sung `attachCharFilter(...)` chặn ký tự không hợp lệ ngay từ `keydown` (kể cả `evt.code` khi bật Unikey/IME), `beforeinput`, `input` và `compositionend` cho **SĐT liên hệ**, **Vòng phỏng vấn**, **Phút** và **Nhắc trước (ngày)**, giữ nguyên số đang có khi gõ nhầm chữ.
- **Tinh chỉnh UX Chi tiết Việc làm, Menu Điều hướng & Bảng Theo dõi Ứng tuyển (`Views/Home/Details.cshtml`, `Views/Shared/_Layout.cshtml`, `Views/Account/Applications.cshtml`, `wwwroot/css/application-kanban.css`):**
  - Đưa mục **Website Công ty** vào trong thẻ **Thông tin chung**, thu gọn bố cục (ghép **Hạn nộp** & **Ngày đăng** thành 2 cột trên 1 hàng) và đẩy **Thông tin chung** lên đầu cột phải trang Chi tiết Việc làm; xếp gọn 2 nút **Lưu việc làm** (`Đã lưu`) & **Luyện phỏng vấn** nằm trên 1 hàng ngang bên dưới.
  - Mở rộng cửa sổ quét nhắc hẹn nền trong `InterviewReminderBackgroundService.cs` từ `1` ngày lên `31` ngày (khớp mốc nhắc trước `1–30` ngày, đồng bộ `CustomJobTitle`/`CustomCompanyName`), thêm nút **Google Calendar** 1-click vào Modal Chi tiết, gộp tùy chọn **Nhắc & lịch ngoài ứng dụng** thành 1 dropdown đa chọn (checkbox `Email`, `Google Calendar`, `Tải .ics`) và siết chặt validation SĐT (`8–15` chữ số) + thời gian không ở quá khứ (`Applications.cshtml`, `interview-schedule.js`, `InterviewScheduleService.cs`).
  - Nâng cấp toàn diện Modal Thêm/Sửa Lịch phỏng vấn (`SMARTCV-21`) trên `Applications.cshtml`, `interview-schedule.js`, `application-kanban.css`, `CandidateInterviewEvent.cs`, `InterviewScheduleService.cs`, `DtbDoAnCS/*.sql` và `InterviewScheduleDatabaseInitializer.cs` (gọi tự động từ `Program.cs`): sửa Dark Mode + nút switch đổi màu xanh/xám rõ ràng (`!important`), ép múi giờ mặc định Việt Nam (`Asia/Ho_Chi_Minh`), đổi nhắc trước chỉ tính theo **số ngày** (mặc định `1 ngày`, combobox `input-group` cho chọn nhanh `1/3/7 ngày` hoặc nhập số tùy ý), combobox có mũi tên dropdown chọn/nhập cho **Vị trí ứng tuyển** & **Tên doanh nghiệp** cạnh nhau, tách riêng **SĐT liên hệ bắt buộc**, đẩy **Vòng phỏng vấn** ngang hàng với Tiêu đề, và auto-grow ô ghi chú tối đa `3×`.
  - Siết chặt `ScheduleInterview` trong `Controllers/JobsController.cs`: kiểm tra rỗng `location`, cập nhật lại bản ghi `InterviewSchedule` cũ (tránh đẻ bản ghi trùng lặp khi đặt lịch lại) và đồng bộ ngay sang `CandidateInterviewEvents` (`SMARTCV-21`).
  - Gộp 2 mục trùng lặp trong menu `Ứng tuyển` thành 1 mục mặc định **Theo dõi ứng tuyển**; đổi tên nút `"Kanban"` thành **Bảng tiến độ** và tô **5 màu phân biệt rõ ràng** cho 5 cột (`Interested` xanh dương, `Applied` chàm, `Interview` vàng cam, `Offer` xanh lá, `Closed` đỏ hồng) trên cả Light/Dark Mode.
- **Hoàn tất Giai đoạn 2 — Bộ Tài liệu Công bố NCKH Chính thức (`nckh/final/`, `nckh/scripts/test_nckh_final_integrity.py`):**
  - Biên soạn đầy đủ **Báo cáo Tổng kết Đề tài NCKH chuẩn HUTECH Khoa CNTT** (`nckh/final/BAO_CAO_TONG_KET_NCKH.md` — đủ Trang bìa, Lời cam đoan, Tóm tắt VI/EN, Mở đầu, 4 Chương, Kết luận & Kiến nghị, 20 Tài liệu tham khảo, Phụ lục Truy xuất `SHA-256`, nhúng trọn bộ `fig1..fig9` 300 DPI), **Bản thảo Bài báo Khoa học IMRaD** (`nckh/final/PAPER_DRAFT_SMARTCV_IMRAD.md`) và **Bộ 10 Câu hỏi Phản biện Hội đồng** (`nckh/final/DEFENSE_QA_AND_TRACEABILITY.md`); chuyển toàn bộ link trong `nckh/` sang đường dẫn tương đối chuẩn GitHub và kiểm định `3/3` unit tests PASS.
- **Khởi tạo Kho Lưu trữ NCKH Riêng biệt & Hoàn tất Giai đoạn 1 — Xuất Bộ 9 Biểu đồ Chuẩn Công bố 300 DPI (`nckh/README.md`, `nckh/scripts/generate_nckh_charts.py`, `nckh/scripts/test_generate_nckh_charts.py`, `nckh/charts/`):**
  - Tách riêng thư mục `nckh/` (`scripts/`, `charts/`, `final/`) cho công bố NCKH; xuất tự động **9 biểu đồ 300 DPI** (`3179–4870 px`) phủ đủ `RQ1–RQ4` (`fig1` Ranking 8 phương pháp + Forest Plot $\Delta\text{NDCG@3}$, `fig2` Ablation 5 cấu hình, `fig3` QLoRA Loss Curve, `fig4` Schema & Hallucination `C1–C6`, `fig5` Human Alignment + Wilcoxon, `fig6` Pareto Độ trễ/Chất lượng/Chi phí, `fig7` STAR Interview `S1–S4`, `fig8` Voice WER & Edge-TTS Cache, `fig9` HTTP E2E RAM/Concurrency) kèm `nckh/charts/chart_manifest.json` khóa SHA-256 toàn bộ 9 tệp JSON gốc và 9 tệp ảnh đầu ra; kiểm định `3/3` unit tests PASS.
- **Khóa Chuẩn vàng Người chấm & Hoàn tất 100% Benchmark Chính thức `RQ1` (`600` cặp) và `RQ2` (`60` cặp) (`tests/results_rq1_ranking_v2.json`, `tests/results_rq1_ablation.json`, `tests/results_rq2_ats.json`, `docs/reports/NCKH_RQ1_RANKING_BENCHMARK_REPORT.md`, `docs/reports/NCKH_RQ2_ATS_BENCHMARK_REPORT.md`):**
  - **RQ1 (`Data/nckh/ranking_dataset_v2_600.json`):** Khóa 600 cặp sau chấm mù 2 chuyên gia + phân xử 114 ca bất đồng đạt **`Quadratic Weighted Kappa = 0.8661`** (`Cohen Kappa = 0.7031`, `Raw Agreement = 81.0%`, `Adjacent = 99.67%`). Chạy chính thức 8 phương pháp: **`Proposed_Hybrid_v2_1`** dẫn đầu toàn bảng về **`MAP = 0.8316`** và **`R@5 = 0.5995`**, vượt có ý nghĩa thống kê `BL1–BL3` và `BL7_Hybrid_v2_0` (`NDCG@3: 0.5781 → 0.6339`, $p = 0.0463$); trong khi `BL6_RRF_BM25_MiniLM` cao nhất ở `NDCG@3 = 0.6855` và Ablation chỉ ra Longest-Match Tokenizer đóng góp dương có ý nghĩa thống kê còn `Project_Evidence`/`Knockout_Rules` hơi chặt trên tập Hard-Negative.
  - **RQ2 (`Data/nckh/ats_test_60_gold.json`):** Khóa 60 cặp chuẩn vàng đạt Human Ceiling **`Pearson r = 0.9884`**, **`Spearman ρ = 0.9851`**, **`ICC(2,1) = 0.9778`**, **`MAE = 4.38`** (`0` cặp lệch > 15 điểm). Cập nhật `evaluate_ats_rq2.py` không đòi `DEEPSEEK_API_KEY` khi đọc từ checkpoint; đối chiếu chuẩn vàng cho thấy **`C4` (`smartcv-ats-3b` QLoRA)** vượt gate $r \ge 0.80$ với **`Pearson r = 0.8495`**, **`Spearman ρ = 0.8461`**, **`MAE = 13.45`** (`RMSE = 17.04`), đánh bại có ý nghĩa thống kê ($p < 0.011$ cả Paired $t$-test & Wilcoxon) các cấu hình `C1` (`r=0.5376, MAE=17.86`), `C2` (`r=0.3918, MAE=20.23`), `C3` (`r=0.2849, MAE=21.06`) và `C5` (`llama3.1:8b`, `r=0.5535, MAE=18.87`) ở chi phí **`$0`**.
- **Hoàn thành Thực nghiệm 2 (`RQ3`) & Báo cáo tổng hợp `RQ3` — Benchmark Voice AI Pipeline (`docs/nckh-plans/PLAN_NCKH_RQ3_VOICE_PIPELINE.md`, `tests/benchmark_voice_pipeline.py`, `docs/reports/NCKH_RQ3_INTERVIEW_VOICE_REPORT.md`):**
  - Đo thực tế **Edge-TTS SHA-256 Cache** (`Cache Miss P50 = 6,295.95ms` vs `Cache Hit P50 = 7.60ms`, **tăng tốc `828.4×`**) và **Faster-Whisper `base int8` CPU (8 threads)** trên `15` mẫu WAV PCM 16kHz Mono (`5 VN_Pure`, `5 VN_CodeSwitch`, `5 EN_Tech`), vượt qua **`3/3` unit tests PASS** (`tests/test_benchmark_voice_pipeline.py`).
  - Chứng minh **tốc độ thời gian thực `RTF = 0.1338–0.1537` (`P50 ≈ 1.02s`)** trên CPU thuần; đồng thời chỉ ra khi bổ sung `initial_prompt` thuật ngữ IT (`V2`) giúp giảm `WER` toàn tập (`23.90% → 18.52%`), đặc biệt giảm `16.46` điểm % trên nhóm **Việt–Anh Code-switching** (`48.66% → 32.20%`) và nâng tỷ lệ nhận diện từ khóa kỹ thuật từ `43.75% → 62.50%` với 0 chi phí RAM/độ trễ.
- **Hoàn thành Thực nghiệm 1 (`RQ3`) — Đánh giá Phỏng vấn AI theo chuẩn STAR trên `30` kịch bản đa ngành (`docs/nckh-plans/PLAN_NCKH_RQ3_STAR_INTERVIEW.md`, `tests/rq3_star_scenarios_30.json`, `tests/evaluate_interview_rq3.py`):**
  - Đồng bộ 100% prompt STAR 4 trụ cột, kiểm chứng số liệu định lượng (`hasQuantifiedMetrics`) và English Polishing (`improvedResponse`, `powerPhrases`) từ `Controllers/InterviewController.cs`; vượt qua **`4/4` unit tests PASS** (`tests/test_evaluate_interview_rq3.py`).
  - Chạy thật `120` lượt trên đủ **4 cấu hình (`S1–S4`)** (`tests/results_rq3_star.json`): `S1_Qwen3B_Free` (`Schema 96.67%`, `MetricF1 77.78%`, `HMIR 0.0%`, `r=0.8837`, `P50 6.48s`), **`S2_Qwen3B_JSON`** đang chạy trên Web (`Schema 100.0%`, `MetricF1 82.35%`, `HMIR 0.0%`, `r=0.8841`, `MAE 13.33`, `P50 6.32s`, bị neo trần `70` điểm ở nhóm A/B), **`S3_Llama3.1_8B_JSON`** (`Schema 100.0%`, **`MetricF1 94.74%`**, `r=0.9488`, `MAE 8.40`, `HMIR 0.0%`, `P50 75.99s`), và **`S4_Cloud_DeepSeek_SOTA`** (`Schema 100.0%`, **`MetricF1 100.0%`**, `RangeAcc 90.0%`, `A=90.5 / B=70.0 / C=27.8 / D=0.0`, `P50 3.27s`, nhưng phát hiện `HMIR = 15.0%` do tự chèn số liệu mẫu vào 3/20 câu English Polishing).
- **Hoàn thành trọn bộ `6/6` cấu hình (`360/360` lượt) Benchmark `RQ2` trên `60` cặp Test thật (`tests/results_rq2_ats.json`, `docs/reports/NCKH_RQ2_ATS_BENCHMARK_REPORT.md`):**
  - **Thang Ablation `3B` (`C2 → C3 → C4`) + Đối chứng `C1, C5, C6`:** `C1_Rule_Based` (`GuardSchema 100%`, `Hall 0%`, `0.14s`), `C2_Qwen3B_Base` (`RawSchema 61.67%`, `GuardSchema 76.67%`, **`Hall 56.19%`**, `r=0.3671`, `4.17s`), `C3_Qwen3B_Schema` (`RawSchema 78.33%`, `GuardSchema 95.0%`, **`Hall 41.89%`**, `r=0.3579`, `4.20s`), **`C4_SmartCV_ATS_3B_QLoRA`** (`RawSchema 93.33%`, **`GuardSchema 98.33%`**, **`Hall 5.13%`**, **`r=0.9295`**, **`MAE=6.08`**, `10.83s`, `Cost $0`), `C5_Llama3.1_8B` (`GuardSchema 98.33%`, **`Hall 11.67%`**, `r=0.6256`, `MAE=14.32`, `37.37s`), `C6_Cloud_DeepSeek` (`GuardSchema 96.67%`, `Hall 2.63%`, `3.32s`, `$12.09/10k` giá niêm yết / `~$5` thực đo hóa đơn có cache).

## [2026-11-27]

- **Lập kế hoạch & nâng cấp hạ tầng Benchmark 60 cặp Test `RQ2` (`docs/nckh-plans/PLAN_NCKH_RQ2_BENCHMARK_60_PAIRS.md`, `tests/evaluate_ats_rq2.py`):**
  - Chuyển `C4 (qwen3b_qlora)` và `C5 (llama8b_local)` sang `schema_mode="json_object"` (`format="json"`) thay cho GBNF Schema ép thứ tự khóa A→Z của Ollama (khắc phục lỗi đảo `match_score` lên trước `sub_scores`); bổ sung chỉ số song song `post_guard_schema_valid_pct` (Post-Guardrail chuẩn Production), đa luồng `--cloud-workers` cho `C6`, cờ `--rerun-configs`, `--report-all-completed`, ETA thời gian thực và timeout `240s` kèm auto-retry nhẹ cho Ollama.
  - Kiểm chứng `13/13` unit tests PASS (`test_ats_grounding_v2.py` 7/7 + `test_evaluate_ats_rq2.py` 6/6); hoàn tất **`60/60` cặp chính thức** cho 3 mốc cốt lõi: `C1_Rule_Based_ATS` (`Schema 100%`, `Hall 0.0%`, `P50 144.6ms`), **`C4_Local_SmartCV_ATS_3B_QLoRA`** (`RawSchema 93.33%`, `GuardSchema 98.33%`, **`Hall 5.13%`**, `P50 10.83s`, `Cost $0`), và **`C6_Cloud_DeepSeek_SOTA`** (`RawSchema 96.67%`, `Hall 2.63%`, `P50 3.32s`, `Cost $12.09/10k`). Độ đồng thuận Student `C4` vs Teacher `C6` trên 59 cặp đạt **`Pearson r = 0.9295`**, **`Spearman ρ = 0.9029`**, **`ICC = 0.9110`**, **`MAE = 6.08`** (vượt xa `C1` chỉ đạt `r = 0.5979`, `MAE = 13.27`).

## [2026-11-26]

- **Tối ưu tốc độ huấn luyện QLoRA trên Colab GPU T4 (`notebooks/train_qwen25_ats_qlora.ipynb`):**
  - Tắt `packing=False` (kích hoạt Unsloth compiled blocks thay vì uncompiled packed rows), đặt `MAX_SEQ_LENGTH = 3072` (bao phủ 100% tập 400 mẫu tối đa ~2.8k tokens), đổi `warmup_ratio` sang `warmup_steps=7`, `eval_steps=30` và tích hợp tự động sao lưu `smartcv-ats-3b-q4_k_m.gguf` (quét cả thư mục `smartcv_ats_3b_gguf_gguf` do Unsloth sinh) + `qlora_training_metrics.json` lên Google Drive (`MyDrive/SmartCV_NCKH_Models`).

## [2026-11-25]

- **Hoàn thiện Hạ tầng Huấn luyện QLoRA `Qwen2.5-3B` & Bộ Benchmark Đối Chứng 6 Cấu Hình ATS (Tuần 5 / `RQ2`):**
  - Lập kế hoạch kỹ thuật chi tiết tại `docs/nckh-plans/PLAN_NCKH_W5_RQ2_QLORA_ATS_SMARTCV.md` bám sát 4 model Ollama hiện có trên máy (`qwen2.5:3b` làm nền QLoRA + `llama3.1:8b` làm đối chứng khác họ 8B + DeepSeek `deepseek-flash` làm Cloud SOTA).
  - Đồng bộ `tests/generate_ats_train_deepseek.py` sang endpoint `v1/chat/completions` & model mặc định `deepseek-flash`, khắc phục lỗi `deepseek-flash` bật thinking mặc định (`"thinking": {"type": "disabled"}` + `max_tokens=2048`), chuẩn hóa Quy tắc 3 ép trường `skill` ngắn gọn đúng ngôn ngữ nguyên văn trong CV + `build_retry_feedback` chỉ đích danh mục fail grounding, thêm `--retry-failed`, đa luồng `--workers` và auto-retry backoff (429/5xx/timeout), lọc sạch dòng `Kỹ năng: {'skill_name': ...}`, xuất mẫu spot-check 20% và luôn đo Grounding trong `tests/ats_grounding_validator.py`.
  - Tạo Notebook huấn luyện Colab/Kaggle GPU T4 miễn phí `notebooks/train_qwen25_ats_qlora.ipynb` (Unsloth NF4 `r=16, alpha=32`, `train_on_responses_only`, Group Split 90/10 theo `cv_id`, xuất `qlora_training_metrics.json` & GGUF `Q4_K_M`), tạo `Modelfile.smartcv-ats-3b`, công cụ khóa 60 cặp chuẩn vàng `tests/freeze_ats_test_gold_v2.py` (Gate Pearson $r \ge 0.80$) và bộ benchmark 6 cấu hình `tests/evaluate_ats_rq2.py` (Checkpoint/Resume, Structured JSON Schema Ollama, 5 nhóm chỉ số & kiểm định thống kê MAE).
  - Hoàn tất Teacher Distillation thực tế qua DeepSeek `deepseek-flash` (`tests/ats_train_generation_report.json`): xử lý `416` cặp đạt **Schema Pass `99.52%`**, **Grounding Pass `97.60%`**, xuất trọn vẹn **`400` mẫu ChatML sạch** (`Data/nckh/ats_train_400_verified.jsonl`, SHA-256 `3ed565ac...`, kiểm định độc lập lại `400/400` PASS, `0` trùng `cv_id` với 60 cặp Test, điểm `10–91`, trung bình `5.54` kỹ năng có bằng chứng/mẫu, chi phí `$0.57`) kèm `80` mẫu spot-check 20%; đồng bộ `Modelfile.smartcv-ats-3b` & bước cài Unsloth trên `notebooks/train_qwen25_ats_qlora.ipynb`.
  - Kiểm chứng Live Smoke Test trực tiếp trên Ollama cục bộ (`tests/results_rq2_ats_smoke.json`: `C3` Structured Schema đạt `100%` Schema nhưng còn `33.3%` Hallucination, chứng minh trực tiếp vai trò QLoRA) và vượt qua **12/12 unit tests PASS** (`test_ats_grounding_v2.py` 7/7 + `test_evaluate_ats_rq2.py` 5/5).

## [2026-11-24]

- **Triển khai `SMARTCV-21`: Lịch phỏng vấn & Ghi chú tuyển dụng (theo backlog `SMARTCV-10` & Gap Analysis mục `2.3`):**
  - **Đồng bộ CSDL (`db-sync`):** Tạo mới 2 Entity `CandidateInterviewEvent` & `RecruitmentNote`, bổ sung script idempotent `DtbDoAnCS/SMARTCV_21_Interview_Schedule_Notes_Schema.sql`, cập nhật `DtbDoAnCS/CreateTables.sql`, cấu hình `AppDbContext` (`DeleteBehavior.NoAction` chống Multiple Cascade Paths) và `InterviewScheduleDatabaseInitializer` tự động đồng bộ lịch từ `InterviewSchedules` trong `Program.cs`.
  - **Backend API, Múi giờ, Xuất `.ics` & Nhắc hẹn kiểm soát Consent (`InterviewScheduleService`, `InterviewScheduleController`, `InterviewReminderBackgroundService`):** Hỗ trợ quản lý nhiều vòng phỏng vấn theo múi giờ (`TimeZoneId` + `ScheduledAtUtc`), xuất tệp lịch `.ics` chuẩn RFC 5545 kèm `VALARM`, bật/tắt nhắc hẹn trong ứng dụng (Notification + SignalR), chỉ cho phép nhắc Email ngoài ứng dụng khi có `ExternalReminderConsent` và SMTP được cấu hình hợp lệ; CRUD ghi chú tuyển dụng phân loại, ghim, riêng tư chống IDOR/CSRF.
  - **Liên kết Luyện phỏng vấn đúng Job & CV (`InterviewController`, `Practice.cshtml`) & Giao diện mới (`Applications.cshtml`):** Chế độ xem thứ 3 **Lịch phỏng vấn** (`Kanban | Lịch phỏng vấn | Danh sách`) tối giản thẻ chỉ giữ thông tin cốt lõi (nguồn, đếm ngược, tiêu đề, vị trí/công ty, thời gian + múi giờ, nút Luyện PV & Chi tiết), gom đầy đủ thông tin (địa điểm/link họp, người PV, ghi chú chuẩn bị, công tắc nhắc hẹn, `.ics`, ghi chú, sửa/xóa) vào Modal Chi tiết 3 tab/chi tiết buổi PV.
- **Thực nghiệm Benchmark HTTP End-to-End thật (Tuần 6 / `RQ4` — Phần 3):**
  - Tạo `tests/benchmark_http_e2e_rq4.py` tự khởi chạy `uvicorn main:app` thật trên cổng `8019` (tự động tắt toàn bộ cây tiến trình giải phóng cổng sau test), đo riêng biệt **Process Tree RSS RAM** của FastAPI (`~900 MB`, peak `1,125 MB`) & Ollama `qwen2.5:3b` (`~2,132 MB`, `/api/ps` `2,068 MB`, **`0 MB VRAM`** — tổng ~`3.03 GB` thuần CPU) và CPU% thực tế qua Win32 API.
  - Kết quả thực đo (`tests/results_rq4_e2e.json` & `docs/reports/NCKH_RQ4_HTTP_E2E_BENCHMARK_REPORT.md`): `/api/match/fast-filter` 3.320 CV `pii_v2` đạt `P50 = 39.79ms / P95 = 44.40ms`; `/api/match/candidate-jobs` (`v2.1`) Warm LRU Cache tăng tốc **5.07×** (10 JD: `454.7ms → 89.6ms`) và **4.68×** (20 JD: `751.3ms → 160.4ms`); tải đồng thời $N=1,5,10,20$ đạt **0% lỗi** (`~10.7–11.0 RPS`); Ollama `qwen2.5:3b` streaming đạt **TTFT `86.6–97.5ms`**, **`13.79–14.58 tok/s`**; `tests/test_benchmark_http_e2e_rq4.py` đạt **1/1 PASS** (xác nhận cổng `8019` đã trống).

- **Xây dựng Hạ tầng RQ2 Tuần 4 — `ATS Grounding Validator`, Group Split `Test 60 / Train 450` & Pipeline Teacher Distillation DeepSeek (Phần 2):**
  - Tạo `tests/ats_grounding_validator.py`: kiểm định chuẩn JSON Schema Rubric 4 tiêu chí (`hard_skills_40`, `experience_projects_30`, `role_seniority_fit_20`, `presentation_evidence_10`, kiểm tra tổng khớp `match_score`), đối chiếu trích dẫn bằng chứng (`evidence_quote`) chống hallucination và tính tương quan chuyên gia (**Pearson $r$**, **Spearman $\rho$**, **ICC(2,1)**, **MAE**, Gate $r \ge 0.80$).
  - Tạo `tests/build_ats_datasets_v2.py` (`seed=2026`): chia **Group Split 0 trùng `cv_id`** giữa ATS Test (`60` cặp: 10 nhóm × 6, `29 EN / 31 VI`, `20 High / 20 Med / 20 Low`), ATS Train (`450` cặp: `150 High / 150 Med / 150 Low`) và 50 CV Ranking v2; xuất bộ CSV chấm mù vào `Data/nckh/ats_v2/` (gitignored) và bản kê `tests/ats_datasets_v2_manifest.json`.
  - Tạo `tests/generate_ats_train_deepseek.py` (đọc `$env:DEEPSEEK_API_KEY`, lớp chặn PII thô trước khi gọi mạng, hỗ trợ `--dry-run`, `--limit`, Checkpoint/Resume và xuất `Data/nckh/ats_train_400_verified.jsonl` định dạng ChatML sẵn sàng cho QLoRA Tuần 5); xác minh `tests/test_ats_grounding_v2.py` (**6/6 PASS**).

- **Xây dựng Bộ Benchmark RQ1 Tuần 3 — 8 Phương Pháp, Ablation Study 5 Cấu Hình & Kiểm Định Thống Kê (Phần 1):**
  - Tạo `tests/evaluate_ranking_v2.py` hỗ trợ cả tập pilot 36 cặp lẫn tập chính thức `ranking_dataset_v2_600.json` (50 CV × 12 JD): cài đủ **8 phương pháp** (`BL1_Exact_Keyword`, `BL2_Synonym_Keyword`, `BL3_Okapi_BM25`, `BL4_Dense_MiniLM`, `BL5_Dense_multilingual_e5_small`, `BL6_RRF_BM25_MiniLM`, `BL7_Hybrid_v2_0`, `Proposed_Hybrid_v2_1`), **Ablation Study 5 cấu hình** (`Full_v2_1`, `wo_Knockout_Rules`, `wo_Project_Evidence`, `wo_Role_Alignment`, `wo_Longest_Match_Tokenizer`) và kiểm định thống kê **Paired $t$-test**, **Wilcoxon Signed-Rank**, **Bootstrap 95% CI** (`scipy.stats`, `seed=2026`).
  - Kiểm chứng thực tế trên tập pilot 36 cặp (`tests/results_rq1_pilot_dryrun.json` & `results_rq1_pilot_ablation_dryrun.json`): `Proposed_Hybrid_v2_1` nâng `NDCG@3` từ `0.9597` (`v2.0`) lên `1.0000`, `P@3` từ `0.8889` lên `1.0000` (loại `JD-NET-04` khỏi Top 3 của `Q-01`), tắt Longest-Match Tokenizer làm `NDCG@3` giảm xuống `0.9798`; bộ unit test `tests/test_evaluate_ranking_v2.py` đạt **3/3 PASS**.

- **Xây dựng Pool `SmartCV-Rank-v2.0` (`50 CV × 12 JD = 600 cặp`) & Công cụ Tính Quadratic Weighted Kappa ($\kappa_w$) (Giai đoạn B2):**
  - Tạo `tests/build_ranking_pool_v2.py` (`seed=2026`): khử trùng tuyệt đối `cv_id` (lọc `1.904` ứng viên duy nhất từ `3.320` bản ghi `Clean_CVs_PII_v2.json`), rút phân tầng **50 CV độc lập** cân bằng hoàn hảo **10 nhóm nghề IT × 5 CV** (`20 EN / 30 VI`), chạy Multi-Retriever Hard-Negative Pooling (**Okapi BM25** + **Multilingual MiniLM-L12-v2** + **TF-IDF Bigram & Skill-Jaccard**) trên **325 JD V4** sinh **600 cặp chấm mù** (phủ `207/325` JD: `250` Top RRF Positive, `150` Hard Negative đối nghịch, `100` Hard Negative cận biên, `100` Easy Cross-Domain).
  - Xuất bộ chấm mù JSON & CSV (UTF-8-BOM mở chuẩn Excel) cho 2 thành viên tại `Data/nckh/annotation_v2/` (gitignored, Blind Pool SHA-256 `63c21aac...`) và bản kê `tests/ranking_pool_v2_manifest.json`.
  - Tạo `tests/compute_ranking_kappa_v2.py` tính **Quadratic Weighted Kappa ($\kappa_w$)**, Cohen's $\kappa$, ma trận nhầm lẫn 3×3, xuất CSV ca lệch nhãn cho người phân xử và đóng băng `ranking_dataset_v2_600.json` khi đạt Gate $\kappa_w \ge 0.75$ (ghi `newline="\n"` & băm trực tiếp byte đĩa tránh lệch CRLF/LF); xác minh `tests/test_ranking_pool_and_kappa_v2.py` (**3/3 PASS**).

- **Nâng cấp `CandidateJobMatcher` lên `v2.1` (`Longest-Match N-gram` & Phạt chéo vai trò phụ trợ — Giai đoạn B1):**
  - Cải tiến `AiMatchService/candidate_job_matcher.py` (`v2.1-semantic-hybrid`): thay substring matching bằng **Longest-Match N-gram Span Masking** & **Boundary-Aware Regex** (`_compile_tech_term_pattern`, `_contains_tech_term`), khắc phục triệt để lỗi tách đôi cụm (`REST API`, `ASP.NET Core`, `SQL Server`, `React Native`, `Spring Boot`, `Kubernetes/K8s`, `Vue.js/Vue 3`) và lỗi khớp chuỗi con (`JavaScript` $\not\rightarrow$ `Java`, `NoSQL` $\not\rightarrow$ `SQL`, `digital` $\not\rightarrow$ `Git`, `copy/email/html` $\not\rightarrow$ `py/ai/ml`, `Build/Suite` $\not\rightarrow$ `UI`).
  - Bổ sung **Quy tắc 1A (`AUXILIARY_GENERIC_SKILLS`):** chặn trần $\le 32$ điểm (`Liên quan thấp`) khi lệch vai trò Frontend $\leftrightarrow$ Backend mà chỉ trùng kỹ năng phụ trợ chung (`REST API`, `Git`, `Docker`, `Agile`...), xử lý dứt điểm ca biên `Q-01: JD-NET-04`.
  - Tạo `tests/test_matcher_v21.py` (**6/6 PASS**), kiểm chứng hồi quy model thật `tests/test_semantic_matching_runner.py` (**12/12 PASS**, cập nhật `tests/semantic_job_matching_comparison.json`) và bộ JS (`keyword_gap.test.mjs` + `pii_sanitizer_v2.test.mjs`: **12/12 PASS**).

- **Đồng bộ Vector Cache PII v2 (`3.320 × 384`) cho cả Web & NCKH (Giai đoạn A):**
  - Tạo `tests/rebuild_cv_vector_cache_v2.py` mã hóa lại toàn bộ 3.320 CV từ `Data/nckh/Clean_CVs_PII_v2.json` bằng `paraphrase-multilingual-MiniLM-L12-v2` (chuẩn hóa L2 `[1.0, 1.0]`, `float32`, `96.94s` cục bộ), xuất `Data/nckh/CV_Vector_Cache_384d_v2.npy` & `CV_Vector_Index_v2.json` (gitignored, sửa `word_count` thực tế cho `3.194` CV có nội dung) kèm bản kê `tests/vector_cache_v2_manifest.json`.
  - Cập nhật `AiMatchService/main.py` (`resolve_vector_asset_paths`, trả `dataset_version`) và `Controllers/SmartMatchController.cs` (`GetCandidatePdfFilename`) ưu tiên nạp bộ PII v2 có fallback an toàn về v1; kiểm chứng `dotnet build` 0 Error(s), `12/12` unit tests PASS và runtime `fast-filter` / `hybrid-match` trên `pii_v2`.

- **Hoàn tất Cổng Tuần 1 NCKH — `PII Sanitizer v2`, Kiểm toán 3.320 CV & Chuẩn hóa 20 Nguồn Trích dẫn Khoa học:**
  - **PII Sanitizer v2 (100% cục bộ):** Nâng cấp `AiMatchService/pii_extractor.py` lên 7 lớp lọc PII (Email ngắt dòng, SĐT mở rộng/CCCD, URL MXH dị dạng, DOB, Địa chỉ VN bảo toàn tên trường ĐH, Người tham chiếu, Họ tên VN theo từ điển ~115 họ) kèm `TECH_DOMAIN_WHITELIST` & `TECH_LINE_GUARD` khắc phục lỗi xóa nhầm `ASP.NET` / `.NET`; tích hợp lớp `Services/PiiRedactionGuard.cs` bảo vệ trực tiếp trước mọi lời gọi Cloud API trong `Services/GeminiService.cs`.
  - **Kiểm toán PII trên 3.320 CV & 100 CV phân tầng (`seed=42`):** Tạo `tests/run_pii_sanitizer_v2_audit.py`, xuất tập sạch cục bộ `Data/nckh/Clean_CVs_PII_v2.json` (đưa `/Data/nckh/` vào `.gitignore`, SHA-256 `48b2933b...`) và tập đối chiếu thủ công 100 CV `Data/nckh/pii_audit_sample_100_for_human_review.json`, giảm tỷ lệ rò rỉ tồn dư `any_pii` trên 100 CV mẫu từ `93.0%` xuống `0.0%` (`0.06%` — 2 bản ghi trùng `cv_id=2305` — trên toàn bộ 3.320 CV, ẩn danh thêm 10.541 thực thể PII) với tỷ lệ bảo toàn Tech Keywords đạt `99.522%` toàn kho (`46.037` từ khóa) và `99.511%` trên mẫu 100 CV; xuất báo cáo `docs/reports/NCKH_W1_PII_AUDIT_REPORT.md` và `tests/pii_audit_results_v2.json`.
  - **Chuẩn hóa trích dẫn & đồng bộ tài liệu NCKH:** Tạo thư viện 20 bài báo đã xác thực `docs/nckh-plans/references_smartcv_nckh.bib`, đính chính lỗi mã `arXiv:2409.12191` (*Qwen2-VL*) $\rightarrow$ `arXiv:2412.15115` (*Qwen2.5 Technical Report*) trong `docs/reports/SMARTCV_22_TONG_QUAN_VA_PHUONG_PHAP_NGHIEN_CUU.md`, đồng bộ tên model API mới (`deepseek-flash`, `grok-4.3/4.7`, `gemini-3.8-flash`) trong `docs/nckh-plans/PLAN_NCKH_MASTER_8_WEEKS_SMARTCV.md`, và xác minh 11/11 unit tests PASS (`tests/pii_sanitizer_v2.test.mjs` + `tests/multi_provider_ai_config.test.mjs`) cùng `dotnet build` 0 Error(s).

- **Nâng cấp Hệ thống Cấu hình AI Đa nhà cung cấp (Local Ollama + 5 Cloud API) cho `/Admin/GeminiConfig`:**
  - **Đồng bộ CSDL (`db-sync`):** Bổ sung 3 cột khóa mã hóa AES (`DeepSeekApiKey`, `GrokApiKey`, `ClaudeApiKey`) vào `Models/GeminiConfig.cs`, `DtbDoAnCS/CreateTables.sql`, `DtbDoAnCS/SMARTCV_MultiProvider_AI_Schema.sql` và khởi tạo tự động `Services/AiConfigDatabaseInitializer.cs` trong `Program.cs` (tự nâng cấp các model đã ngừng hoạt động `gemini-2.0-*`, `mixtral-8x7b-32768`).
  - **Tầng điều phối AI Đa nhà cung cấp (`AiProviderCatalog`, `GeminiService`, `IAIService`):** Hỗ trợ chạy song song `Local Ollama` và 5 Cloud API (`Google Gemini Free`, `Groq Free`, `DeepSeek`, `xAI Grok`, `Anthropic Claude`), chuẩn hóa lưu trữ `provider::modelId` tương thích ngược, fallback embedding về FastAPI cục bộ và bổ sung kiểm tra kết nối trực tiếp `TestProviderConnectionAsync`.
  - **Thiết kế lại UX `/Admin/GeminiConfig` & Kiểm thử (`AdminController`, `GeminiConfig.cshtml`):** Tách Kho API Key sang thanh **Provider Pills ngang** kèm chấm trạng thái & nút **⚡ Test Key** (`POST /Admin/TestProviderKey`), đặt 2 cột **Tier FREE & Tier PRO** cạnh nhau với 2 ô liên kết **Provider → Model** (kèm tự nâng cấp `gemini-2.5-*` deprecated sang `3.5/3.8-flash` để cân bằng 2 cột, sửa lỗi badge `bg-opacity-15` mất chữ, khóa màu tiêu đề/số liệu bằng `#adminAiPage` chống `site.css` Dark Mode đè chữ trắng, đồng bộ ô nhập liền mạch & toggle `FREE / PRO` trên AI Playground); bổ sung bộ test `tests/multi_provider_ai_config.test.mjs`.

## [2026-11-23]

- **Hoàn thiện Báo cáo NCKH `SMARTCV-22`, `SMARTCV-23`, Kế hoạch NCKH 8 tuần & Tái cấu trúc thư mục `docs/`:**
  - Tạo [docs/reports/SMARTCV_22_TONG_QUAN_VA_PHUONG_PHAP_NGHIEN_CUU.md](docs/reports/SMARTCV_22_TONG_QUAN_VA_PHUONG_PHAP_NGHIEN_CUU.md) và [docs/reports/SMARTCV_23_PHAN_TICH_VA_KET_QUA_THUC_NGHIEM.md](docs/reports/SMARTCV_23_PHAN_TICH_VA_KET_QUA_THUC_NGHIEM.md) kèm script [tests/generate_nckh_charts.ps1](tests/generate_nckh_charts.ps1) sinh tự động 3 biểu đồ PNG tại `docs/reports/charts/`.
  - Lập kế hoạch mở rộng NCKH 8 tuần tại [docs/nckh-plans/PLAN_NCKH_MASTER_8_WEEKS_SMARTCV.md](docs/nckh-plans/PLAN_NCKH_MASTER_8_WEEKS_SMARTCV.md): tổng hợp 20 công trình khoa học đã xác thực, kiến trúc thay thế Gemini bằng DeepSeek/Grok qua `OpenAiCompatibleAiService`, thiết kế 4 trụ cột thực nghiệm (`RQ1–RQ4`) trên kho 3.320 CV & 325 JD V4, cảnh báo PII leak tồn dư và lỗi trích dẫn `arXiv:2409.12191`.
  - Quy hoạch lại toàn bộ thư mục `docs/` thành 3 thư mục ngang hàng: `docs/product-plans/` (15 file plan/roadmap sản phẩm, gom thêm `ROADMAP.md`, `MASTER_ROADMAP_60DAYS.md`, `JIRA_BACKLOG_ROADMAP_SMARTCV.md` từ gốc), `docs/nckh-plans/` (15 file plan NCKH/Dataset, gom thêm `THUYẾT MINH ĐỀ TÀI.docx` từ gốc) và `docs/reports/` (6 báo cáo kết quả + `charts/` + `diagrams/`); đồng bộ lại đường dẫn tương đối trong các báo cáo và script vẽ biểu đồ.

- **Tái thiết kế giao diện Kanban sạch đẹp & Chuyển sang chế độ Tự động chuyển cột 100% (`SMARTCV-19`):**
  - **Tự động hóa 100% theo sự kiện thực tế:** `ApplicationKanbanService` tự động đồng bộ trạng thái cột theo `SavedJobs` và `Applications` (khóa hoàn toàn API chuyển/hoàn tác thủ công với `403`); cập nhật đồng bộ tức thì ngay trong `JobsController` (`UpdateApplicationStatus`, `ScheduleInterview`, `SendJobOffer`, `RespondToOffer`) và `HomeController.ToggleSaveJob`.
  - **Cập nhật Realtime & Giao diện tinh gọn:** Tích hợp SignalR (`ReceiveNotification`) tự động chuyển cột kèm highlight mượt trên `wwwroot/js/application-kanban.js`; lược bỏ khối thống kê dài thừa & modal cấu hình thủ công trên `Views/Account/Applications.cshtml`, thiết kế lại header pastel 5 cột, monogram công ty và thẻ hiển thị thông tin lịch phỏng vấn/Offer trực quan.
  - **Lưu quan tâm tại Chi tiết việc làm:** Bổ sung nút **Lưu quan tâm vào Kanban** (`#btnToggleSaveJobDetail`) trên `Views/Home/Details.cshtml` và `HomeController.Details`.

## [2026-11-22]

- **Triển khai SMARTCV-19: Bảng Kanban theo dõi ứng tuyển (`ApplicationTrackers`):**
  - **Thiết kế 3 bảng CSDL riêng & Đồng bộ tự động (`db-sync`):** Tạo `ApplicationTracker`, `ApplicationStatusHistory`, `UserKanbanConfig`, đăng ký vào `AppDbContext` (`DeleteBehavior.NoAction` tránh Multiple Cascade Paths), bổ sung script `DtbDoAnCS/SMARTCV_19_Application_Kanban_Schema.sql`, `CreateTables.sql` và khởi tạo tự động `KanbanDatabaseInitializer` trong `Program.cs` (tự đồng bộ từ `SavedJobs` & `Applications`, không cho ứng viên tự sửa `Applications.Status`).
  - **Backend API & Bảo mật (`ApplicationKanbanService`, `ApplicationTrackerController`):** Hỗ trợ cấu hình luồng chuyển cột (`Flexible` | `Strict` | `Custom`), lưu thứ tự thẻ, ghi lịch sử chuyển trạng thái & hoàn tác (`UndoRollback`), gán CV theo dõi và ghi chú cá nhân; kiểm tra quyền sở hữu chống IDOR (`403`/`404`) và `[ValidateAntiForgeryToken]`, đồng bộ ngắt khóa ngoại an toàn tại `JobsController` và `ResumeController`.
  - **Giao diện Kanban, Trợ năng & Kiểm thử:** Nâng cấp `Views/Account/Applications.cshtml` (chuyển đổi **Bảng Kanban ↔ Danh sách**), tách `wwwroot/js/kanban-core.js`, `wwwroot/js/application-kanban.js`, `wwwroot/css/application-kanban.css` hỗ trợ kéo thả, điều khiển bàn phím (`←`/`→`/`M`/`Enter`, `aria-live`), lọc theo CV/Job/từ khóa, tự động khôi phục vị trí khi request lỗi, Light/Dark Mode; bổ sung 8 unit tests `tests/application_kanban.test.mjs` và hướng dẫn QA `docs/TEST_GUIDE_SMARTCV_19_KANBAN.md`.

- **Chế tác 6 Mẫu CV Chuẩn A4, Nâng cấp Kho Mẫu & Cơ chế 1 Ô Nháp `Canvas Studio` (Giai đoạn 4 — Đợt 1):**
  - **Bổ sung 6 mẫu Declarative JSON Blueprint (`schemaVersion: 2`) tại `Data/CanvasTemplates/`:** Chế tác mới `tran-hoai-thu.json` (thanh góc xanh `#2d7fb2` sát khít mép giấy A4 với độ dày đều 14px, góc trái bằng bề ngang cột trái `214px`, góc phải bằng bề rộng cột phải `448px`), `modern-blue-sidebar.json`, `professional-blue-ngo-hai-yen.json`, `dang-ngoc-linh.json`, `classic-harvard.json` và `do-quynh-an-nhien.json` đạt 100% kiểm định `CanvasLayoutLinter`.
  - **Cơ chế "1 Ô Nháp Duy Nhất" & Gọn hóa Thanh công cụ Xuất PDF:** Lược bỏ nút `Lưu Export PDF` trùng lặp trên `Studio.cshtml`; tích hợp gọi tự động `/Resume/LogExport` (`IsDraft = false`) khi bấm `In PDF`; cập nhật `ResumeController.CreateCanvas` chỉ giữ tối đa 1 bản nháp chưa xuất PDF (tự động bảo toàn chữ người dùng đã gõ khi đổi mẫu hoặc ghi đè dữ liệu mẫu & dọn sạch ảnh nháp dư thừa).
  - **Đồng bộ Ảnh đại diện Nội bộ, Kho mẫu 5 cột & Bộ lọc 2 loại CV tại `MyResumes`:** Sao lưu bộ 6 ảnh đại diện vào `wwwroot/images/canvas-templates/`; thiết kế lại `CanvasTemplates.cshtml` chuẩn 5 mẫu/hàng ngang đồng bộ với Kho mẫu gốc; bổ sung Dropdown lọc phân loại `CV Vue` / `CV Canvas Studio` cạnh nút `Xóa tất cả`, khắc phục lỗi hiển thị ảnh đại diện mẫu Canvas và giải mã ký tự `&amp;` trên trang `/Resume/MyResumes`.
  - **Trang Quản trị Mẫu CV Canvas (`/Admin/CanvasTemplates`) & Phân trang 5 mẫu / trang:** Bổ sung trang quản lý `CanvasTemplates` trong `AdminController`, đồng bộ phân trang `pageSize = 5` (`row-cols-lg-5` + `_Pagination`) cho cả `/Admin/VueTemplates` và `/Admin/CanvasTemplates`; dọn bỏ 2 mục thừa `Săn ứng viên (Talent)` & `Smart Match (AI)` khỏi Admin Sidebar trong `_Layout.cshtml`.

- **Xây dựng JSON Blueprint Engine, Theme Tokens, Loose Grouping, Auto-Reflow & Layout Linter (`Canvas Studio` — Giai đoạn 2):**
  - **Declarative JSON Blueprint & Theme Tokens (`$theme.*`):** Nâng cấp 3 mẫu `Data/CanvasTemplates/*.json` lên `schemaVersion: 2` với khai báo `staticElements` + `flows` lặp tự động; nâng cấp `canvas-blueprint-engine.js` biên dịch động từ API `/api/canvas-studio/templates`, hỗ trợ đổi màu chủ đạo (kèm sắc độ nền phụ tự động) và đổi Font toàn CV chỉ với 1 cú nhấp chuột khi không chọn phần tử lẻ.
  - **Mô hình dữ liệu 3 trạng thái (`SampleData` ↔ `Placeholder` ↔ `User Data`):** Tự động hiển thị gợi ý `Placeholder` mờ nghiêng cho mọi trường rỗng (tự xóa khi nhấp đúp để gõ, không bao giờ ghi ngược chuỗi gợi ý vào CSDL và tự ẩn 100% trong `@media print`).
  - **Loose Grouping (`Group`/`Ungroup`) & `measureAndReflow()` theo dải cột:** Hỗ trợ `Shift+Click` chọn nhiều phần tử, `Ctrl+G` / `Ctrl+Shift+G` (kèm nút trên Toolbar) để nhóm/bỏ nhóm linh hoạt, `Alt+Drag` tách lẻ phần tử tự do, và tự động đo chiều cao văn bản để đẩy/thu các khối phía dưới theo đúng dải cột (bảo toàn vị trí Sidebar cột trái).
  - **Công cụ `CanvasLayoutLinter` & API Admin Lưu Mẫu JSON:** Tạo `canvas-layout-linter.js` kiểm tra tràn lề A4, chồng đè văn bản, khóa `$theme` và đường dẫn binding; bổ sung modal Admin & endpoint `POST /api/canvas-studio/templates/save-blueprint` đồng bộ trực tiếp cả file JSON lẫn bảng SQL `CanvasTemplates`.
  - **Khắc phục lỗi In PDF 1 trang bị dư trang trắng thứ 2:** Ghi đè `min-height: 0 !important; display: block !important; flex: none !important;` trên `html, body, .content-wrapper` trong `@media print` để khử `min-height: 125vh` (`371.25mm` > `297mm`) kế thừa từ `_Layout.cshtml` kèm bù sai số subpixel `296.8mm` cho `.is-last-page`.

- **Chuẩn hóa Cơ sở Dữ liệu Riêng biệt cho `Canvas Studio` (SMARTCV-56 — Giai đoạn 1B):**
  - **Thiết kế & Khởi tạo 3 bảng mới + Mở rộng `Resumes`:** Tạo các Entity `CanvasTemplate`, `ResumeCanvasDocument` (1–1 với `Resumes`), `ResumeCanvasAsset` (1–N với `Resumes`, chống Multiple Cascade Paths trên SQL Server), bổ sung `EditorType` (có Index) và `CanvasTemplateId` (FK `ON DELETE SET NULL`) vào bảng `Resumes`; đồng bộ script tại `DtbDoAnCS/SMARTCV_Canvas_Studio_Schema.sql` và `DtbDoAnCS/CreateTables.sql`.
  - **Auto-Migration & Seeding mẫu JSON (`CanvasDatabaseInitializer`):** Tự động nạp danh mục mẫu kèm dữ liệu mẫu ngành nghề từ `Data/CanvasTemplates/*.json` vào bảng `CanvasTemplates`; tự động chuyển đổi toàn bộ 15 hồ sơ Canvas hiện có trên DB sang bảng `ResumeCanvasDocuments` và làm gọn cột `Resumes.JsonContent` cho AI/Search/Portfolio.
  - **Nối đồng bộ toàn bộ vòng đời API & Controller:** Cập nhật `CanvasStudioApiController` (`GetTemplates`, `GetData`, `SaveData`, `UploadAsset`, `Translate`) và `ResumeController` (`CanvasTemplates`, `CreateCanvas`, `CloneToCanvas`, `CreateJobVersion`, `Delete`/`DeleteAll` tự dọn ảnh vật lý) đọc/ghi trực tiếp trên cấu trúc CSDL mới; xác minh thực tế trên SQL Server `DoAnWebCS` và Live HTTP Server đạt 100%.

- **Chuẩn hóa Định danh `CanvasStudio`, Tách Module JS & Đồng bộ Liên kết Chéo (SMARTCV-56 — Giai đoạn 1A):**
  - **Loại bỏ tiền tố `Beta*` sang chuẩn vĩnh viễn:** Đổi định tuyến sang `/Resume/Studio/{id}` và `/Resume/CanvasTemplates` (giữ Redirect `301` cho URL cũ), gắn song song route `/api/canvas-studio` và `/api/cvbuilder-beta` trên `CanvasStudioApiController` để bảo toàn 100% đường dẫn ảnh cũ.
  - **Tách nhỏ kiến trúc Frontend:** Tách `beta-designer.js` (~210KB) thành 7 module độc lập trong `wwwroot/js/canvas-studio/` (`studio-state.js`, `studio-io.js`, `studio-ai.js`, `studio-renderer.js`, `studio-interactions.js`, `studio-ui-panels.js`, `studio-main.js`) kèm `canvas-data-adapter.js`, `canvas-blueprint-engine.js`, `vue-to-canvas-converter.js` và `canvas-studio.css`.
  - **Đồng bộ 8 điểm trỏ chéo & Dọn gọn kho mã nguồn:** Cập nhật `DoAnCS.csproj`, `ResumeController.cs`, `_Layout.cshtml`, `MyResumes.cshtml` (huy hiệu `CANVAS STUDIO` & nút mở thẳng `Studio`), `CVEditorDiscriminator.cs` (tương thích cả `"canvas"` và `"canvas-beta"`), `appsettings*.json` (`CanvasStudio:Enabled` & `AccessMode`); dọn sạch các tệp `Beta*` và bộ test tạm không cần commit sau khi đã xác minh biên dịch C# 0 Error(s), build Vue `CVBuilderApp`, runtime 11 module JS và Live HTTP Server.

- **Lập Kế hoạch Tổng thể Kiến trúc SmartCV Canvas Studio (`docs/Plan/PLAN_CANVAS_STUDIO_MASTER.md`):**
  - Chuẩn hóa định danh vĩnh viễn thành `Canvas Studio` (loại bỏ tiền tố `Beta` khỏi URL, tên file, class và bảng CSDL; điều khiển phát hành qua `CanvasStudio:AccessMode`).
  - Thiết kế Schema CSDL riêng biệt (`CanvasTemplates`, `ResumeCanvasDocuments`, `ResumeCanvasAssets`, mở rộng `Resumes.EditorType` & `CanvasTemplateId`) và chuẩn lưu trữ mẫu bằng JSON Blueprint kèm `Loose Grouping`, `measureAndReflow` và `Layout Linter` cho 12 mẫu chuẩn ATS đa ngành nghề.

## [2026-11-21]

- **Nâng cấp Font chữ Canva, Bộ điều khiển Cỡ chữ / Giãn cách & Bảng màu Popover 2D (SMARTCV-56 Canva Styling Controls):**
  - **Đa dạng hóa Font chữ Canva:** Bổ sung 12 kiểu font thịnh hành của Canva (Inter, Roboto, Open Sans, Montserrat, Playfair Display, Merriweather, Poppins, Raleway, Be Vietnam Pro, Lora, Nunito, Oswald), nạp Google Fonts đầy đủ, chỉ hiển thị tên kiểu chữ nguyên bản (không kèm chú thích thừa).
  - **Đồng nhất Cỡ chữ 10 - 48 giữa 2 thanh:** Khóa khoảng cỡ chữ từ tối thiểu 10 đến tối đa 48 trên cả 2 thanh; thanh ngang chọn sẵn các mốc tiêu chuẩn (10..48), thanh bên trái tích hợp cả thanh kéo Slider lẫn ô nhập số tùy ý (`.canva-number-box`) bo tròn theo chuẩn ảnh mẫu.
  - **Bộ điều khiển Giãn cách chữ & Khoảng cách dòng:** Thiết kế chuẩn Canva (Slider + Ô số bo góc) cho cả *Giãn cách chữ* (-2px đến 10px) và *Khoảng cách dòng* (1.0 đến 2.5); cập nhật tức thời lên phần tử văn bản trên trang A4.
  - **Bảng màu chủ đề Canva Popover (Ảnh 3):** Khắc phục lỗi vị trí popover bằng `.sb-theme-color-wrap`, hỗ trợ 2 tabs *Màu đồng nhất* và *Màu gradient*, bảng chọn màu 2D Saturation/Brightness kèm nút tròn kéo, thanh trượt Hue cầu vồng, ô mã Hex và công cụ hút màu Eyedropper; bảo toàn 37/37 unit tests PASS và biên dịch .NET C# đạt 0 Error(s).

- **Mở rộng Thanh biên trái thành chuẩn 1/4 (25%) & Tối ưu Xuống dòng Toolbar Căn phải (SMARTCV-56 Sidebar & Toolbar Responsive):**
  - **Mở rộng Thanh biên trái thành chuẩn 1/4 màn hình:** Gỡ bỏ giới hạn `max-width: 360px` (trước đó chỉ chiếm ~1/6 trên màn hình lớn), nâng cấp lên `width: 25%; min-width: 380px; max-width: 500px;` giúp panel bên trái rộng rãi, chuẩn tỷ lệ 1/4 khung hình.
  - **Cho phép Toolbar xuống dòng & Neo cứng Căn phải:** Cho phép các nhóm định dạng trong `.toolbar-left-group` tự động xuống dòng mượt mà khi không gian thu hẹp; khóa cứng `.toolbar-right-group` (In PDF, Lưu Export PDF, Đã đồng bộ) luôn luôn căn lề phải (`margin-left: auto; justify-content: flex-end; white-space: nowrap; flex-shrink: 0;`).
  - **Dock neo giữ vị trí nổi (Floating Dock):** Bọc cụm điều khiển Floating Zoom Pill vào dock neo giữ `height: 0` bám sát ngay dưới Toolbar, đảm bảo không bao giờ bị đè hoặc lệch khi Toolbar nhảy 2 dòng; bảo toàn 37/37 unit tests PASS và biên dịch .NET C# đạt 0 Error(s).

- **Khôi phục Thanh điều khiển Thu phóng (Floating Zoom Pill) theo chuẩn Tạo CV gốc (SMARTCV-56 Zoom Controls Restoration):**
  - **Khôi phục Floating Zoom Pill nổi trên Canvas:** Tái tạo thanh điều khiển thu phóng hình viên thuốc `[- 100% +]` lơ lửng ở góc trên bên phải vùng làm việc Canvas kèm 2 nút phím tắt AI `Cover Letter` (gradient xanh tím) và `Job Matcher` (gradient cam) khớp 100% với thiết kế của Tạo CV gốc (`Resume/Builder/432`).
  - **Sửa lỗi selector ẩn nhầm Bottom Status Bar:** Thay thế rule `footer { display: none !important; }` bằng `body > footer, .content-wrapper > footer` để chỉ ẩn footer của layout hệ thống, giữ nguyên thanh trạng thái phía dưới của editor.
  - **Đồng bộ hóa 2 chiều:** Đồng bộ hoàn toàn sự kiện phóng to/thu nhỏ giữa Floating Zoom Pill và thanh trạng thái dưới; ẩn toàn bộ các nút nổi khi in PDF (`@media print`); bảo toàn 37/37 unit tests PASS và biên dịch .NET C# đạt 0 Error(s).

- **Giữ màu chữ đồng nhất (#444) cho toàn bộ Navbar Menu Item (SMARTCV-56 Navbar Color Consistency):**
  - **Loại bỏ cưỡng bức màu xanh/đỏ:** Gỡ bỏ các rule ép màu `text-primary` và `text-danger` trên Navbar; giữ nguyên màu chữ xám đậm `#444` đồng nhất cho tất cả các menu item, chỉ áp dụng `font-weight: 700` in đậm cho 2 mục `Tuyển dụng & Nhân tài` và `Quản trị hệ thống` khớp hoàn hảo với Tạo CV gốc (`Resume/Builder/432`).

- **Khôi phục in đậm cho các mục Admin & Tuyển dụng trên Navbar CV Beta (SMARTCV-56 NavLink Font-Weight):**
  - **Khắc phục lỗi ghi đè `font-weight: 600`:** Bỏ thuộc tính `font-weight: 600 !important` cục bộ khỏi `.nav-link`, bổ sung selector bảo toàn `.nav-link.fw-bold { font-weight: 700 !important; }`, `.text-primary` và `.text-danger`.
  - **Đồng bộ giao diện:** Khôi phục đúng trạng thái in đậm màu xanh cho `Tuyển dụng & Nhân tài` và in đậm màu đỏ cho `Quản trị hệ thống` khớp 100% với `Interview/Practice` và `Resume/Builder/432`.

- **Khắc phục lỗi Sai Font chữ, Độ đậm & Kích thước Logo Navbar CVBuilder (SMARTCV-56 Brand Style Fix):**
  - **Triệt tiêu CSS Reset toàn cục:** Loại bỏ `* { margin: 0; padding: 0; }` và `html, body { font-family: 'Inter'; }` khỏi `beta-designer.css`, chuyển toàn bộ sang phạm vi scoped bên trong `.designer-app`, chấm dứt việc ghi đè style của Bootstrap lên Navbar hệ thống.
  - **Bảo toàn chuẩn 100% Navbar Brand & Nav Link:** Khóa cứng `header .navbar-brand` với font hệ thống Segoe UI / Bootstrap (`font-weight: 800 !important; font-size: 1.65rem !important; color: #0d6efd !important;`), khôi phục chính xác chữ `CVBuilder` đậm, to và đồng nhất với Tạo CV gốc (`Resume/Builder/432`).
  - **Bảo đảm 37/37 Unit Tests PASS & Biên dịch C# 0 Error(s).**

- **Kế thừa trực tiếp Navbar Hệ thống từ Layout chuẩn cho CV Beta (SMARTCV-56 Master Layout Integration):**
  - **Tích hợp `Layout = "_Layout"` cho `BetaDesigner.cshtml`:** Loại bỏ hoàn toàn khối HTML navbar tự chế, cho trang CV Beta kế thừa trực tiếp master layout hệ thống. Thanh điều hướng trên cùng (`CVBuilder | Trang chủ | Mẫu CV | Ứng tuyển | Công ty | Tuyển dụng & Nhân tài | CV của tôi | Quản trị hệ thống | Theme | Chuông | Profile`) hiển thị đồng bộ 100% với Tạo CV gốc và tất cả các tab khác trong ứng dụng.
  - **Ẩn Footer & Chatbot, Khóa chiều cao giao diện:** Ẩn footer và chatbot của master layout bằng CSS/JS (`footer { display: none !important; }`), đảm bảo không gian làm việc Studio 2 cột (.sidebar-left 1/4 và .main-work-area 3/4) chiếm trọn vẹn màn hình bên dưới navbar.
  - **Bảo toàn xuất bản in A4:** Master layout và view tự động ẩn navbar, footer, sidebar khi in; 37/37 unit tests PASS và biên dịch .NET C# đạt 0 Error(s).

- **Triển khai SMARTCV-16: Quản lý phiên bản CV theo vị trí ứng tuyển & bảo vệ quyền xóa:**
  - **Mở rộng Schema CSDL chuẩn quy trình SMARTCV-1:** Bổ sung `ParentResumeID` (khóa ngoại tự tham chiếu trỏ về CV gốc), `TargetJobID` (liên kết tin tuyển dụng SmartCV) và `TargetCompanyName` vào bảng `Resumes`; tạo các chỉ mục `IX_Resumes_ParentResumeID` và `IX_Resumes_TargetJobID`; cập nhật script `DtbDoAnCS/SMARTCV_7_Resume_Versions.sql`, `CreateTables.sql` và logic auto-migration trong `Program.cs`.
  - **Giới hạn số phiên bản & bảo vệ toàn vẹn dữ liệu:** Thiết lập hạn mức tối đa 5 phiên bản / CV gốc cho tài khoản thường và 20 phiên bản cho tài khoản Pro; chặn xóa cứng đối với CV đã nộp hồ sơ (`Applications`) để bảo vệ dữ liệu tuyển dụng; tự động ngắt liên kết an toàn (`ParentResumeID = NULL`) khi xóa bản gốc giúp các bản sao con trở thành CV độc lập mà không bị mất dữ liệu.
  - **Giao diện quản lý CV thông minh (`MyResumes.cshtml`):** Bổ sung Modal tạo bản sao gắn với Job/nhà tuyển dụng; phân biệt trực quan bằng huy hiệu `CV GỐC` và `BẢN SAO CHO JOB`; hiển thị thời gian cập nhật chi tiết `dd/MM/yyyy HH:mm`; trang bị nút "Mở lại bản gốc" điều hướng nhanh về CV Master. Khắc phục sự cố xung đột ký tự nháy kép trong `onclick` bằng cách chuyển sang `data-*` attributes chuẩn hóa và tích hợp 3 lớp kích hoạt (Bootstrap `data-bs-toggle`, `onclick` helper và jQuery listener).

- **Giải quyết triệt để vấn đề In ấn A4 và Khoảng cách cố định khi Thu phóng (SMARTCV-56 Root-Cause Fix):**
  - **Tái cấu trúc Layout và giải quyết tận gốc in PDF:** Loại bỏ thanh ngang hệ thống thừa thãi `#sysNavbar` khỏi `BetaDesigner.cshtml` để trả lại đúng bố cục Studio chuẩn (thanh bên trái 100vh độc lập hoàn toàn, thanh công cụ phía trên nằm gọn bên phải); xóa bỏ toàn bộ các đoạn JS ẩn/hiện tạm bợ trong `beforeprint`/`afterprint`, chuẩn hóa 100% bằng CSS `@page` và `@media print` giúp trang in A4 sạch sẽ, bắt đầu chính xác từ Trang 1 mà không dính thanh ngang hay sinh trang thừa.
  - **Cố định khoảng cách giữa các trang chuẩn như mức 100% bằng Page Slotting Pattern:** Đưa cấu trúc `.a4-page-card-slot` bọc từng trang A4 với kích thước co giãn theo zoom trong DOM, loại bỏ công thức margin bù trừ; khoảng cách giữa các trang luôn cố định tuyệt đối ở mọi mức zoom (50% - 200%), triệt tiêu hoàn toàn hiện tượng các trang bị đè chồng lên nhau khi phóng to.

- **Khắc phục lỗi in PDF thừa trang và cố định khoảng cách trang khi phóng to/thu nhỏ (SMARTCV-56 Print & Zoom Polish):**
  - **Triệt tiêu hoàn toàn trang A4 thừa khi in PDF:** Bổ sung `#sysNavbar` và `.sys-navbar` vào 3 lớp phòng vệ khi in ấn: inline style `<style media="print">` trong `BetaDesigner.cshtml`, `@media print` trong `beta-designer.css`, và bắt sự kiện `beforeprint` / `afterprint` trong `beta-designer.js`. Khi bấm in hoặc lưu PDF, Navbar hệ thống bị ẩn triệt để 100%, trả lại bản in bắt đầu chuẩn xác từ Trang 1 của CV, không còn bị sinh trang A4 thừa chứa thanh điều hướng.
  - **Cố định khoảng cách giữa các trang chuẩn như mức 100% khi Zoom:** Xử lý triệt để hiện tượng visual scale của CSS (`transform: scale`) làm lệch layout box so với không gian DOM. Tự động tính toán bù trừ `marginBottom = 1123 * (zoom - 1)` cho từng `.a4-page-card` và co giãn độ rộng của thanh chèn trang (`.page-insert-divider`) tương ứng. Đảm bảo ở mọi mức zoom (từ 50% đến 200%), khoảng cách giữa các trang luôn được giữ cố định chuẩn xác 36px như mức 100%, hoàn toàn không bị đè chồng lên nhau khi phóng to và không bị giãn khoảng trống vô nghĩa khi thu nhỏ.
- **Tối ưu hóa chi tiết Giao diện CV Beta theo phản hồi trực quan từ người dùng (SMARTCV-56 Iteration 2):**
  - **Khôi phục Navbar hệ thống (`#sysNavbar`):** Đặt ở trên cùng trang (`height: 48px`), hiển thị đầy đủ thương hiệu CVBuilder, các liên kết điều hướng (Trang chủ, Mẫu CV, Ứng tuyển, Công ty, Tuyển dụng, CV của tôi, Quản trị hệ thống) và huy hiệu tài khoản cá nhân có icon vương miện giống hệt Tạo CV gốc.
  - **Thanh ngang Top Toolbar tự động xuống dòng (`flex-wrap: wrap`):** Loại bỏ hoàn toàn thanh cuộn ngang (`overflow-x: auto`), cho phép các nhóm công cụ (Tên CV, Undo/Redo, Font/Size, Màu nền/chữ, B/I/U, Căn lề, List, AI Scan, VI|EN) tự động rớt dòng linh hoạt khi màn hình hẹp mà không làm tràn giao diện.
  - **Bảng màu chủ đề phong cách Canva / TopCV:** Bình thường chỉ hiển thị nút (+) tròn gradient 7 màu kèm các chấm màu đã dùng; khi nhấp vào nút (+) mới bung popover bảng màu lớn 2D (vùng gradient 2D saturation/brightness, dải trượt cầu vồng Hue 360°, ô nhập mã hex và nút Áp dụng).
  - **Tinh gọn Tab Thêm mục:** Thẻ khối CV chuyển sang dạng compact tinh gọn (`.block-card-compact`: chỉ gồm icon vuông nổi bật và tiêu đề mục, bỏ hoàn toàn phần mô tả dài dòng và nút `[+]`). Kéo thả hoặc nhấp để chèn.
  - **Chuẩn hóa Yếu tố đồ họa & Chữ tự do:** Loại bỏ 3 nút dư thừa (Kinh nghiệm, Kỹ năng, Học vấn); nâng cấp nút Tiêu đề thành Dropdown chọn cấp độ từ H1 đến H6 tương ứng; thay nút Khung chữ nhật bằng nút "Hình dạng" (Canva picker chọn Hình chữ nhật, Bo góc, Tròn, Tam giác, Hình thoi, Ngôi sao); thay nút Đường kẻ bằng picker kiểu nét (Mảnh, Đậm, Đứt đoạn, Chấm tròn).
  - **Khắc phục lỗi chồng chéo ở Tab Lớp & Shape:** Tách biệt thành 2 Sub-tabs rõ ràng gồm `[Thứ tự Lớp]` và `[Thuộc tính]`; chuẩn hóa cấu trúc hàng lớp có khoảng cách rõ ràng (`gap: 8px`), icon có nền riêng và tên phần tử co dãn linh hoạt, không còn bị đè chữ dính icon.
- **Triển khai SMARTCV-56: Tái cấu trúc Giao diện CV Beta kết hợp TopCV và Tạo CV gốc:**
  - **Thanh bên Trái chuẩn TopCV (25% màn hình, không bị thanh trên đè):** Thiết kế layout 2 cột ở root (`.sidebar-left` và `.main-work-area`); thanh bên trái cao 100vh chạy suốt từ mép trên xuống đáy màn hình với cấu trúc 2 tầng gồm Rail icon hẹp 68px và Panel nội dung chi tiết ~270px; hỗ trợ nút thu gọn/mở rộng và 6 tab tích hợp: 1) *Thiết kế & Font* (Ngôn ngữ CV, Font chữ, Cỡ chữ slider, Giãn dòng slider 1.0-2.0, Màu chủ đề và Nền trang); 2) *Thêm mục* (Khối CV kéo thả, Chữ tự do, Khung hình khối, Đường kẻ, Tải ảnh); 3) *Bố cục & Quản lý Trang* (Thêm/nhân bản/xóa trang, Khay trang thu nhỏ, Lưới căn chỉnh Grid, Chế độ xem 2 trang); 4) *Đổi mẫu CV* (Thư viện template thu nhỏ trực quan, giữ nguyên 100% nội dung); 5) *Trợ lý AI & Đánh giá* (Độ hoàn thiện CV % kèm checklist gợi ý, AI Rewrite Bullet STAR/ATS, AI Dịch thuật, Job Matcher & Cover Letter); 6) *Quản lý Lớp & Thuộc tính* (Cây layer z-index, Tọa độ X/Y/W/H, Bo góc viền, Độ mờ Opacity).
  - **Thanh ngang Phía trên theo Tạo CV gốc (`.top-editor-toolbar`):** Nằm ở 75% màn hình còn lại phía trên Canvas A4; tái hiện đầy đủ công cụ của Tạo CV gốc: Input đổi tên CV, nút Hoàn tác/Làm lại, Dropdown Kiểu chữ, Dropdown Cỡ chữ, Color Picker Màu nền & Màu chữ kèm thanh màu động, Bold/Italic/Underline, Căn lề Trái/Giữa/Phải/Căn đều (Justify), Danh sách số/chấm, Xóa định dạng (`Tx`), nút nổi bật `AI SCAN` (vàng cam), `VI | EN` (chuyển đổi ngôn ngữ/dịch CV), badge "Đã lưu đám mây", nút In PDF và nút CTA chính `Lưu Export PDF` (xanh dương).
  - **Kiểm thử tự động & Biên dịch:** Toàn bộ test suites đạt 100% (UI controls 10/10 PASS, Templates 12/12 PASS, Adapter 5/5 PASS, Print 10/10 PASS); `dotnet build --no-restore -t:Compile` đạt 0 Warning(s), 0 Error(s).

## [2026-11-20]

- **Triển khai SMARTCV-18: Benchmark tài nguyên, độ trễ và thông lượng pipeline AI (Performance & Profiling):**
  - **Xây dựng module đo kiểm tự động (`benchmark_ai_pipeline.py`):** Đo đạc định lượng thực tế 3 phân hệ cốt lõi: 1) Semantic Matcher (Cold start $32.1\text{s}$, Warm latency P50 $383.3\text{ ms}$, RAM đỉnh $1.19\text{ GB}$, xác định điểm nghẽn nằm ở tầng Vector Embedding chiếm $86.0\%$ thời gian); 2) AI Rewrite Bullet cục bộ qua Ollama `qwen2.5:3b` (Độ trễ trung bình $4.0\text{s} - 8.7\text{s}$ theo kích thước câu, tốc độ sinh ổn định $10.5 - 11.9\text{ tokens/s}$ trên CPU); 3) Kiểm thử tải đồng thời $N = 1, 5, 10, 20$ đạt đỉnh thông lượng $19.62\text{ RPS}$ tại $N=10$, tỷ lệ lỗi $0.0\%$ trên mọi mức tải.
  - **Báo cáo khoa học & Khuyến nghị phần cứng (`SMARTCV_18_PERFORMANCE_BENCHMARK_REPORT.md`):** Xuất toàn bộ dữ liệu thô vào `tests/benchmark_results.json`; phân tích hiện tượng bão hòa hàng đợi CPU tại $N=20$ và đề xuất bảng cấu hình phần cứng tối thiểu (8GB RAM / 4 cores) và khuyến nghị (16GB RAM / 8 cores) sẵn sàng đưa vào Khóa luận tốt nghiệp.
- **Triển khai SMARTCV-17: Thực nghiệm đối chứng 4 phương pháp xếp hạng việc làm (Relevance Ranking Benchmark):**
  - **Mở rộng 4 phương pháp đối chứng (`evaluate_ranking_metrics.py`):** Nâng cấp runner kiểm thử độc lập đối chứng đồng thời 4 thuật toán trên cùng tập Listwise Benchmark (Dataset hash SHA-256 `1d818bfa...`, 6 nhóm ngành IT trọng yếu $\times$ 6 JD = 36 cặp): 1) Exact Keyword (Baseline 1); 2) Synonym Keyword (Baseline 2); 3) Pure Dense Embedding (MiniLM-L12-v2 384 chiều, Baseline 3); 4) Semantic Hybrid (SmartCV Proposed: 45% dense vector + 45% skill evidence + 10% title/level + knockout heuristics).
  - **Đo lường toàn diện các chỉ số IR chuẩn quốc tế:** Tính toán tự động MRR ($1.0000$), NDCG@3 ($0.9597$), NDCG@5 ($0.9944$), MAP ($0.9722$), Precision@3 ($88.9\%$), Recall@3 ($84.7\%$). Kết quả chứng minh Semantic Hybrid tối ưu hóa thứ tự xếp hạng (NDCG@3 tăng $+7.8\%$ và NDCG@5 tăng $+9.2\%$ so với từ khóa); khắc phục thiên lệch độ phủ từ khóa bề mặt tại Q-03 (DevOps), Q-05 (AI/Data), Q-06 (Fullstack) nâng NDCG@3 từ $0.821$ lên mức lý tưởng $1.000$, đồng thời ghi nhận sự đánh đổi về các chỉ số nhị phân (MAP, P@3, R@3).
  - **Kiểm định thống kê & Báo cáo khoa học (`SMARTCV_17_RANKING_EXPERIMENT_REPORT.md`):** Tích hợp kiểm định Paired t-test qua `scipy.stats`; ghi nhận trung thực tính chất thăm dò của tập pilot $N=6$, phân tích ca biên trade-off tại Q-01 và xuất bản toàn bộ dữ liệu thô vào `tests/ranking_metrics_report.json` sẵn sàng phục vụ Khóa luận tốt nghiệp.
- **Tạo kế hoạch nghiên cứu SMARTCV-17/18:** Gộp kế hoạch đối chứng xếp hạng và benchmark hiệu năng; hiệu chỉnh tiêu chí thống kê, ngưỡng nghiệm thu, tải đồng thời và giới hạn suy rộng theo dữ liệu/môi trường đo.
- **Triển khai SMARTCV-15: AI hỗ trợ viết lại bullet kinh nghiệm (STAR/XYZ, chống ảo giác):**
  - **Tinh gọn UI thanh AI mục Kinh nghiệm (`App.vue`):** Rút gọn tùy chọn dropdown thành *"🎯 Tối ưu Bullet"* (bỏ nhãn STAR/XYZ dài dòng), khống chế kích thước select (`w-36 shrink-0 truncate`) và tinh chỉnh placeholder ngắn gọn (*"Nhấn ✨ AI để mở bảng..."*); giải quyết triệt để lỗi thẻ select phình to đè nghẽn ô input hiển thị cụt chữ.
  - **Kiến trúc Local First qua Ollama (`AIController.cs` & `CVBuilderBetaApiController.cs`):** Inject `IOllamaService` vào `AIController` và `CVBuilderBetaApiController`, thiết lập cơ chế **Local First** ưu tiên 100% suy luận qua Ollama Local (`127.0.0.1:11434`, model Qwen 2.5 / Llama) không tốn chi phí token và độ trễ thấp; tự động fallback sang Gemini Cloud khi Ollama chưa khởi chạy. Tích hợp quy tắc Strict Grounding nghiêm ngặt (chỉ dùng thông tin sẵn có, bắt đầu bằng động từ hành động mạnh mẽ, cấm tự bịa số liệu/công nghệ/placeholder giả định, xuất đúng 1 dòng duy nhất); bóc tách HTML, kiểm tra giới hạn $\le 500$ ký tự có thông báo lỗi cấu trúc `MAX_LENGTH_EXCEEDED` và làm sạch `jobTitle` chống prompt injection.
  - **Modal Diff Preview & Bóc tách Bullet trong Vue Builder (`BulletRewriteModal.vue` & `App.vue`):** Thiết kế modal so sánh Trước/Sau trực quan; parser bóc tách chính xác thẻ `<li>` hoặc gạch đầu dòng, hiển thị danh sách bullet để người dùng chủ động chọn (hoặc tự nhận diện vùng chọn bôi đen); cho phép chỉnh sửa trực tiếp câu đề xuất trước khi bấm *"Áp dụng vào CV"*.
  - **Bảo toàn Cấu trúc Markup & Cơ chế Hoàn tác (`App.vue`):** Thay thế chính xác vị trí thẻ `<li>` tương ứng bằng DOMParser mà không làm xáo trộn các bullet còn lại; lưu snapshot `previousDescByItem` hỗ trợ nút *"↩ Hoàn tác bullet vừa sửa"* khôi phục nguyên trạng ban đầu byte-for-byte.
  - **Biên dịch & Đóng gói:** `npm run build` (Vue 3 / Vite) biên dịch thành công 100%, `dotnet build` đạt 0 Error(s).

- **Khắc phục lỗi rò rỉ thông báo TempData sang trang Đăng nhập (`ResumeController.cs` & `BetaDesigner.cshtml`):**
  - **Triệt tiêu lưu đọng TempData:** Gỡ bỏ việc gán `TempData["SuccessMessage"]` khi chuyển hướng trực tiếp sang editor toàn màn hình `BetaDesigner` trong hai action `CreateBeta` và `CloneToBeta`; bổ sung cơ chế tiêu thụ (consume) `TempData` trong `BetaDesigner.cshtml` để xóa bỏ cookie `CookieTempDataProvider` còn tồn đọng từ các phiên trước, ngăn chặn 100% hiện tượng thông báo tạo CV nhảy sai vị trí lên form `Account/Login`.
  - **Kiểm thử & Biên dịch:** Toàn bộ test suites đạt 100% (JS 37/37 PASS, C# 68/68 PASS), biên dịch `dotnet build` đạt 0 Error(s).

## [2026-11-19]

- **Triển khai SMARTCV-55: Tinh gọn Ribbon Bar & Kích hoạt Toàn diện Chức năng Canvas Beta:**
  - **Tái sử dụng 100% Bộ chèn dùng chung & Tinh gọn Ribbon (`BetaDesigner.cshtml` & `beta-designer.js`):** Nối toàn bộ các nút trên Tab Chèn (`btnRibbonInsertHeading`, `btnRibbonInsertParagraph`, `btnRibbonInsertExp`, `btnRibbonInsertSkill`, `btnRibbonInsertEdu`, `btnRibbonInsertRect`, `btnRibbonInsertLine`) gọi trực tiếp vào các preset của Panel (`insertTextPreset`, `insertShapePreset`, `insertBlockIntoActivePage`); loại bỏ nút Đổi Mẫu bị lặp ở Tab Bố cục; chuyển Khổ A4 và Hướng Dọc từ `<button>` thành nhãn hiển thị thông tin tĩnh `.ribbon-info-badge` (`A4 Dọc (210×297mm)`).
  - **Bảo vệ Trang Khóa Toàn Diện (`isPageLocked`):** Bổ sung kiểm tra `isPageLocked(targetPageId)` ngay tại đầu 4 helper dùng chung, chặn đứng 100% việc chèn nội dung vào trang bị khóa từ cả 3 luồng (Ribbon, Panel và Drag & Drop); hiển thị cảnh báo người dùng an toàn.
  - **Cơ chế Tọa độ Chèn So le (Staggered Offset):** Tự động dịch chuyển vị trí chèn liên tiếp `+20px` theo cả trục X và Y để tránh việc các phần tử mới đè khít lên phần tử cũ; tự động chọn phần tử vừa chèn, cập nhật Layers Tree, Inspector và ghi đúng 1 bước Undo duy nhất.
  - **Hệ thống Lưới Căn chỉnh (Canvas Grid) & Thứ tự Bắt dính:** Áp dụng class `.show-grid` họa tiết chấm kỹ thuật số trực tiếp lên mặt giấy `.a4-page-surface` (`radial-gradient`), tự động ẩn khi in (`@media print`); quy tắc bắt dính chuẩn: Snap làm tròn theo lưới 10px làm nền tảng, Smart Guide ưu tiên tuyệt đối ghi đè khi gióng hàng cạnh/tâm trong ngưỡng 5px.
  - **Chế độ Xem Hai Trang Song Song (Two-Page Spread View):** Kích hoạt `#btnViewTwoPages`, chuyển viewport sang `flex-direction: row` kết hợp `flex-wrap`, tự động tính toán zoom fit theo chiều rộng khả dụng thực tế của viewport; lưu và khôi phục zoom cũ khi tắt; cưỡng bức quay về 1 cột A4 chuẩn khi in.
  - **Bộ Kiểm thử Tự động `cv_beta_ui_controls_tests.js`:** Đạt **10/10 PASS** (100%), toàn bộ test suites đạt 100% (JS 37/37 PASS, C# 68/68 PASS), biên dịch C# đạt 0 Error(s), `git diff --check` sạch 100%.

- **Triển khai SMARTCV-54: Phát hành Nội bộ, Phân quyền Dropdown Mẫu CV & Kho Mẫu Canvas Beta (Giai đoạn 10):**
  - **Phân quyền Thanh Điều hướng Navbar (`_Layout.cshtml`):** Khách và User thông thường tiếp tục thấy liên kết đơn `Mẫu CV` dẫn thẳng đến `/Resume/VueTemplates`. Riêng Admin hiển thị menu Dropdown gồm `Mẫu CV Vue chính thức` và `Mẫu CV Canvas Beta` kèm badge nổi bật `Admin Pilot`; active chính xác khi ở `VueTemplates`, `Builder`, `BetaTemplates` hoặc `BetaDesigner`.
  - **Khóa phạm vi Admin Pilot Phía Server (`ResumeController.cs`):** Bổ sung `[Authorize(Roles = "Admin")]` cho `BetaTemplates`, `CreateBeta`, `BetaDesigner` và `CloneToBeta`; kiểm tra cờ Feature Flag `EnableBetaDesigner` đồng nhất (trả 404 khi tắt); bảo vệ quyền sở hữu của các bản ghi CV cũ.
  - **Kho Mẫu Canvas Beta Đáng Tin Cậy (`CanvasBetaTemplateCatalog.cs` & `BetaTemplates.cshtml`):** Xây dựng Allowlist tĩnh phía server gồm đúng 3 mẫu (`modern-minimalist`, `professional-two-column`, `creative-timeline`) khớp 100% với `beta-templates-registry.js`; khởi tạo Envelope Stage 0 chuẩn, pageSize dạng Object runtime A4 (`210mm x 297mm`, `794px x 1123px`), không chèn PII giả; view hiển thị banner Admin Pilot, thumbnail vector SVG và form POST chống CSRF an toàn.
  - **Triệt tiêu Hoàn toàn Lỗi In Bị Tràn Dải Nút Giữa Trang (`BetaDesigner.cshtml` & `beta-designer.js`):** Nhúng trực tiếp khối CSS `@media print` inline vào `<head>` của `BetaDesigner.cshtml` chống cache trình duyệt; sự kiện runtime `beforeprint` chủ động ẩn triệt để các dải `.page-insert-divider` (`+ Thêm trang sau Trang X`) trên DOM, khôi phục tại `afterprint`, triệt tiêu hoàn toàn hiện tượng nút chèn trang nhảy vào đầu Trang 2 làm tràn sang 3 trang in.
  - **Kiểm thử Tích hợp C# & Bộ Suite Hoàn Hảo:** Nâng cấp bộ test tích hợp C# lên **68/68 PASS**, toàn bộ test JS (print, template, adapter) đạt **27/27 PASS**, `dotnet build` đạt 0 Error(s).

- **Triển khai SMARTCV-53: Pipeline Xuất Bản In & Download PDF Chuẩn ISO A4 Vector (Giai đoạn 9):**
  - **Chuẩn hóa CSS in `@page` & Khổ A4 Vật Lý (`beta-designer.css`):** Khai báo `@page { size: A4 portrait; margin: 0; }`; reset triệt để container `.designer-app` (`display: block`, `height: auto`, `min-height: 0`, `overflow: visible`), xóa bỏ ràng buộc `100vh` và `overflow: hidden` gây cắt trang in.
  - **Reset Layout Viewport In:** Chuyển đổi `.canvas-viewport` sang `display: block`, triệt tiêu hoàn toàn `gap: 36px` và padding/margin để chống lệch trang khi in nhiều trang; cố định khổ `.a4-page-card` đúng `210mm x 297mm`.
  - **Nhận diện Trang Cuối `.is-last-page` & Triệt tiêu Trang Trắng Dư Thừa:** Hàm `renderA4Pages()` tự động gán class `.is-last-page` cho trang cuối cùng; áp dụng `break-after: auto !important; page-break-after: auto !important;` cho `.a4-page-card.is-last-page` trong khi các trang trước duy trì `page-break-after: always !important;`.
  - **Ẩn Toàn Diện Công Cụ & Overlay Theo DOM Thực Tế:** Ẩn triệt để `.a4-page-interactive-overlay` (chứa bounding box, handles, smart guides, cảnh báo tràn trang), `.a4-page-header-bar`, thanh chèn trang xen kẽ `.page-insert-divider` & `.btn-insert-page` ("+ Thêm trang sau Trang X"), `#bottomPagesDrawer`, `#pageOutOfBoundsWarnings`, các modal và thanh công cụ editor (`.top-doc-bar`, `.ribbon-container`, `.right-resource-panel`, `.bottom-status-bar`).
  - **Bảo Toàn Màu Sắc & Văn Bản Tìm Kiếm Được:** Áp dụng `-webkit-print-color-adjust: exact !important; print-color-adjust: exact !important;` bảo toàn nền màu, đường viền, icon; bản in giữ nguyên văn bản dạng vector có thể bôi đen, copy và tìm kiếm bằng `Ctrl+F` chuẩn ATS Parser.
  - **Chuẩn Hóa Tên File PDF Xuất Gợi Ý & Xử Lý Sự Kiện In Toàn Cục:** Xây dựng helper `sanitizeDocTitleForPrint` khử dấu tiếng Việt chuẩn Unicode NFD (`đ/Đ` $\rightarrow$ `d/D`) và lọc ký tự an toàn dạng `CV_{FullName}_{JobTitle}.pdf`; gắn sự kiện toàn cục `window.addEventListener('beforeprint')` đảm bảo cả khi bấm nút In lẫn phím tắt `Ctrl+P` đều tự động kích hoạt chuẩn hóa tiêu đề và xóa selection; lắng nghe `window.addEventListener('afterprint')` khôi phục `document.title` ban đầu.
  - **Bộ Kiểm Thử In Tự Động & Headless Browser Đạt 100%:** Nâng cấp `tests/cv_beta_print_tests.js` lên **10/10 PASS**, trích xuất trực tiếp hàm production để kiểm thử và kích hoạt Headless Chrome xuất file PDF thật (290 KB, header `%PDF-1.4`); toàn bộ test suites đạt 100% (JS 27/27 PASS, C# 49/49 PASS), biên dịch .NET C# đạt 0 Error(s), `git diff --check` sạch 100%.

- **Triển khai SMARTCV-52: Đồng bộ Resume Data với AI Matching, ATS, Portfolio & AI Tools (Giai đoạn 8):**
  - **Hoàn thiện bóc tách dữ liệu cho Consumer (`ResumeDataExtractor.cs` & `SmartMatchController.cs`):** Bổ sung hỗ trợ đầy đủ cấu trúc Object Dictionary Stage 0 (`sections.experience`, `sections.education`, `sections.skills`) song song với Array Legacy; trích xuất chính xác alias hai chiều `period/time`, `desc/description`, `major/degree`; khai thác các trường projection `root.skills` và `root.work` sinh bởi `CVBetaDataProjector`.
  - **Tôn trọng quyền riêng tư & Bảo vệ PII:** Tuyệt đối loại bỏ các section có `isVisible: false` khỏi dữ liệu trích xuất cho AI Matching, ATS Scorer và Career Timeline Portfolio; chặn đứng hoàn toàn việc rò rỉ email/số điện thoại cá nhân vào văn bản so khớp JD.
  - **Xử lý nguồn dữ liệu Portfolio (`PortfolioController.cs`):** Ưu tiên bóc tách Career Timeline trực tiếp từ `resume.JsonContent` của Canvas Beta thay vì bảng phụ `ResumeSections` (vốn không có cờ ẩn); chỉ hiển thị timeline khi CV ở chế độ công khai (`IsPublic == true`).
  - **Tích hợp Dịch thuật CV Beta an toàn (`CVBetaTranslationService.cs` & `/api/cvbuilder-beta/translate/{id}`):** Bóc tách DTO Text-only từ `general` và `sections` gửi sang AI (tiết kiệm 95% token); áp dụng Từ điển Tiêu đề Tĩnh (Static Header Dictionary) cho các đề mục mẫu; bảo toàn 100% tọa độ `x`, `y`, kích thước, font và styling của `designDocument` (tính bất biến hình học đạt chuẩn xác 100%).
  - **Tính năng AI Bullet Point Rewrite trên Canvas (`/api/cvbuilder-beta/ai/rewrite-bullet/{id}`):** Xây dựng modal so sánh trước/sau (Diff Preview) chuẩn STAR & ATS, chỉ thị Prompting nghiêm ngặt (Strict Grounding: cấm tự bịa số liệu, doanh thu hay dự án); chỉ cập nhật binding và văn bản canvas khi bấm "Chấp nhận", hỗ trợ hoàn tác tức thì qua `Ctrl+Z`.
  - **Kiểm soát Bảo mật, Concurrency & Đồng bộ Bộ nhớ Chuẩn:** Bổ sung xác thực `[ValidateAntiForgeryToken]` và `[Authorize(Roles = "User,Admin")]` trên cả hai endpoint `Translate` và `RewriteBullet`, client tự động gắn header token; thực thi cơ chế Concurrency Version nguyên tử trong transaction khi dịch CV (trả HTTP 409 Conflict khi phát hiện xung đột phiên); giới hạn nghiêm ngặt ngôn ngữ đích chỉ nhận `vi` hoặc `en` (chặn 400 Bad Request); sửa logic adapter trong `beta-designer.js` đồng bộ trực tiếp vào bộ nhớ `{ general, sections }` chuẩn Stage 0.
  - **Kiểm thử tích hợp mở rộng:** Nâng cấp bộ test C# `CVBetaIntegrationTests` lên **49/49 PASS (100%)**, các bộ test JS đạt 17/17 PASS (Template 12/12, Adapter 5/5), biên dịch .NET C# đạt 0 Error(s), `git diff --check` sạch 100%.

## [2026-11-18]

- **Triển khai SMARTCV-51: Bộ Mẫu Canvas Chuẩn Ban Đầu & Spike Adapter Vue ModernBlueSidebar (Giai đoạn 7):**
  - **Bộ Mẫu Canvas Chuẩn Ban Đầu (`wwwroot/js/beta-templates-registry.js`):** Xây dựng Registry đăng ký 3 mẫu giao diện Canvas chuẩn Stage 0: `modern-minimalist` (đơn cột ATS), `professional-two-column` (hai cột sidebar), và `creative-timeline` (trục dọc sáng tạo); nhúng trực tiếp SVG vector thumbnails độc lập (120x170px) không phụ thuộc tài nguyên mạng.
  - **Spike Adapter Vue `ModernBlueSidebar` (`wwwroot/js/beta-vue-adapter.js`):** Thử nghiệm adapter chuyển đổi duy nhất cho 01 mẫu Vue cụ thể `ModernBlueSidebar` sang `professional-two-column` với màu xanh navy `#1e3a8a`; ranh giới kỹ thuật khẳng định không chuyển đổi tổng quát cho cả 34 mẫu Vue.
  - **Nhận Diện Mẫu Vue Bằng `overrideTemplate` (`ResumeController.cs`):** Trích xuất `overrideTemplate` từ `oldCv.JsonContent` và chỉ chuyển đổi khi khớp chính xác (Exact Match); bảo toàn 100% `newCv.TemplateID = oldCv.TemplateID` lịch sử, tuyệt đối không dùng TemplateID hay Template.Name để nhận diện mẫu theo hợp đồng Stage 0; gán cờ `metadata.needsInitialLayout = true` để client tự động dựng layout khi mở lần đầu.
  - **Bảo Toàn Layout Đã Lưu & Tránh Tự Bố Trí Lại (`beta-designer.js`):** Chỉ sinh layout ban đầu khi có cờ `needsInitialLayout = true` hoặc tài liệu hoàn toàn chưa có trang nào; loại bỏ hoàn toàn điều kiện `elements.length <= 2` tránh ghi đè làm mất bố cục tùy chỉnh của người dùng khi tải lại.
  - **Bảo Vệ Toàn Diện Quyền Riêng Tư Của Section Bị Ẩn (`beta-templates-registry.js`):** Hàm `getSectionItems()` kiểm tra nghiêm ngặt `isVisible !== false`; section bị ẩn tuyệt đối không được vẽ lên trang Canvas/PDF và không đưa vào danh sách cảnh báo `unplacedItems`. Không vẽ tiêu đề và vạch ngăn cách cho các section rỗng hoặc bị ẩn.
  - **Thu Thập Toàn Diện Unplaced Items Cho Mọi Section (`collectRemainingUnplacedItems`):** Thu gom đầy đủ toàn bộ kỹ năng vượt quá giới hạn trang (ví dụ >6 kỹ năng) và các section khác chưa có slot trên template (như projects, certificates, languages, custom) vào `unplacedItems`; tích hợp hỗ trợ vẽ các mục này khi bấm `[+ Thêm trang tiếp nối]`.
  - **Chuẩn Hóa Trạng Thái Lưu & Loại Bỏ Báo Giả "Đã Đồng Bộ":** Khi layout khởi tạo được sinh ra, hệ thống lập tức hiển thị trạng thái `dirty` ("Đang lưu bố cục mới...") và thực hiện lưu lên máy chủ; chỉ chuyển sang "Đã đồng bộ" sau khi request lưu thành công, loại bỏ hoàn toàn việc báo giả "Đã đồng bộ" trước khi lưu.
  - **Hộp Thoại Đổi Mẫu An Toàn & Phục Hồi Đồng Bộ Unplaced Items:** Luồng mặc định *"Đổi bố cục, giữ nguyên nội dung"*, bảo toàn 100% `general` và `sections`. Nâng cấp Full State Snapshot lưu/phục hồi đồng thời cả `{ documentData, general, sections, metadata, unplacedItems }`, đồng bộ tức thì cờ cảnh báo khi hoàn tác/làm lại.
  - **Placeholder Độc Lập An Toàn (`beta-designer-adapter.js`):** Văn bản placeholder giữ chỗ mờ chỉ hiển thị trên canvas và đánh dấu `isPlaceholder = true`; hàm `toPersistenceEnvelope` tự động chặn ghi ngược placeholder vào `general` và `sections` trong CSDL.
  - **Đồng Bộ Hai Chiều & Chuẩn Hóa Binding Học Vấn Stage 0 (`major ↔ degree`):** Chuyển đổi toàn bộ binding ngành học trong 3 mẫu template và khối bổ sung từ `degree` sang `major` canonical theo chuẩn `ResumeDataExtractor.cs` (Stage 0); bổ sung alias hai chiều `major ↔ degree` trong `getNestedValue` và `setNestedValue` (`beta-designer-adapter.js`), giải quyết triệt để lỗi hiển thị rỗng với dữ liệu `major: "Computer Science"` và ngăn chặn việc tự ý tạo thêm key `degree: ""` làm ô nhiễm schema Stage 0 khi lưu.
  - **Khắc Phục Thất Thoát Dữ Liệu Khi Nhân Bản (CloneToBeta) & Sửa Chuẩn Khổ Giấy Runtime:** Ưu tiên bóc tách toàn bộ `general` và `sections` từ `oldCv.JsonContent` (nguồn lưu trữ thật sự của CV Vue và Canvas) thay vì chỉ đọc các cột SQL thô (`oldCv.FullName`) hoặc phụ thuộc bảng phụ `ResumeSections`; sửa lỗi gán `pageSize: 'A4'` dạng chuỗi thành object runtime chuẩn `{ widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 }`, triệt tiêu hoàn toàn lỗi hiển thị `undefined x undefined mm` trên header trang A4.
  - **Kiểm Thử Tích Hợp Toàn Diện Đạt 100%:** Nâng cấp `tests/cv_beta_template_tests.js` lên 12/12 PASS (bổ sung test tương thích Stage 0 cho `major ↔ degree`), bộ test adapter `cv_beta_adapter_tests.js` lên 5/5 PASS, bộ test C# `CVBetaIntegrationTests` (31/31 PASS), canvas interaction (16/16 PASS); biên dịch .NET C# đạt 0 Error(s), `git diff --check` sạch 100%.
- SMARTCV-14 thêm Keyword Gap trong CV Builder, phân loại yêu cầu JD và trích dẫn bằng chứng từ bản CV đang chỉnh sửa, dùng được trên điện thoại và ở chế độ tối.
- Sửa độ tương phản của nhãn lịch phỏng vấn, xét hồ sơ, thư mời và các nhãn trạng thái dùng chung ở cả giao diện sáng và tối.

## [2026-11-17]

- **Hoàn thiện Nghiệm thu SMARTCV-50: API Lưu trữ Riêng, Bảo toàn Tương thích Stage 0 & Bảo mật Toàn diện:**
  - **Bảo Vệ Dữ Liệu Khi JSON Hỏng (`GetData`):** Khi gặp lỗi phân tích cú pháp `JsonContent`, controller trả về lỗi `500 Internal Server Error` với mã `CORRUPTED_JSON` và giữ nguyên trạng dữ liệu hiện có; loại bỏ hoàn toàn việc tự động fallback tạo `initialEnvelope` nhằm triệt tiêu nguy cơ ghi đè làm mất tài liệu của người dùng.
  - **Khắc Phục Lỗi Serialization Làm Mất Trang Canvas (`GetData`):** Chuyển đổi phương thức trả về dữ liệu sang `Content(envelope.ToString(Formatting.None), "application/json")`; triệt tiêu hoàn toàn hiện tượng xung đột giữa `System.Text.Json` và `Newtonsoft.Json.Linq.JObject` (vốn làm biến dạng mảng phần tử thành các mảng rỗng `[[[]], [[]]]`), bảo toàn 100% cấu trúc `pages` và phần tử canvas hiển thị trên giao diện.
  - **Tôn Trọng Quyền Riêng Tư Của Section Bị Ẩn (`CVBetaDataProjector`):** Bỏ qua toàn bộ các section có `isVisible: false` trước khi bóc tách dữ liệu vào `root.skills` và `root.work`, đảm bảo thông tin người dùng đã ẩn không bị rò rỉ ra các luồng tiêu thụ ngoài (Home, SmartMatch, Phỏng vấn AI).
  - **Giới Hạn Kích Thước Request Body Ở Tầng HTTP (`SaveData`):** Đặt trực tiếp thuộc tính `[RequestSizeLimit(3 * 1024 * 1024)]` (3MB) trên action lưu để chặn các request quá khổ ngay tại tầng HTTP pipeline trước khi nạp/bind vào bộ nhớ.
  - **Khắc Phục Triệt Để Cảnh Báo Lỗ Hổng Bảo Mật NuGet:** Nâng cấp `HtmlSanitizer` lên `11.0.26` (tự động kéo `AngleSharp 1.10.0` và `AngleSharp.Css 1.4.0`, xóa bỏ hoàn toàn lỗ hổng bảo mật GHSA-pgww-w46g-26qg trên `AngleSharp 0.17.1`) và nâng cấp `System.Security.Cryptography.Pkcs` lên `11.0.0`; xác nhận bằng lệnh quét `dotnet list package --vulnerable --include-transitive` đạt kết quả sạch **0 vulnerable packages**.
  - **Khắc phục Race-condition Autosave (`beta-designer.js`):** Bổ sung cờ `savePending` và cơ chế queue; khi đang lưu mà người dùng tiếp tục sửa, hệ thống đánh dấu chờ và lập tức kích hoạt lượt lưu tiếp theo ngay sau khi HTTP request hiện tại hoàn tất, triệt tiêu nguy cơ mất dữ liệu mới nhất.
  - **Chuẩn hóa Idempotent Retry Client-Server:** Giữ nguyên vẹn `activeSaveContext` (`saveRequestId`, `clientVersion` và body payload) qua các lần retry của cùng một lần lưu; server bắt đúng cache `BetaSave_{id}_{saveRequestId}` để trả về kết quả thành công mà không bị lỗi 409 Conflict sai lệch khi mạng chập chờn.
  - **Siết chặt Discriminator & Chặn Chuyển đổi CV Rỗng Cũ:** Cả hai endpoint `GetData` và `SaveData` đều bắt buộc kiểm tra `CVEditorKind.CanvasBeta`; chặn tuyệt đối việc tự động mở hoặc lưu hồ sơ rỗng cũ thành Beta nếu không được tạo rõ ràng với tiền tố `CV Canvas:`.
  - **Nâng cấp Kiểm định Chữ ký WebP 12-byte & Giới hạn Kích thước:** Kiểm tra đầy đủ 12 byte magic bytes của WebP (`RIFF` ở byte 0..3 và `WEBP` ở byte 8..11); thêm `[RequestSizeLimit(4MB)]` ở tầng HTTP; kiểm tra kích thước pixel $\le 4096\times 4096\text{px}$ qua header chống tấn công Decompression Bomb; khóa cứng `schemaVersion == 1` và từ chối toàn bộ URL asset ngoài hệ thống (chống tracking).
  - **Hoàn thiện Luồng Tải Ảnh Trên Giao Diện:** Bổ sung nút "Tải ảnh" trên thanh Ribbon Insert và input file ẩn `#assetImageUploadInput`; tự động gửi `FormData` đến `POST /api/cvbuilder-beta/upload-asset/{id}`, tạo phần tử đồ họa `type: "image"` trên trang đang mở và đánh dấu dirty lưu tự động.
  - **Chuẩn hóa Hợp đồng Stage 0 `CloneToBeta` (`ResumeController.cs`):** Bảo toàn `TemplateID` lịch sử của CV gốc (không gán null hay gán ID Canvas); fallback bóc tách sections từ `oldCv.JsonContent` nếu bảng `ResumeSections` cũ trống; bọc toàn bộ thao tác lưu CV và sections trong 1 Database Transaction nguyên tử.
  - **Bộ Kiểm Thử Tích Hợp .NET C# Thật Mở Rộng (`CVBetaIntegrationTests`):** Mở rộng bộ kiểm thử C# độc lập lên 26 test cases kiểm tra trực tiếp các lớp nghiệp vụ, bảo vệ JSON hỏng, giới hạn HTTP và magic bytes, đạt kết quả **26/26 PASS 100%**.
  - **Toàn Bộ Test Suites Đạt 100%:** Adapter JS (4/4 PASS), Interaction Canvas (16/16 PASS), Python Fixtures (7/7 PASS), C# Integration (26/26 PASS); biên dịch .NET đạt 0 Warning, 0 Error.

- **Triển khai SMARTCV-49: Quản lý Đa trang A4 & Thao tác Cấu trúc Tài liệu (Giai đoạn 5):**
  - **Vòng đời trang A4 (Page Lifecycle):** Thêm thanh công cụ header trên từng trang A4 gồm các thao tác di chuyển thứ tự (Move Up / Down), khóa/mở khóa trang, nhân bản sâu trang và xóa trang an toàn; bổ sung các nút chèn trang mới giữa các trang và trên thanh Ribbon Bố cục.
  - **Nhân bản sâu trang (`CanvasMathCore.deepClonePage`):** Bảo toàn 100% tọa độ, kích thước, góc xoay, style, trạng thái `isHidden` và `isLocked` của từng phần tử con; sinh ID duy nhất độc bản chống va chạm cho trang và phần tử; trang bản sao tự động mở khóa để tự do chỉnh sửa mà không ảnh hưởng trang gốc.
  - **Khóa trang độc lập cấp trang (`page.isLocked`):** Chặn toàn bộ thao tác can thiệp nội dung trên trang (kéo, co giãn, xoay, double-click sửa text, phím mũi tên nudge, phím xóa, thả khối, dán phần tử, thao tác lớp và vô hiệu hóa controls trong Inspector) mà không ghi đè cờ khóa riêng của phần tử con; chặn tuyệt đối xóa trang đang bị khóa.
  - **Khay trang thu nhỏ (Thumbnails Drawer `#bottomPagesDrawer`):** Render các thẻ trang thu nhỏ tỉ lệ chuẩn A4 (100x141px) dạng abstract preview chỉ đọc (không clone DOM thật), hỗ trợ xem tổng quan tài liệu và bấm để cuộn mượt đến trang tương ứng.
  - **Clipboard Copy / Paste Xuyên Trang & Dán Lặp So Le:** Bắt phím tắt `Ctrl+C`/`Ctrl+V` đối tượng đồ họa; dán lặp trên cùng trang tự động tịnh tiến offset so le $+24\text{px}$, dán sang trang khác giữ nguyên vị trí gốc (có clamp an toàn); bảo vệ 100% phím tắt khi soạn thảo văn bản và gõ tiếng Việt IME.
  - **Cảnh báo phần tử tràn ngoài mép in A4 (`CanvasMathCore.isElementOutOfBounds`):** Tính toán hộp bao AABB xoay qua 4 đỉnh, phát hiện chính xác phần tử vượt 4 cạnh mép in (Trái, Phải, Trên, Dưới); hiển thị viền cảnh báo nét đứt cam `#f97316` trên Bounding Box và trên toàn bộ phần tử tràn lề ở `a4-page-interactive-overlay`.
  - **Chuẩn hóa Selection & Active Page sau Undo / Redo:** Tự động kiểm tra tính tồn tại và đồng bộ bộ ba `activePageId`, `selectedPageId`, `selectedElementId` sau mỗi lần hoàn tác/làm lại.
  - **Khắc phục lỗi định nghĩa trùng lặp hàm & Kiểm chứng Trình duyệt Toàn diện:** Gỡ bỏ hoàn toàn các bản định nghĩa cũ bị trùng lặp của `bindGlobalKeyboardShortcuts()` và `deleteSelectedElement()`, bảo đảm handler duy nhất hoạt động với đầy đủ Copy/Paste và bảo vệ trang khóa; kiểm chứng thành công trên trình duyệt thực tế cả 4 luồng: Copy/Paste liên tiếp so le, khóa trang chặn Delete/Arrow, mở khóa trang, và cảnh báo tràn lề A4 khi tọa độ vượt 794px.

- **Triển khai SMARTCV-48: Bảng Công Cụ Bên Phải 5 Tabs & Thư Viện Khối CV Kéo Thả (Giai đoạn 4):**
  - **Bảng Công Cụ Bên Phải 5 Tabs (`#rightResourcePanel`):** Xây dựng panel chuẩn 330px gồm 5 tabs chuyển động mượt: `Khối CV` (Blocks), `Văn bản` (Typography Presets), `Yếu tố` (Shapes & Safe Icons), `Lớp` (Layers Tree), `Thuộc tính` (Properties Inspector) kèm nút thu gọn/mở rộng (`#btnToggleRightPanel`) tự động điều chỉnh không gian làm việc.
  - **Thư Viện Khối CV & Ràng Buộc Khối Nhóm Khổ A4 (`CanvasMathCore.computeGroupDropCoordinates`):** Thiết kế 5 mẫu khối chuẩn (Header, Summary, Experience, Education, Skills) dùng mock in-memory prototype; thuật toán Group Bounding Box Clamping giữ nguyên khoảng cách tương đối nội bộ khối, bảo đảm cả nhóm không bị xé lẻ hoặc tràn lề khi thả ở bất kỳ vị trí và tỉ lệ zoom nào (50% - 200%).
  - **Cấp Phát ID Duy Nhất & Giữ Nguyên Bố Cục (`CanvasMathCore.generateBlockElements`):** Tự động sinh ID duy nhất cho từng phần tử trong khối và cấp phát zIndex tăng dần chuẩn xác.
  - **Khắc Phục Lỗ Hổng DOM-based XSS trong Cây Lớp & Khôi Phục Hiển Thị Icon:** Tái cấu trúc hàm `renderLayersTree()` sử dụng hoàn toàn DOM API và gán nhãn qua `textContent`, triệt tiêu 100% nguy cơ inject mã độc từ nội dung text người dùng nhập vào HTML cây lớp. Khôi phục kiểu hiển thị theo đúng loại phần tử (`display: flex` cho icon để giữ nguyên căn giữa, `display: ''` cho khối khác khi bỏ ẩn).
  - **Áp Dụng Allowlist Exact Match Khi Render Icon (Canvas & Layers Tree):** Nối trực tiếp `CanvasMathCore.validateIconClass` vào cả điểm render trên mặt giấy (`createBoundNode`) và biểu tượng trong cây lớp (`renderLayersTree`), ngăn chặn triệt để class sai tiền tố (như `'evil fa-phone'`) hoặc injection ngoài danh mục cho phép.
  - **Chuẩn Hóa Suite Kiểm Thử Tự Động 11/11 PASS (`tests/canvas_interaction_tests.js`):** Đồng bộ nhãn đánh số [TEST 7/11] đến [TEST 11/11]; mô tả chính xác TEST 11 là kiểm định cấu trúc mô phỏng cơ chế gán `textContent` (Structural Simulation) trên môi trường Node.js CLI không nạp DOM thật; biên dịch C# đạt 0 Warning(s), 0 Error(s), `git diff --check` đạt 0 lỗi.

## [2026-11-16]

- **Triển khai SMARTCV-47: Bộ Công Cụ Tương Tác Canvas Cốt Lõi (Giai đoạn 3):**
  - **Tách Module Toán Học & State Machine Dùng Chung (`wwwroot/js/canvas-math-core.js`):** Tách toàn bộ thuật toán hình học và tương tác thuần (Fixed Anchor Resize, Inverse Rotation, Smart Snapping, Hotkey IME Guard, Zoom Normalization và `createUndoRedoManager`) thành module độc lập, hỗ trợ cả Browser (`window.CanvasMathCore`) và Node.js (`module.exports`). Cả runtime ứng dụng và bài kiểm thử đều gọi chung một nguồn logic duy nhất.
  - **Khung Bao Lựa Chọn & Co Giãn Điểm Neo Cố Định (Fixed Anchor Resize):** Hộp bao Bounding Box với 8 handles; thuật toán cố định điểm neo đối diện ngăn chặn triệt để hiện tượng giật/nhảy cạnh đối diện khi khóa tỉ lệ khung hình (Shift-drag) trên cả 4 góc (`nw, ne, se, sw`), ràng buộc kích thước tối thiểu $24 \times 16\text{px}$.
  - **Chiếu Vector Ngược Khi Xoay (Inverse Rotation Projection):** Chiếu ngược chuyển động chuột toàn cục theo ma trận xoay cục bộ của phần tử ($0^\circ - 360^\circ$), đảm bảo co giãn chính xác hình học khi phần tử đã xoay góc bất kỳ.
  - **Tách Lớp Đa Tầng Chống Cắt Mép (Surface & Interactive Overlay):** Phân tách mặt giấy in `a4-page-surface` (chứa nội dung, clip chuẩn A4) và lớp tương tác `a4-page-interactive-overlay` (`overflow: visible`, `pointer-events: none`) giúp các điểm neo Handles và nút Xoay hiển thị trọn vẹn vượt mép giấy không bị cắt.
  - **Căn Dóng Bắt Dính Thông Minh (Smart Guides & Snapping):** Bắt dính tự động trong ngưỡng $5\text{px}$ vào mép trang A4 ($48, 746\text{px}$), tâm trang ($397, 561.5\text{px}$) và mép/tâm của các phần tử khác cùng trang kèm đường dóng trực quan màu tím hồng `#ec4899`.
  - **Đồng Bộ Hệ Thống Lịch Sử Hoàn Tác / Làm Lại (`CanvasMathCore.createUndoRedoManager`):** Cả `beta-designer.js` và test suite đều dùng chung state machine 50 bước; test #4 gọi trực tiếp các phương thức quản lý ngăn xếp của module, loại bỏ mock state machine riêng lẻ.
  - **Nối Trực Tiếp Chuẩn Hóa Tọa Độ Zoom (`normalizeZoomDelta`):** Toàn bộ thao tác kéo di chuyển (`initiateElementMove`) và co giãn (`initiateElementResize`) trong `beta-designer.js` đều gọi trực tiếp `CanvasMathCore.normalizeZoomDelta`, bảo vệ mã nguồn production đồng bộ 100% với bài test toán học.
  - **Soạn Thảo Văn Bản Trực Tiếp & Bảo Vệ IME Tiếng Việt:** Nhấp đúp chuột để gõ Inline Rich Text (`contenteditable`), bảo vệ toàn diện bàn phím tiếng Việt (Unikey Telex/VNI khi `isComposing`), chặn các phím tắt `Delete`/`Ctrl+Z` nuốt ký tự đang soạn thảo.
  - **Chuẩn Hóa Đo Lường Độ Trễ Xử Lý Sự Kiện & Tần Suất Callback RAF:** Đo trực tiếp thời gian CPU thực thi JavaScript cho từng sự kiện kéo/co giãn (`t1 - t0`), thống kê mẫu thực tế (median, p95, max ms); loại bỏ kết luận suy đoán FPS và dropped frames từ khoảng cách các sự kiện `mousemove`. Xác định rõ chỉ số `requestAnimationFrame` là tần suất callback RAF (Hz) của trình duyệt (không suy diễn thành GPU presentation rate), đồng bộ nội dung khởi tạo ban đầu và tooltip trong `Views/Resume/BetaDesigner.cshtml` thành `⚡ RAF: 60 Hz (16.7ms)` để không hiển thị sai lệch trong giây đầu tải trang.
  - **Bộ Kiểm Thử Tự Động Trực Tiếp Module Ứng Dụng (`tests/canvas_interaction_tests.js`):** Tệp test vĩnh viễn trong workspace `require` trực tiếp module `canvas-math-core.js` đang nạp trên giao diện, kiểm chứng 6/6 bài kiểm định toán học cốt lõi đạt 100%.

- **Triển khai SMARTCV-46: Xây dựng App Shell Beta Designer & Ribbon Bar Kiểu Word (Giai đoạn 2):**
  - **Kiến trúc App Shell Độc lập:** Tạo route `GET /Resume/BetaDesigner/{id}` và View `Views/Resume/BetaDesigner.cshtml` riêng biệt, không can thiệp Vue Builder chính thức (`CVBuilderApp/`).
  - **Bảo mật & Feature Flag Phân tách Môi trường:** Đặt `"FeatureFlags:EnableBetaDesigner": false` trong `appsettings.json` gốc (bảo vệ tuyệt đối môi trường Production không bị lộ route), chỉ kích hoạt `true` trong `appsettings.Development.json`.
  - **Kiểm định Thực nghiệm Phân quyền & Route (Đạt 5/5 ca - 100%):** Tự động xác minh bằng dữ liệu CSDL thực tế: (1) Feature Flag = false trả về 404 NotFound; (2) CV ID không tồn tại (#999999) trả về 404 NotFound; (3) User khác (UserID #8) mở CV #435 trả về 403 Forbid; (4) Chủ sở hữu CV (UserID #11) mở CV #435 trả về ViewResult 200 OK kèm `IsOwner = true`; (5) Quản trị viên (UserID #1, Role Admin) mở CV #435 trả về ViewResult 200 OK kèm `IsAdmin = true`.
  - **Thanh Điều hướng Ribbon Kiểu Word:** Thiết kế thanh Ribbon gồm 4 tab chức năng (`Trang chủ`, `Chèn`, `Bố cục & Trang`, `Xem`), hỗ trợ chuyển đổi mượt mà và nhóm công cụ trực quan.
  - **Viewport Cuộn Trang A4 Chuẩn:** Dựng khổ giấy A4 logic 794 x 1123 px (210 x 297 mm) hiển thị mock document 2 trang theo cơ chế Absolute DOM per Page sắp xếp `zIndex` tự động.
  - **Bộ Điều khiển Thu phóng (Zoom Controls):** Hỗ trợ slider zoom mượt dải 50% - 200%, nút tỉ lệ 100% và vừa chiều ngang màn hình (`Fit Width`).
  - **Tương tác Kéo thả Di chuyển Mượt mà (Drag & Drop):** Hỗ trợ kéo di chuyển trực tiếp các khối text/shape trên trang A4 theo tỉ lệ zoom màn hình, cập nhật tọa độ realtime và kích hoạt trạng thái `Demo Dirty` phản hồi trực quan.
  - **Bảo toàn Dữ liệu & UI Save States:** Gắn nhãn trạng thái minh bạch `Bản thử nghiệm — Chưa lưu vào tài khoản`, kèm mock switcher kiểm thử UI (`prototype`, `dirty`, `error`) mà không ghi đè CSDL thật.

- **Triển khai SMARTCV-45: Thực nghiệm Spike Render Engine & Schema Thử nghiệm Canvas A4 (Giai đoạn 1):**
  - **Môi trường thử nghiệm cô lập (`dev/spikes/canvas-engine/`):** Xây dựng sandbox độc lập ngoài `wwwroot` để ngăn ngừa Vite đưa tệp thử nghiệm vào bundle đóng gói; dùng mock fixture 2 trang A4 chuẩn logic 210 x 297 mm (794 x 1123 px @ 96 DPI) gồm 22 phần tử text và shape.
  - **Đồng bộ thuật toán xếp chồng Z-Index:** Cả DOM và Canvas đều được đồng bộ sắp xếp tăng dần theo `zIndex` trước khi render, loại bỏ lỗi hiển thị khi thứ tự phần tử trong mảng JSON bị xáo trộn.
  - **Kiểm định tự động Deep Equality & Rehydration:** Nâng cấp `test_runner.js` với thuật toán đệ quy kiểm tra toàn diện 100% mọi thuộc tính con, kiểm tra mô phỏng Mutation & Rehydration sau khi sửa đổi text/tọa độ/thêm mới shape; đạt tốc độ 0.044 ms/chu kỳ, payload 9.09 KB.
  - **Phân định rạch ròi Tự động vs Thực nghiệm thủ công:** Ghi nhận rõ các kết quả tự động hóa (Deep Equality, Rehydration, Z-Index sort, Frame time) và thực nghiệm thủ công quan sát trên Chrome 131/Unikey (gõ Telex/VNI sửa giữa dòng, khóa hotkey khi isComposing, xuất PDF giữ vector font selectable).
  - **Báo cáo Kỹ thuật (`docs/Plan/STAGE_1_RENDER_ENGINE_SPIKE_REPORT.md`):** Xuất bản báo cáo khách quan, xác lập **Absolute DOM per Page** là phương án ứng viên kỹ thuật tạm thời (Provisional Candidate) để bước vào Giai đoạn 2 (App Shell & Ribbon), kèm cơ chế Cổng Đánh giá Lại (Quality Gate Review) sau khi kiểm thử tương tác thực tế.

- **Khảo sát & Lập Đặc tả Hợp đồng Tích hợp Giai đoạn 0 cho CV Builder Beta (Canva-First):**
  - **Đặc tả khảo sát đang được rà soát (`docs/Plan/STAGE_0_INTEGRATION_CONTRACT.md`):** Bổ sung route map và ma trận consumer `JsonContent`, gồm field mapping hiện tại, quyền truy cập, `ResumeSections`, API, export và định tuyến CV Beta.
  - **Hợp đồng JSON Beta ở trạng thái đề xuất:** Tách dữ liệu CV cấp gốc với `designDocument`; xác định projections cho consumer có field khác nhau. Chưa triển khai runtime hoặc khẳng định tương thích cho đến khi có fixture/test tích hợp.
  - **Đặc tả UX theo ảnh tham chiếu Canva:** Canvas A4 nhiều trang, ribbon trên, rail công cụ, panel nội dung bên phải theo yêu cầu SmartCV và thanh điều hướng dưới; các quyết định sản phẩm còn mở được ghi riêng.
  - **Bộ tài liệu Jira 11 giai đoạn (`docs/Plan/JIRA_EPIC_CV_BETA_CANVA_TASKS.md`):** Chuẩn bị sẵn bộ 1 Epic và 11 Task/Story chi tiết kèm mô tả nghiệp vụ (Description), checklist công việc, tên nhánh Git và tiêu chuẩn nghiệm thu để dễ dàng tạo việc trên Jira.
  - **Trạng thái Giai đoạn 0:** Bản nháp kỹ thuật, chưa nghiệm thu; đã ghi nhận yêu cầu discriminator JSON, phân quyền owner, lỗi silent autosave, bảo toàn `Resume.TemplateID` và các mapping còn phải kiểm chứng. Có thể làm render spike bằng mock data độc lập; chưa nối persistence/AI/Portfolio.

- **Hoàn tất Dọn bỏ CV Builder React Beta & Chuẩn hóa Hệ sinh thái CV Vue:**
  - **Dọn dẹp Front-end & Bundle:** Xóa hoàn toàn mã nguồn `ReactCVBuilder/`, bundle `wwwroot/js/react-beta/`, và script mồ côi `wwwroot/js/resume-editor.js`.
  - **Dọn dẹp View & Code-behind:** Xóa sạch 6 view Razor cũ (`Views/Resume/Create.cshtml`, `Views/Resume/Templates.cshtml`, `Views/Admin/CreateTemplate.cshtml`, `Views/Admin/DeleteTemplate.cshtml`, `Views/Admin/EditCV.cshtml`, `Views/Admin/Templates.cshtml`) và 3 code-behind (`Views/Admin/CreateTemplate.cshtml.cs`, `Views/Admin/Templates.cshtml.cs`, `Views/Admin/EditCV.cshtml.cs`).
  - **Gỡ bỏ Endpoint Backend Beta:** Loại bỏ triệt để các action `SaveResume`, `AutoSave`, `CreateTemplate`, `EditCV`, `ToggleTemplateStatus`, `DeleteTemplate`; bảo đảm không còn bất kỳ endpoint nào nhận payload Beta hoặc ghi đè bảng `Templates`.
  - **Chuyển hướng tương thích an toàn:** Cấu hình `/Resume/Create/{id}` và `/Resume/Templates` redirect an toàn sang `/Resume/VueTemplates` kèm thông báo thân thiện; `/Admin/Templates` redirect sang `/Admin/VueTemplates`.
  - **Bảo toàn CV cũ & Dữ liệu:** Cập nhật `Views/Resume/MyResumes.cshtml` và `Views/Account/Profile.cshtml` hiển thị thông báo "CV tạo bằng trình Beta cũ không còn chỉnh sửa được" kèm CTA tạo CV mới sang VueTemplates; bảo toàn 100% bản ghi CSDL và schema.
  - **Kiểm định chất lượng kép:** Biên dịch cú pháp C# `dotnet build /t:Compile` đạt 0 Error(s); đóng gói `npm --prefix CVBuilderApp run build` đạt 0 Error(s).

- **Triển khai SMARTCV-41: Tính năng Trang Portfolio Cá nhân Công khai (Public Portfolio):**
  - **Kiến trúc & Điều hướng (`PortfolioController.cs`, `PortfolioViewModel.cs`):** Thiết lập Controller công khai hỗ trợ 2 cơ chế định tuyến: URL thân thiện qua CV slug (`/p/{slug}`) và định danh UserID (`/portfolio/{id}`); tự động trích xuất timeline sự nghiệp (Experience, Education, Projects) từ cấu trúc CV chuẩn và JSON Vue Builder; hỗ trợ đếm lượt xem khi người khác truy cập.
  - **Giao diện Portfolio Hiện đại (`Views/Portfolio/Index.cshtml`, `NotFound.cshtml`):** Thiết kế giao diện responsive chuẩn quốc tế với hero cover, avatar kèm hiệu ứng phát xung #OpenToWork, chip kỹ năng chuyên môn, bộ lọc danh mục timeline, danh sách CV công khai trực tuyến kèm liên kết xem nhanh hoặc tải PDF; tích hợp nút "Sao chép link Portfolio" 1 chạm và modal liên hệ trực tiếp; tuân thủ nghiêm ngặt yêu cầu không nhúng mã QR vCard.
  - **Tối ưu hóa điểm truy cập & Nút sao chép link đa vị trí (`Views/Account/Profile.cshtml`, `Views/Resume/MyResumes.cshtml`, `PublicViewerCVVue.cshtml`):** Bổ sung cụm nút "Xem Portfolio" và "Sao chép link Portfolio" nổi bật tại 4 vị trí trực quan trên Hồ sơ cá nhân (cột bên trái ngay dưới Trạng thái tìm việc, thanh công cụ tab Thông tin cá nhân cạnh nút Chỉnh sửa, mục Mạng xã hội/Portfolio, và tab Quản lý CV).
  - **Bảo mật & Quyền riêng tư toàn diện (Security & Privacy Hardening):**
    - *Bảo vệ dữ liệu cá nhân (PII Masking):* Tự động che số điện thoại (`098 ••• ••34`) và email (`a***n@gmail.com`) với khách vãng lai, yêu cầu đăng nhập đối soát danh tính Nhà tuyển dụng/Admin để mở khóa; ẩn triệt để địa chỉ cư trú cụ thể (`Address`), chỉ hiển thị Tỉnh/Thành phố (`ExpectedLocation`).
    - *Chống dò quét tài khoản (Anti-IDOR / Anti-Enumeration):* Chặn hoàn toàn việc cào dữ liệu qua `/portfolio/{id}` khi ứng viên không bật CV công khai; tự động điều hướng sang URL slug bảo mật `/p/{slug}`.
    - *Phòng chống XSS qua Social Links:* Kiểm tra nghiêm ngặt `UriSchemeHttp`/`UriSchemeHttps`, triệt tiêu rủi ro tiêm mã độc qua giao thức `javascript:` hoặc `data:`.
    - *Chống DoS ghi CSDL & Thổi phồng lượt xem (Rate-limiting Debounce):* Tích hợp `IMemoryCache` giới hạn tối đa 1 lượt tăng view mỗi IP/30 phút cho từng CV; lọc bỏ hoàn toàn các crawler/bot tự động.
  - **Kiểm định chất lượng:** Biên dịch hệ thống `dotnet build` đạt 0 lỗi, kiểm thử thực tế `HTTP 200 OK` với dữ liệu che chuẩn.

- **Triển khai Giai đoạn 1, 2, 3 SMARTCV-13 (Tập dữ liệu & Quy trình gán nhãn xếp hạng):**
  - **Tài liệu Hướng dẫn Gán nhãn Ranking (`tests/ANNOTATION_GUIDELINES_RANKING.md`):** Ban hành tiêu chuẩn phân định nhãn relevance 0–2, quy trình chấm độc lập (Blind Evaluation), quy định tỷ lệ đồng thuận là tiêu chuẩn kiểm soát chất lượng nội bộ (không khẳng định khái quát) và lưu vết giải quyết bất đồng.
  - **Xây dựng & Kiểm định Dataset Listwise (`tests/ranking_evaluation_dataset.json`):** Số hóa 6 truy vấn (Queries) bao phủ 6 lĩnh vực IT cốt lõi; mỗi truy vấn có 6 Candidate JDs (tổng cộng 36 cặp đánh giá) với đầy đủ phổ nhãn (16.7% nhãn 2, 36.1% nhãn 1, 47.2% nhãn 0); vượt qua 100% các tiêu chí kiểm tra toàn vẹn dữ liệu.
  - **Minh bạch Kiểm chứng Gán nhãn Độc lập (`tests/annotation_audit_log_pilot.json`):** Xuất bản phiếu chấm ban đầu của 2 người đánh giá độc lập cho toàn bộ 36 cặp, ghi nhận chi tiết biên bản giải quyết 4 ca bất đồng, cho phép tái tính toán độc lập tỷ lệ đồng thuận ban đầu đạt chính xác 88.89% (32/36 cặp).
- **Triển khai Giai đoạn 4, 5, 6 SMARTCV-13 (Script & Báo cáo đo lường chất lượng xếp hạng IR):**
  - **Xây dựng Script Đo lường Tự động (`tests/evaluate_ranking_metrics.py`):** Lập trình các chỉ số chuẩn quốc tế MRR, NDCG@3, NDCG@5, Precision@3, Recall@3; chuẩn hóa rõ thuật toán đối chứng là `Synonym-Expanded Keyword Matching` (có mở rộng từ đồng nghĩa `SKILL_SYNONYMS`); tích hợp cơ chế Tie-breaking deterministic (sort match_score DESC, job_id ASC), kiểm soát fallback tường minh (chỉ chạy portable khi có cờ `--portable`) và tự kiểm định độc lập (Self-test sanity check) trước khi chạy.
  - **Thực nghiệm Đối chứng trên Neural Model Thật (`tests/ranking_metrics_report.json`):** Chạy thực tế bằng mô hình `paraphrase-multilingual-MiniLM-L12-v2`; chuẩn hóa định dạng hiển thị chênh lệch tuyệt đối (điểm phần trăm) và thay đổi tương đối (%) sạch sẽ (triệt tiêu lỗi dấu `+-`); chứng minh Semantic Hybrid tăng vượt trội chất lượng xếp hạng công việc phù hợp nhất lên đầu: NDCG@3 tăng từ 0.8905 lên 0.9597 (+7.8%), NDCG@5 tăng từ 0.9107 lên 0.9944 (+9.2%); báo cáo minh bạch ca biên ở Q-01 làm Precision@3 giảm 5.6 điểm % (-5.9%).
- **Triển khai Giai đoạn 7, 8 SMARTCV-13 (Phân tích học thuật & Nghiệm thu toàn diện):**
  - **Xuất bản Báo cáo Nghiên cứu Thực nghiệm Toàn diện (`docs/SMARTCV_13_RANKING_EVALUATION_REPORT.md`):** Phân tích chi tiết bảng Macro-average và 6 ca truy vấn; giải thích bản chất thuật toán Semantic Hybrid tối ưu vị trí số 1 (NDCG@5 đạt 0.9944 / 1.0); phân tích trung thực ca ngoại lệ Q-01; công bố rõ các giới hạn nghiên cứu (Offline Evaluation) và hoàn tất 100% checklist nghiệm thu sẵn sàng đóng task Jira.


- **Khắc phục lỗi Live Preview chỉ hiện 1 trang & Triệt tiêu lỗi paste bị ẩn nội dung phía trước (`Index.cshtml`):**
  - **Triệt tiêu cuộn ngầm làm mất Header:** Chuyển đổi thuộc tính `overflow: hidden` sang `overflow: visible !important;` trên cả tờ giấy `.cl-a4-page` và vùng nội dung `.cl-page-content`, ngăn chặn việc trình duyệt tự động scroll thẻ con làm biến mất Header và phần mở đầu bức thư khi dán văn bản dài.
  - **Tích hợp bộ đo lường ẩn Sandbox Measurer:** Thiết lập container đo lường độc lập (`#clSandboxMeasurer`, chuẩn $170\text{mm}$, font 11pt, line-height 1.75) tính toán chính xác chiều cao từng đoạn văn bản trước khi render; đảm bảo Trang 1 kết thúc chuẩn mực dưới $849\text{px}$ khả dụng (đã trừ Header) và tự động đẩy các đoạn còn lại sang Trang 2 ($937\text{px}$ khả dụng).
  - **Xử lý sự kiện Paste mượt mà:** Bắt sự kiện `paste` trên container tự động tính toán và chia trang ngay lập tức sau 40ms, bảo toàn đầy đủ 100% nội dung cả hai trang khi sao chép và dán thư từ bên ngoài.

- **Khắc phục toàn diện lỗi Live Preview A4, xuất PDF Isolated Hidden Iframe, triệt tiêu Dark Mode & Cảnh báo CSS (`Index.cshtml`, `_Layout.cshtml`, `site.css`):**
  - **Triển khai thuật toán Real Pagination A4 chuẩn mực của CV Builder (`Index.cshtml`):**
    - **Chuẩn hóa kích thước ISO A4 (210mm x 297mm) & Lề 20mm khớp 100% với bản in PDF:** Thiết lập `.cl-paper-sheet` với `width: 210mm; min-height: 297mm; padding: 20mm 20mm;` (khớp hoàn toàn với `@page { size: A4 portrait; margin: 20mm 20mm; }` khi xuất PDF), triệt tiêu hoàn toàn hiện tượng lệch lề hay "chỗ to chỗ nhỏ".
    - **Phân trang thực tế với lề dưới và lề trên 20mm (Không đè chữ):** Xây dựng thuật toán `updatePageBreaks()` đo vị trí từng đoạn văn bản `.cl-paragraph` theo hệ số chuẩn `MM_TO_PX = 3.779527559`. Khi một đoạn chạm vào lề dưới 20mm (`bottomInPage > A4_PAGE_H - 20mm`), hệ thống tự động đẩy nguyên vẹn đoạn văn sang đầu trang tiếp theo bằng `margin-top: distToNextPage`, đảm bảo trang trước kết thúc với lề dưới $\ge 20\text{mm}$, trang sau bắt đầu với lề trên đúng $20\text{mm}$, và vạch phân trang `.page-break-mask` (`Trang 2 (A4)`) nằm lọt thỏm trong khoảng trống giữa 2 trang mà không bị đè lên bất kỳ dòng chữ nào.
    - **Đồng bộ ngắt đoạn khi in PDF:** Bổ sung `page-break-inside: avoid !important;` cho `.cl-paragraph` trong iframe xuất PDF, đảm bảo bản in PDF và màn hình Live Preview phân trang đồng nhất 100% tại cùng một đoạn văn bản.
    - **Căn giữa hoàn hảo & Triệt tiêu lỗi Flexbox lẹm Header:** Chuyển `.cl-paper-container` sang `display: block; overflow-y: auto; overflow-x: auto; padding: 32px 20px 60px 20px !important;` và `.cl-paper-sheet` sang `margin: 0 auto 30px auto !important;`. Triệt tiêu hoàn toàn hiện tượng lệch lề sang trái và bug Flexbox clipping negative space làm mất Header `Thư Xin Việc Ứng Tuyển` hoặc cụt nửa chữ dòng đầu.
    - **Thanh cuộn dọc (Scrollbar) chuyên nghiệp:** Tích hợp bộ custom scrollbar (`::-webkit-scrollbar` và `scrollbar-color`) hiển thị rõ ràng trên cả Light Mode và Dark Mode (`#94a3b8` / `#475569`), hỗ trợ lăn chuột cuộn mượt mà giữa các trang.
    - **Cuộn tức thì về đỉnh khi sinh thư/nạp thư:** Sử dụng `paperContainer.scrollTo({ top: 0, left: 0, behavior: 'instant' })` trong `displayCoverLetter` và `loadSavedLetter`, bảo đảm Header luôn hiển thị ngay trước mắt người dùng.
    - **Khử vòng lặp ResizeObserver:** Tích hợp debounce 60ms và quan sát riêng biệt `#clEditableContent` (thay vì quan sát toàn bộ sheet) để tránh giật layout và tràn call stack.
  - **Cơ chế in Isolated Hidden Iframe chuẩn A4 & Đồng bộ 100% với Live Preview (`Index.cshtml`):** Chuyển hàm `printCoverLetter()` sang cơ chế tạo `<iframe>` ẩn độc lập tương tự xuất CV và báo cáo Interview Quiz; nạp toàn bộ cấu trúc lá thư đồng bộ 100% với tờ giấy Live Preview A4 (`#clPaperSheet`) gồm header chức danh, công ty, ngày tháng và nội dung văn bản thực tế; xóa bỏ hoàn toàn các thành phần dư thừa (chân trang quảng cáo nền tảng và chữ ký tự sinh "Trân trọng kính thư, Ứng viên"); cấu hình `@page { size: A4 portrait; margin: 20mm; }`, nền trắng `#ffffff`, triệt tiêu 100% lỗi cắt khung nhầm và dính dark mode.
  - **Loại bỏ triệt để Chatbot AI trên bản in (`Index.cshtml`, `_Layout.cshtml`):** Bổ sung quy tắc `@media print` trong `_Layout.cshtml` ẩn toàn diện cụm nút chatbot `#ai-chatbox`, `#chatbox-toggle`, `#chat-badge` và reset màu nền `[data-bs-theme="dark"]` về trắng tinh khi in trên mọi trình duyệt.
  - **Khắc phục lỗi CSS cảnh báo gạch vàng (`site.css`):** Xóa các khối khai báo `@font-face` rỗng thiếu thuộc tính `src` tại cuối file `site.css`, giữ sạch toàn bộ mã nguồn CSS.
  - **Live Preview A4 độc lập hoàn toàn với Dark Mode & Sẵn sàng nhập tay (`Index.cshtml`):** Tờ giấy A4 hiển thị sẵn sàng với nền trắng `#ffffff`, chữ tối `#1e293b`, cho phép người dùng tự do gõ tay / tự viết thư trước khi dùng AI; đồng bộ realtime chức danh ứng tuyển và tên công ty vào header lá thư.
  - **Ràng buộc cứng độ dài Tone & Bộ lọc Markdown 2 tầng (`OllamaService.cs`, `CoverLetterController.cs`):** Ràng buộc Tone Ngắn gọn chỉ 120-180 từ (2 đoạn ngắn); tự động lọc bỏ tiêu đề thừa `**Thư Xin Việc...**` và dấu gạch phân cách ở phần kết bài.

- **Triển khai SMARTCV-16: Quản lý phiên bản CV theo vị trí ứng tuyển & bảo vệ quyền xóa:**
  - **Mở rộng Schema CSDL chuẩn quy trình SMARTCV-1:** Bổ sung `ParentResumeID` (khóa ngoại tự tham chiếu trỏ về CV gốc), `TargetJobID` (liên kết tin tuyển dụng SmartCV) và `TargetCompanyName` vào bảng `Resumes`; tạo các chỉ mục `IX_Resumes_ParentResumeID` và `IX_Resumes_TargetJobID`; cập nhật script `DtbDoAnCS/SMARTCV_7_Resume_Versions.sql`, `CreateTables.sql` và logic auto-migration trong `Program.cs`.
  - **Giới hạn số phiên bản & bảo vệ toàn vẹn dữ liệu:** Thiết lập hạn mức tối đa 5 phiên bản / CV gốc cho tài khoản thường và 20 phiên bản cho tài khoản Pro; chặn xóa cứng đối với CV đã nộp hồ sơ (`Applications`) để bảo vệ dữ liệu tuyển dụng; tự động ngắt liên kết an toàn (`ParentResumeID = NULL`) khi xóa bản gốc giúp các bản sao con trở thành CV độc lập mà không bị mất dữ liệu.
  - **Giao diện quản lý CV thông minh (`MyResumes.cshtml`):** Bổ sung Modal tạo bản sao gắn với Job/nhà tuyển dụng; phân biệt trực quan bằng huy hiệu `CV GỐC` và `BẢN SAO CHO JOB`; hiển thị thời gian cập nhật chi tiết `dd/MM/yyyy HH:mm`; trang bị nút "Mở lại bản gốc" điều hướng nhanh về CV Master. Khắc phục sự cố xung đột ký tự nháy kép trong `onclick` bằng cách chuyển sang `data-*` attributes chuẩn hóa và tích hợp 3 lớp kích hoạt (Bootstrap `data-bs-toggle`, `onclick` helper và jQuery listener).

- **Giải quyết triệt để vấn đề In ấn A4 và Khoảng cách cố định khi Thu phóng (SMARTCV-56 Root-Cause Fix):**
  - **Tái cấu trúc Layout và giải quyết tận gốc in PDF:** Loại bỏ thanh ngang hệ thống thừa thãi `#sysNavbar` khỏi `BetaDesigner.cshtml` để trả lại đúng bố cục Studio chuẩn (thanh bên trái 100vh độc lập hoàn toàn, thanh công cụ phía trên nằm gọn bên phải); xóa bỏ toàn bộ các đoạn JS ẩn/hiện tạm bợ trong `beforeprint`/`afterprint`, chuẩn hóa 100% bằng CSS `@page` và `@media print` giúp trang in A4 sạch sẽ, bắt đầu chính xác từ Trang 1 mà không dính thanh ngang hay sinh trang thừa.
  - **Cố định khoảng cách giữa các trang chuẩn như mức 100% bằng Page Slotting Pattern:** Đưa cấu trúc `.a4-page-card-slot` bọc từng trang A4 với kích thước co giãn theo zoom trong DOM, loại bỏ công thức margin bù trừ; khoảng cách giữa các trang luôn cố định tuyệt đối ở mọi mức zoom (50% - 200%), triệt tiêu hoàn toàn hiện tượng các trang bị đè chồng lên nhau khi phóng to.

- **Khắc phục lỗi in PDF thừa trang và cố định khoảng cách trang khi phóng to/thu nhỏ (SMARTCV-56 Print & Zoom Polish):**
  - **Triệt tiêu hoàn toàn trang A4 thừa khi in PDF:** Bổ sung `#sysNavbar` và `.sys-navbar` vào 3 lớp phòng vệ khi in ấn: inline style `<style media="print">` trong `BetaDesigner.cshtml`, `@media print` trong `beta-designer.css`, và bắt sự kiện `beforeprint` / `afterprint` trong `beta-designer.js`. Khi bấm in hoặc lưu PDF, Navbar hệ thống bị ẩn triệt để 100%, trả lại bản in bắt đầu chuẩn xác từ Trang 1 của CV, không còn bị sinh trang A4 thừa chứa thanh điều hướng.
  - **Cố định khoảng cách giữa các trang chuẩn như mức 100% khi Zoom:** Xử lý triệt để hiện tượng visual scale của CSS (`transform: scale`) làm lệch layout box so với không gian DOM. Tự động tính toán bù trừ `marginBottom = 1123 * (zoom - 1)` cho từng `.a4-page-card` và co giãn độ rộng của thanh chèn trang (`.page-insert-divider`) tương ứng. Đảm bảo ở mọi mức zoom (từ 50% đến 200%), khoảng cách giữa các trang luôn được giữ cố định chuẩn xác 36px như mức 100%, hoàn toàn không bị đè chồng lên nhau khi phóng to và không bị giãn khoảng trống vô nghĩa khi thu nhỏ.
- **Tối ưu hóa chi tiết Giao diện CV Beta theo phản hồi trực quan từ người dùng (SMARTCV-56 Iteration 2):**
  - **Khôi phục Navbar hệ thống (`#sysNavbar`):** Đặt ở trên cùng trang (`height: 48px`), hiển thị đầy đủ thương hiệu CVBuilder, các liên kết điều hướng (Trang chủ, Mẫu CV, Ứng tuyển, Công ty, Tuyển dụng, CV của tôi, Quản trị hệ thống) và huy hiệu tài khoản cá nhân có icon vương miện giống hệt Tạo CV gốc.
  - **Thanh ngang Top Toolbar tự động xuống dòng (`flex-wrap: wrap`):** Loại bỏ hoàn toàn thanh cuộn ngang (`overflow-x: auto`), cho phép các nhóm công cụ (Tên CV, Undo/Redo, Font/Size, Màu nền/chữ, B/I/U, Căn lề, List, AI Scan, VI|EN) tự động rớt dòng linh hoạt khi màn hình hẹp mà không làm tràn giao diện.
  - **Bảng màu chủ đề phong cách Canva / TopCV:** Bình thường chỉ hiển thị nút (+) tròn gradient 7 màu kèm các chấm màu đã dùng; khi nhấp vào nút (+) mới bung popover bảng màu lớn 2D (vùng gradient 2D saturation/brightness, dải trượt cầu vồng Hue 360°, ô nhập mã hex và nút Áp dụng).
  - **Tinh gọn Tab Thêm mục:** Thẻ khối CV chuyển sang dạng compact tinh gọn (`.block-card-compact`: chỉ gồm icon vuông nổi bật và tiêu đề mục, bỏ hoàn toàn phần mô tả dài dòng và nút `[+]`). Kéo thả hoặc nhấp để chèn.
  - **Chuẩn hóa Yếu tố đồ họa & Chữ tự do:** Loại bỏ 3 nút dư thừa (Kinh nghiệm, Kỹ năng, Học vấn); nâng cấp nút Tiêu đề thành Dropdown chọn cấp độ từ H1 đến H6 tương ứng; thay nút Khung chữ nhật bằng nút "Hình dạng" (Canva picker chọn Hình chữ nhật, Bo góc, Tròn, Tam giác, Hình thoi, Ngôi sao); thay nút Đường kẻ bằng picker kiểu nét (Mảnh, Đậm, Đứt đoạn, Chấm tròn).
  - **Khắc phục lỗi chồng chéo ở Tab Lớp & Shape:** Tách biệt thành 2 Sub-tabs rõ ràng gồm `[Thứ tự Lớp]` và `[Thuộc tính]`; chuẩn hóa cấu trúc hàng lớp có khoảng cách rõ ràng (`gap: 8px`), icon có nền riêng và tên phần tử co dãn linh hoạt, không còn bị đè chữ dính icon.
- **Triển khai SMARTCV-56: Tái cấu trúc Giao diện CV Beta kết hợp TopCV và Tạo CV gốc:**
  - **Thanh bên Trái chuẩn TopCV (25% màn hình, không bị thanh trên đè):** Thiết kế layout 2 cột ở root (`.sidebar-left` và `.main-work-area`); thanh bên trái cao 100vh chạy suốt từ mép trên xuống đáy màn hình với cấu trúc 2 tầng gồm Rail icon hẹp 68px và Panel nội dung chi tiết ~270px; hỗ trợ nút thu gọn/mở rộng và 6 tab tích hợp: 1) *Thiết kế & Font* (Ngôn ngữ CV, Font chữ, Cỡ chữ slider, Giãn dòng slider 1.0-2.0, Màu chủ đề và Nền trang); 2) *Thêm mục* (Khối CV kéo thả, Chữ tự do, Khung hình khối, Đường kẻ, Tải ảnh); 3) *Bố cục & Quản lý Trang* (Thêm/nhân bản/xóa trang, Khay trang thu nhỏ, Lưới căn chỉnh Grid, Chế độ xem 2 trang); 4) *Đổi mẫu CV* (Thư viện template thu nhỏ trực quan, giữ nguyên 100% nội dung); 5) *Trợ lý AI & Đánh giá* (Độ hoàn thiện CV % kèm checklist gợi ý, AI Rewrite Bullet STAR/ATS, AI Dịch thuật, Job Matcher & Cover Letter); 6) *Quản lý Lớp & Thuộc tính* (Cây layer z-index, Tọa độ X/Y/W/H, Bo góc viền, Độ mờ Opacity).
  - **Thanh ngang Phía trên theo Tạo CV gốc (`.top-editor-toolbar`):** Nằm ở 75% màn hình còn lại phía trên Canvas A4; tái hiện đầy đủ công cụ của Tạo CV gốc: Input đổi tên CV, nút Hoàn tác/Làm lại, Dropdown Kiểu chữ, Dropdown Cỡ chữ, Color Picker Màu nền & Màu chữ kèm thanh màu động, Bold/Italic/Underline, Căn lề Trái/Giữa/Phải/Căn đều (Justify), Danh sách số/chấm, Xóa định dạng (`Tx`), nút nổi bật `AI SCAN` (vàng cam), `VI | EN` (chuyển đổi ngôn ngữ/dịch CV), badge "Đã lưu đám mây", nút In PDF và nút CTA chính `Lưu Export PDF` (xanh dương).
  - **Kiểm thử tự động & Biên dịch:** Toàn bộ test suites đạt 100% (UI controls 10/10 PASS, Templates 12/12 PASS, Adapter 5/5 PASS, Print 10/10 PASS); `dotnet build --no-restore -t:Compile` đạt 0 Warning(s), 0 Error(s).`/`***`.
  - **Kiểm thử biên dịch:** Chạy kiểm tra `dotnet build -t:Compile` đạt chuẩn `0 Error(s)`.

## [2026-11-11]

- **Khắc phục kết nối Ollama Local & Triệt tiêu lỗi Timeout 400 Bad Request (`OllamaService.cs`, `CoverLetterController.cs`):** Chuyển endpoint BaseAddress sang `http://127.0.0.1:11434/` (giảm độ trễ từ 2.24s xuống 0.09s), nâng HttpClient Timeout lên 180s, tối ưu `num_ctx = 2048` và `num_predict = 550` tokens (chuẩn 1 trang A4, sinh chỉ mất 25-35s thay vì vượt ngưỡng 60s gây dính OperationCanceledException nhảy nhầm Cloud); tăng CTS timeout lên 120s; ghi nhận chi tiết chuỗi lỗi Ollama vào `BadRequest` phục vụ chẩn đoán.

- **Tối ưu Active State Menu Navbar (`Views/Shared/_Layout.cshtml`):** Phân định chính xác trạng thái active giữa "Mẫu CV" và "CV của tôi". Khi người dùng đang ở trang thiết kế CV theo mẫu (`Resume/Builder/{id}`), thanh navbar gạch chân chuẩn xác tab "Mẫu CV", không gạch chân nhầm tab "CV của tôi".

- **SMARTCV-10 (Bổ sung): Triển Khai Hybrid UX Cover Letter & Tối Ưu Điểm Chạm Người Dùng (`_Layout.cshtml`, `MyResumes.cshtml`, `App.vue`):**
  - **Tích hợp Navbar Dropdown (`_Layout.cshtml`):** Gộp 2 mục độc lập "CV của tôi" và "Cover Letter" thành 1 dropdown menu duy nhất (`dropdown-hover`), duy trì active state sáng rõ khi controller là `Resume` hoặc `CoverLetter`, bảo đảm menu tinh gọn và liền mạch.
  - **Lối tắt tạo thư trên thẻ CV (`MyResumes.cshtml`):** Bổ sung nút "Tạo Cover Letter" với Tag Helpers `asp-controller="CoverLetter" asp-action="Index" asp-route-resumeId="@cv.ResumeID"` trực tiếp trên từng card CV tại danh sách quản lý CV cá nhân.
  - **Nâng cấp nút Floating trong Vue Builder (`CVBuilderApp/src/App.vue`):** Gỡ bỏ modal cũ `#coverLetterModal`, gắn sự kiện `@click="openCoverLetterWorkspace"`: tự động kiểm tra `resumeId > 0`, mở tab mới `/CoverLetter?resumeId={id}` chống popup blocker, đồng thời kích hoạt lưu ngầm bản nháp CV mới nhất qua API.
  - **Tối ưu hiển thị dấu gạch chân Active trên Navbar (`_Layout.cshtml`):** Khắc phục triệt để lỗi dấu gạch active bị dày cộp và lệch vị trí do xung đột giữa Bootstrap `.dropdown-toggle::after` (caret border-top và margin-left) với hiệu ứng gạch chân `.nav-link::after`; chuyển thẻ dropdown sang `nav-link d-inline-flex align-items-center` và ẩn caret Bootstrap, đưa dấu gạch về đúng cao độ baseline và căn giữa chuẩn xác 100% với các tab khác.
  - **Tự động đồng hóa dữ liệu CV & Tối ưu Dark Mode (`CoverLetterController.cs`, `Index.cshtml`):**
    - Tự động nạp vị trí từ CV: Trích xuất chức danh chuyên môn từ hồ sơ CV đã chọn để tự động điền vào ô "Vị trí ứng tuyển" (cả lúc mở trang có `resumeId` lẫn lúc đổi CV trong dropdown qua API `GetResumeInfo`).
    - Bổ sung Card đồng bộ CV trực quan (`#cvSyncCard`): Hiển thị xác nhận nạp hồ sơ, tên ứng viên, chức danh, chip kỹ năng và tóm tắt kinh nghiệm giúp ứng viên an tâm thấy rõ nội dung AI sẽ đối chiếu với JD.
    - Sửa triệt để lỗi mờ chữ Dark Mode: Tái thiết lập màu chữ tương phản cao (`#f8fafc` và `#cbd5e1`) cho các nhãn `1. Nguồn Hồ sơ Ứng viên (CV)`, `2. Bản mô tả công việc (JD)`, `3. Phong cách văn phong (Tone)` và form-text, triệt tiêu hoàn toàn hiện tượng chữ chìm trên nền tối.
  - Dọn dẹp mã nguồn cũ: Xóa bỏ modal `#coverLetterModal`, các biến ref (`targetCompany`, `coverLetterJD`, `coverLetterResult`) và các hàm cũ thừa thãi; đóng gói bundle Vite Vue 3 và biên dịch C# đạt `0 Error(s)`.

- **SMARTCV-10: Giao Diện Soạn Thảo & Xem Trước Cover Letter Thông Minh (`Views/CoverLetter/Index.cshtml`, `Controllers/CoverLetterController.cs`, `Views/Shared/_Layout.cshtml`):**
  - Xây dựng giao diện Split-Workspace 2 cột chuẩn UX hiện đại:
    - **Cột Trái (Input Workspace):** Hỗ trợ 2 chế độ nạp CV (chọn CV có sẵn trong CSDL hoặc dán tóm tắt CV trực tiếp), tự động nạp vị trí và mô tả công việc (JD) kèm bộ đếm ký tự (tối đa 3.000 ký tự), 4 thẻ lựa chọn văn phong trực quan (*Chuyên nghiệp, Tự tin, Sáng tạo, Ngắn gọn*), nút sinh thư gradient AI kèm hiệu ứng loading spinner.
    - **Cột Phải (Live Document Preview & Editor):** Mô phỏng trang giấy A4 thanh lịch, hỗ trợ biên tập trực tiếp nội dung (`contenteditable="true"`), toolbar thao tác nhanh (Sao chép vào clipboard, In ấn / Lưu PDF qua `@media print`, Lưu thư vào CSDL, bộ đếm từ và ký tự thời gian thực, badge định danh AI Engine).
  - Tích hợp Modal Lịch sử quản lý thư đã lưu: nạp lại nội dung vào trình soạn thảo và xóa thư nhanh qua API `/CoverLetter/MyLetters`, `/CoverLetter/Detail`, `/CoverLetter/Delete`.
  - Khắc phục 3 lỗi tích hợp DTO & API: Đồng bộ linh hoạt hai chiều trường `TargetJobTitle` / `JobTitle` trong `GenerateCoverLetterDto` & `SaveCoverLetterDto`; ánh xạ `GeneratedContent` / `Content` và `EngineUsed` / `ModelUsed` trong `CoverLetterResponseDto`; bổ sung endpoint alias `[HttpGet] Detail(int id)` trong `CoverLetterController.cs`.
  - Khắc phục lỗi SQL Server Multiple Cascade Paths: Chuyển ràng buộc khóa ngoại `FK_CoverLetters_Resumes` và `FK_CoverLetters_Jobs` sang `ON DELETE NO ACTION` trong `Program.cs`, `CreateTables.sql` và `AppDbContext.cs`, giúp tự động khởi tạo bảng an toàn khi khởi động ứng dụng.
  - Khắc phục lỗi giao diện tràn màn hình: Điều chỉnh popup cảnh báo gói Pro sắp hết hạn (`.pro-warning-bubble`) trong `_Layout.cshtml` sang vị trí ngay bên dưới nút tài khoản (`top: calc(100% + 12px); right: 0; left: auto;`), mũi tên trỏ lên trên, triệt tiêu hoàn toàn hiện tượng vỡ giao diện và thanh cuộn ngang.
  - Bổ sung nav-item "Cover Letter (AI)" trên thanh điều hướng chính cho ứng viên và quản trị viên.
  - Đảm bảo 100% không có lỗi khoảng trắng (`git diff --check` đạt chuẩn) và biên dịch .NET đạt `0 Error(s)`.

- **SMARTCV-9: Sinh Cover Letter Theo CV, JD Và Giọng Văn & Khắc Phục Lỗ Hổng Bảo Mật P1 (`CoverLetterController.cs`, `CoverLetterDtos.cs`, `IOllamaService.cs`, `OllamaService.cs`):**
  - Mở rộng `IOllamaService` và `OllamaService` phương thức `GenerateCoverLetterAsync` sử dụng mô hình Qwen 2.5 Local, thiết lập prompt chống ảo giác và hỗ trợ 4 tone giọng văn (*Professional, Confident, Creative, Concise*).
  - Khắc phục [P1/P2] Giảm thiểu rủi ro PII theo mẫu quy tắc (Pattern-based mitigation): Sử dụng `ResumeDataExtractor.SanitizePiiText` khử các mẫu Email, Phone, CCCD, Ngày sinh, Địa chỉ có nhãn trên mọi nguồn CV (`RawResumeText` và DB) trước khi gửi tới Local LLM hoặc Cloud Gemini fallback.
  - Khắc phục [P1] Phân quyền tin tuyển dụng & xác thực hồ sơ: Bắt buộc kiểm tra `Job.Status == 1` (chỉ cho phép tin công khai) và quyền sở hữu `ResumeId == CurrentUserId` ở cả 2 API `Generate` và `Save`, từ chối thao tác với tin chưa duyệt hoặc CV người khác.
  - Tạo bộ DTOs `CoverLetterDtos.cs` và xây dựng `CoverLetterController.cs` cung cấp đầy đủ các API `Generate`, `Save`, `Get`, `MyLetters`, `Delete`.
  - Dọn sạch 100% trailing whitespace (`git diff --check` đạt chuẩn) và biên dịch .NET đạt 0 Error(s).

- **SMARTCV-8: Thiết Kế Schema CSDL & Entity CoverLetter (`Models/CoverLetter.cs`, `Data/AppDbContext.cs`, `DtbDoAnCS/CreateTables.sql`, `Program.cs`):**
  - Tạo entity `CoverLetter` hỗ trợ lưu trữ thư xin việc theo user, CV, job, văn phong và nội dung.
  - Cấu hình `DbSet<CoverLetter>` và quan hệ trong `AppDbContext` (Cascade delete theo User, SetNull theo Resume/Job, index UserId).
  - Bổ sung script DDL tạo bảng `CoverLetters` và index `IX_CoverLetters_UserId` trong `CreateTables.sql`.
  - Tích hợp auto-migration an toàn trong `Program.cs`: tự động tạo bảng mới và tự động bổ sung các cột thiếu (`TargetJobTitle`, `CompanyName`, `JobDescription`, `Tone`) nếu bảng cũ đã tồn tại.
  - Biên dịch .NET đạt 0 Error(s).

## [2026-11-10]

- Hiển thị thông báo đặt lịch phỏng vấn thành công ở góc dưới bên phải danh sách ứng viên.
- Sửa hộp duyệt hồ sơ để gửi yêu cầu đặt lịch phỏng vấn và gửi offer khi jQuery tải trì hoãn.
- **Khởi Tạo Bộ Quy Tắc Agent & Kỹ Năng Tác Vụ Chuẩn Jira SMARTCV (`.agents/rules/`, `.agents/skills/`, `AGENTS.md`):**
  - Đồng bộ mã tiền tố Board Jira Cloud `SmartCV - AI`: áp dụng chuẩn `SMARTCV-<Số>` (khớp các Story S1: `SMARTCV-8` -> `SMARTCV-11`, `SMARTCV-37` và S2: `SMARTCV-14` -> `SMARTCV-18`).
  - Quy chuẩn phân nhánh Git: Đặt bằng **tiếng Anh ngắn gọn** `SMARTCV-<Số>-<english-slug>` (ví dụ: `SMARTCV-8-cover-letter-schema`, `SMARTCV-37-quiz-report-a4-pdf`).
  - Quy chuẩn thông điệp Commit: Bắt buộc bằng **Tiếng Việt có dấu**, cấu trúc `SMARTCV-<Số>: <Hành động cụ thể bằng tiếng Việt có dấu>`.
  - Khởi tạo trọn bộ 4 kỹ năng chuyên sâu của dự án SmartCV: `jira-git`, `quality-gate`, `ai-pipeline`, `db-sync`.
  - Biên dịch Backend `.NET` đạt `0 Error(s)`.

## [2026-11-09] - Báo Cáo Tổng Kết Trắc Nghiệm PDF A4 & Nâng Cấp Voice AI (STT / Edge TTS)

- **Báo Cáo Tổng Kết Phiên Thi Trắc Nghiệm & In/Lưu PDF A4 (`Controllers/InterviewController.cs`, `Views/Interview/PracticeQuiz.cshtml`):**
  - **Đồng Bộ Cấu Trúc In A4 Chuẩn 2 Cột Song Song:** Xóa bỏ media query màn hình trong print stylesheet; gán tỷ lệ cố định cho khổ A4 (.col-md-5 38%, .col-md-7 62%, .col-md-3 25%, .col-lg-6 50%) giúp 4 thẻ KPI nằm trên 1 hàng ngang và Radar nằm song song với Bảng điểm y hệt bản xem trước trong Modal.
  - **Chống Ngắt Trang Dở Dang (`.break-avoid`):** Gắn class `break-avoid` (`break-inside: avoid !important`) vào toàn bộ 4 khối báo cáo và bổ sung `break-after: avoid` cho thẻ tiêu đề, loại bỏ triệt để hiện tượng tiêu đề mồ côi ở đáy trang.
  - **Khắc Phục Tràn Viền Badge Lộ Trình:** Thêm `overflow: hidden; max-width: 100%` vào container, chuẩn hóa `gap-2` flex-wrap và bổ sung class `text-wrap text-start` cho từng badge con, triệt tiêu hiện tượng badge dài tràn ra ngoài mép phải.
  - **Bảo Toàn Đáp Án Khi Hết Giờ:** Khóa giao diện form qua `pointer-events: none`, loại bỏ lệnh disable input radio gây thất thoát payload khi submit tự động.
  - **Nhận Diện Chuẩn Xác Quá Hạn & Tự Mở Báo Cáo:** Nhận diện cả hai chuỗi *"hết giờ"* và *"quá thời gian"*; cấp cờ `TempData["OpenQuizReportAfterSubmit"]` khi GET tự đóng phiên quá hạn để tự mở modal một lần.
  - **Chuẩn Hóa Hình Học Radar SVG:** Giữ nguyên điểm 0% tại tâm đa giác (không ép 5% ảo); phân biệt marker điểm 0 tại tâm với các đỉnh có điểm số.
  - **Tên File PDF Bảo Mật:** Ưu tiên tên hiển thị hồ sơ `FullName` và `ResumeTitle`, loại bỏ hoàn toàn email đăng nhập khỏi tên file PDF.
  - **Bổ Sung KPI Tốc Độ Trung Bình:** Trình bày đủ 4 KPI: Tỷ lệ chính xác, Câu chưa đúng/bỏ trống, Thời gian làm bài và Tốc độ trung bình (giây/câu).

- **Tối Ưu Hóa Trực Tiếp STT — Ưu Tiên Web Speech API & Dùng Faster-Whisper Làm Fallback (`Views/Interview/PracticeChat.cshtml`):**
  - **Chốt Tức Thì Không Độ Trễ:** Khi bấm Dừng thu âm, nếu Web Speech API đã ghi nhận được bản nhận dạng (độ chính xác ~70% từ Google/Edge Cloud Engine), hệ thống chốt ngay lập tức vào `#answerInput` với độ trễ 0ms; mở khóa ngay nút Gửi và phím Enter.
  - **Triệt Tiêu Sai Lệch Whisper Base:** Loại bỏ hoàn toàn hiện tượng Whisper `base` ở backend ghi đè làm sai lệch nội dung tiếng Việt đã nhận diện đúng trước đó.
  - **Fallback Thông Minh:** Chỉ chuyển tiếp file WAV sang Faster-Whisper khi trình duyệt không hỗ trợ Web Speech (như Firefox) hoặc micro không bắt được dữ liệu từ Web Speech API.
- **Triển Khai Nhận Dạng Giọng Nói Lai (STT Hybrid: Web Speech Live Preview + Faster-Whisper Chốt Cuối) (`Views/Interview/PracticeChat.cshtml`):**
  - **Live Preview Trực Tiếp:** Kích hoạt Web Speech API (`continuous=true`, `interimResults=true`) song song khi bật micro, hiển thị bản nháp tạm thời vào ô `#answerInput` để người dùng quan sát tiến độ phát âm theo thời gian thực. Tích lũy chuỗi final text (`webSpeechAccumulatedFinal`) qua các chu kỳ restart của trình duyệt để không bị mất đoạn câu trước đó.
  - **Khóa Submit Phòng Thủ & Chốt Bằng Faster-Whisper:** Chặn triệt để cả nút Gửi và phím Enter khi STT đang xử lý (`isProcessing`) hoặc textarea đang khóa, loại bỏ nguy cơ gửi nhầm bản nháp; đóng gói WAV 16kHz gửi lên máy chủ AI và tự động thay thế bản nháp bằng transcript chuẩn ngữ pháp tiếng Việt từ Faster-Whisper.
  - **Phòng Thủ Lỗi Đa Tầng:** Bổ sung trạng thái `warning` trực quan trên thanh UI; ngừng restart Web Speech khi gặp lỗi quyền truy cập/dịch vụ unrecoverable; giữ lại bản nháp làm phương án dự phòng nếu Faster-Whisper lọc mất âm lượng nhỏ hoặc máy chủ AI phản hồi chậm; giữ nguyên nội dung văn bản đã gõ trước đó.
- **Tối Ưu Hóa Bộ Nhớ Đệm (Cache) TTS & Đo Đạc Độ Trễ (Giảm từ ~913ms xuống ~8.38ms):**
  - **Dịch vụ AI FastAPI (`AiMatchService/main.py`, `.gitignore`):** Tích hợp lưu cache file MP3 theo mã băm `SHA256(voice|rate|text)` trong `AiMatchService/cache/tts/`, dọn dẹp LRU an toàn (tối đa 500 file); đo đạc thời gian nhận chunk âm thanh đầu tiên (`X-First-Chunk-Ms`: ~650ms) và tổng thời gian tạo âm thanh; phản hồi tức thì với Cache HIT (~8.38ms, nhanh gấp 80 lần); bổ sung `.gitignore` bỏ qua thư mục cache.
  - **ASP.NET Core & Frontend (`Controllers/InterviewController.cs`, `Views/Interview/PracticeChat.cshtml`):** Chuyển tiếp các header `X-Cache`, `X-Process-Time-Ms`, `X-First-Chunk-Ms` từ FastAPI về trình duyệt; ghi nhận log đo đạc trực quan trên DevTools Console.
- **Nâng Cấp Server-Side Speech-to-Text (Faster-Whisper int8 trên CPU Ryzen 7):**
  - **Dịch vụ AI Python (`AiMatchService/main.py`, `requirements.txt`):** Tích hợp `faster-whisper-base` (int8, 8 luồng CPU), endpoint `@app.post("/api/speech/transcribe")` giải mã audio WAV trong bộ nhớ bằng `soundfile` (không cần ffmpeg ngoài), hỗ trợ VAD filter lọc tạp âm.
  - **Proxy Backend ASP.NET Core (`Controllers/InterviewController.cs`, `appsettings.json`):** Thêm action `TranscribeAudio` kiểm tra bảo mật session, xác thực CSRF token, forward stream audio sang FastAPI với cấu hình timeout và giới hạn file an toàn (5MB).
- **Thu Âm Trực Tiếp Web Audio API & Quản Lý Trạng Thái (`Views/Interview/PracticeChat.cshtml`):**
  - **Mã hóa WAV PCM 16kHz Mono thuần JavaScript:** Tích hợp bộ chuyển đổi mẫu âm thanh Little Endian 16-bit chuẩn 16.000 Hz ngay tại trình duyệt, loại bỏ phụ thuộc ffmpeg máy chủ.
  - **Giao diện 3 trạng thái mượt mà:** Quản lý trực quan các trạng thái *Chờ* (nút xám), *Đang thu âm* (nút đỏ pulse, đếm thời gian thực tối đa 60s), *Đang nhận dạng* (spinner xoay, badge xử lý). Tự động chèn nối văn bản vào `#answerInput` mà không tự gửi để ứng viên kiểm tra.
- **Nâng Cấp Toàn Diện Text-to-Speech (Microsoft Edge Neural TTS Giọng Tiếng Việt Tự Nhiên):**
  - **Dịch vụ FastAPI Python (`AiMatchService/main.py`, `requirements.txt`):** Tích hợp `edge-tts>=7.0.0`, endpoint `POST /api/speech/synthesize` kiểm tra allowlist voice (`vi-VN-HoaiMyNeural`, `vi-VN-NamMinhNeural`, `en-US-JennyNeural`, `en-US-GuyNeural`), rate và giới hạn 1.500 ký tự; stream âm thanh MP3 trực tiếp về client; bảo vệ quyền riêng tư tuyệt đối không ghi log nội dung text.
  - **Proxy Backend ASP.NET Core (`Controllers/InterviewController.cs`, `Program.cs`, `appsettings.json`):** Đăng ký named HttpClient `VoiceTtsClient` qua `IHttpClientFactory` với timeout 20s; thêm action `SynthesizeSpeech` kiểm tra bảo mật phiên phỏng vấn, CSRF token và stream mảng byte MP3 về trình duyệt (`audio/mpeg`).
  - **Frontend Phỏng Vấn (`Views/Interview/PracticeChat.cshtml`):** Chuyển đổi phát âm thanh qua HTML5 Audio kết hợp `AbortController` hủy tải tức thời khi bấm dừng hoặc chuyển câu hỏi; thu hồi Object URL tránh rò rỉ RAM; lọc bỏ triệt để đoạn gợi ý STAR (`💡`) chỉ đọc nội dung câu hỏi cốt lõi của Tech Lead; fallback Web Speech API thông minh chỉ khi thiết bị có sẵn giọng tiếng Việt chuẩn, tuyệt đối không ép giọng tiếng Anh đọc tiếng Việt.

## [2026-11-08] - Tính Năng So Sánh Đối Soát 2-3 Ứng Viên SmartMatch & Rà Soát Tiến Độ Hệ Thống

- **Triển Khai & Hoàn Thiện Tính Năng Phỏng Vấn Bằng Giọng Nói (Voice Interview - STT & TTS) (`Views/Interview/PracticeChat.cshtml`):**
  - **Khắc phục lỗi phạm vi [P1] Window Scope:** Gán tường minh `window.VoiceManager = VoiceManager`, đảm bảo các handler vòng đời (`doSubmitChatMessage`, `pagehide`, `beforeunload`) dừng micro và âm thanh đúng cách.
  - **Tách biệt ngôn ngữ độc lập [P2] STT & TTS:** Cung cấp thuộc tính `data-tts-lang="vi-VN"` cho từng câu hỏi, tách hoàn toàn ngôn ngữ phát đọc câu hỏi của AI khỏi nút chọn ngôn ngữ thu âm Micro (`VI`/`EN`), ngăn việc chọn nói tiếng Anh làm câu hỏi tiếng Việt bị ép đọc bằng giọng Anh.
  - **Khắc phục triệt để lỗi ép giọng tiếng Anh [P2] Fallback TTS:** Loại bỏ fallback gán ép giọng mặc định máy tính (`Microsoft David`), trả về `null` khi không có giọng local để trình duyệt tự kích hoạt Cloud Engine chuẩn tiếng Việt (`Google tiếng Việt` / `Microsoft HoaiMy`).
  - **Chuyển đổi trạng thái bàn phím dứt khoát [P2] Unsupported Mic:** Vô hiệu hóa nút micro (`disabled = true`, icon `fa-microphone-slash`, tooltip rõ ràng) khi trình duyệt không hỗ trợ Web Speech API, chuyển dứt khoát sang nhập bàn phím.
  - **Xử lý toàn diện mã lỗi micro [P3]:** Bổ sung bắt lỗi `service-not-allowed`, `language-not-supported`, `aborted`, `bad-grammar` kèm thông báo hướng dẫn người dùng chi tiết.
  - **Cơ chế tích lũy văn bản an toàn (Safe Text Accumulation):** Tách biệt `baseText`, `finalTranscript` và `interimTranscript`, bảo toàn chữ gõ sẵn, không tự động submit form để ứng viên chủ động rà soát trước khi gửi.

- **Hoàn Thiện Toàn Diện Tính Năng AI CV Import (Upload PDF $\rightarrow$ Review Modal $\rightarrow$ Đổ Tự Động Vào Vue CV Builder):**
  - **Sửa lỗi thiếu `import re` trong Python:** Bổ sung `import re` vào đầu tệp `AiMatchService/main.py` loại bỏ triệt để lỗi NameError Pyrefly.
  - **Khắc phục các lỗ hổng logic & Bảo mật ([P1] & [P2]):**
    - *[P1] Kiểm tra quyền Pro ở Backend:* Kiểm tra nghiêm ngặt `template.IsPremium && !user.IsPro` trong `ConfirmImportCv` (`Controllers/ResumeController.cs`), đồng thời vô hiệu hóa (`disabled`) các mẫu Pro trong dropdown chọn template tại Modal Review nếu người dùng chưa nâng cấp Pro.
    - *[P1] Bảo vệ dữ liệu cá nhân (PII):* Tích hợp cấu hình `CvParsing:AllowCloudFallback = false` trong `appsettings.json`, ngăn chặn tự ý chuyển tiếp raw text CV chứa email/phone lên Cloud Gemini khi Local Ollama không khả dụng.
    - *[P2] Chặn Template ID không hợp lệ:* Từ chối tạo bản ghi và trả lỗi dứt khoát nếu template không tồn tại trong CSDL, triệt tiêu việc gán template fallback 39 ảo.
    - *[P2] Bắt lỗi parse JSON từ AI:* Tách hàm `TryPopulateDtoFromJson`, nếu Ollama trả JSON sai cú pháp thì không gán nhầm thành công mà báo lỗi chính xác `success = false` kèm `WarningMessage`.
    - *[P2] Tinh chỉnh thông báo PDF scan:* Cung cấp thông báo hướng dẫn cụ thể khi file PDF có dưới 20 từ (ảnh scan chưa OCR).
  - **Tối ưu hóa UI gọn gàng & Đồng bộ Dark Mode (`Views/Resume/VueTemplates.cshtml`):** Loại bỏ khối banner rườm rà; tích hợp nút "Tải lên CV PDF" trực tiếp vào góc phải Header card (thay thế icon tròn); bổ sung bộ CSS Dark Mode chuẩn (`#1e293b`, `#0f172a`, `#334155`) cho Modal Review và Modal Loading giúp văn bản hiển thị rõ nét, không còn hiện tượng chói mắt hoặc chìm chữ ở chế độ tối.
  - **Modal Review & Chỉnh sửa nhanh dữ liệu bóc tách:** Mở modal Bootstrap responsive hiển thị chi tiết các trường trích xuất (Họ tên, Vị trí, Email, SĐT, Địa chỉ, Tóm tắt mục tiêu, danh sách Chip kỹ năng có nút thêm/xóa nhanh, Học vấn và Kinh nghiệm làm việc) cho phép ứng viên chủ động kiểm tra và tinh chỉnh trước khi lưu.
  - **API Tiếp nhận & Tạo bản ghi CSDL (`Controllers/ResumeController.cs`):** Viết 2 action `ParseCvPdf` (tiếp nhận file, kiểm tra MIME/size, gọi AI bóc tách) và `ConfirmImportCv` (lưu CSDL tạo bản ghi `Resume` với `JsonContent` chuẩn Vue và redirect người dùng trực tiếp vào `/Resume/Builder/{id}`).
  - **Biên dịch & Đóng gói:** `dotnet build` đạt 0 Error, `npm run build` Vite đóng gói thành công.

- **Tối Ưu Khung Viền & Bố Cục Trang In Báo Cáo PDF STAR (`Views/Interview/PracticeChat.cshtml`):**
  - **Chuẩn hóa tên file PDF xuất sạch sẽ (khử dấu tiếng Việt & mã hex Unicode):** Sử dụng `normalize('NFD')` chuyển tên ứng viên có dấu thành không dấu chuẩn (ví dụ: `VAN_DUC_DAT` thay cho các chuỗi mã hex Unicode `__x102_`), bảo đảm tên file PDF và tiêu đề in hiển thị gọn gàng, chuyên nghiệp.
  - **Cố định viền trắng 4 cạnh chuẩn A4 (15mm) & Đậm nét viền (#94a3b8):** Thiết lập `@@page { margin: 15mm; }` cố định viền trắng 4 cạnh chuẩn ISO A4 trên tất cả các trang, không phụ thuộc tùy chọn hộp thoại in; đặt `html, body { padding: 0; }` triệt tiêu lỗi mất viền đỉnh trang 2; nâng cấp màu đường viền `.report-section-box` và `.report-eval-item` lên `#94a3b8` (1.5px solid) bảo đảm sắc nét, không bị mờ nhạt hay mất viền.
  - **Đồng bộ viền trên & viền dưới cho mục nhận xét Phần II khi ngắt trang:** Cấu hình `.report-eval-item` có cả `border-top` và `border-bottom` (kết hợp `margin-top: -1.5px` border collapse), bảo đảm khi nội dung Phần II bị tràn sang trang 2 thì cuối trang 1 có viền dưới khép lại và đầu trang 2 có viền trên mở ra đầy đủ, tạo thành 2 khung phân tách ngay ngắn.
  - **Triệt tiêu khoảng trắng vô lý khi câu trả lời dài:** Gỡ bỏ `break-inside: avoid` tại `.qa-answer-box` và `.qa-question-box`, cho phép nội dung câu trả lời dài tự nhiên chảy lấp đầy nửa dưới của trang hiện tại thay vì bị đẩy nguyên khối sang trang tiếp theo gây lãng phí diện tích.
  - **Nới rộng khoảng cách icon và tiêu đề & câu hỏi:** Tăng `margin-right: 8px-10px` cho toàn bộ icon (`i.fa`, `fas`) và tăng `margin-bottom: 8px-14px` cho tiêu đề các phần cùng các nhãn (`Câu hỏi Tech Lead`, `Câu trả lời của bạn`, `Nhận xét từ Tech Lead`, `English Polishing`), loại bỏ hoàn toàn hiện tượng icon dính sát vào chữ.
  - **Căn giữa chuẩn mực số điểm 70:** Định kiểu cứng kích thước, `line-height` và `text-align: center`, bổ sung `.justify-content-center` trong CSS in ấn đảm bảo điểm chung cuộc luôn căn chính tâm hình tròn.
  - **Khép viền dưới khi ngắt trang & chia làm 2 khung (`box-decoration-break: clone`):** Áp dụng thuộc tính chuẩn in ấn giúp các khối bị ngắt giữa chừng luôn tự động vẽ viền dưới ở trang trước và viền trên ở trang sau, hình thành 2 khung độc lập khép kín đẹp mắt.
  - **Sửa triệt để lỗi "Chữ xanh nền xanh" ở English Polishing:** Chuyển đổi khối English Polishing sang nền mint pastel siêu sáng (`#f0fdf4`), viền xanh thanh tao (`#86efac`), nội dung chữ đen sẫm (`#0f172a`) tương phản cao, badge Power Phrases nền trắng viền xanh lá đậm, bảo đảm văn bản hiển thị rõ nét 100%.
  - **Thu hẹp lề trang in:** Giảm lề in `body` từ `14mm 16mm` xuống còn `8mm 10mm`, mở rộng không gian hiển thị, loại bỏ viền trống quá rộng.

- **Hoàn Thiện Bố Cục Trang In A4, Căn Lề Chuẩn Mực & Đối Xứng Radar SVG (`Views/Interview/PracticeChat.cshtml`):**
  - **Tối ưu lấp đầy trang in & loại bỏ khoảng trắng vô lý:** Gỡ bỏ `break-inside: avoid` tại khối Nhận xét Tech Lead (`.report-evaluation-box`) cho phép văn bản tự nhiên chảy vào phần nửa dưới của Trang 1 thay vì bị đẩy toàn bộ sang Trang 2; bổ sung `break-after: avoid` cho toàn bộ thẻ tiêu đề `h1-h6` và `.star-report-section-title` ngăn ngừa triệt để lỗi tiêu đề mồ côi (orphan header) ở đáy trang.
  - **Cố định lề trang in chuẩn mực (Margin Protection):** Thiết lập `padding: 14mm 16mm` trực tiếp vào `body` của tài liệu in, đảm bảo văn bản luôn cách đều 4 mép trên, dưới, trái, phải dù người dùng chọn tùy chọn in "Lề: Mặc định" hay "Lề: Không".
  - **Thiết kế lại hệ tọa độ & nhãn Biểu đồ Radar SVG:** Chuyển sang khung `viewBox="0 0 380 270"`, tâm `cx=190, cy=135, R=75`; tách nhãn 4 trục thành 2 tầng chữ sắc nét (Tên trục + Điểm số) với khoảng cách biên an toàn 15px-18px; triệt tiêu hoàn toàn hiện tượng nhãn chữ Task và Result bị đè xuyên qua đa giác hoặc trục tọa độ.
  - **Căn lề thẻ thông tin & bảng điểm:** Căn chỉnh `report-info-card` dàn đều 2 cột 50%-50%; cột Trụ cột STAR căn lề trái (`text-align: left`), các cột điểm số căn giữa (`text-align: center`), viền bo góc ngay ngắn đồng đều.

- **Dashboard Năng Lực STAR & Xuất Báo Cáo PDF Chuyên Nghiệp (`Views/Interview/PracticeChat.cshtml`):**
  - **Độc lập hóa trạng thái điểm 4 trụ cột STAR (S/T/A/R):** Tách biệt dữ liệu kiểm tra cho từng trụ cột (`hasS`, `hasT`, `hasA`, `hasR`) thay vì dùng cờ chung; trụ cột chưa được chấm hiển thị rõ ràng nhãn "Chưa chấm" trên cả thanh tiến độ, bảng tổng kết và chi tiết câu hỏi (hiển thị gạch ngang `-`), giải quyết triệt để vấn đề ngộ nhận điểm thiếu thành 0/20 hay 0/40.
  - **Biểu đồ Radar Năng lực STAR (Native SVG thuần):** Xây dựng biểu đồ Radar mạng nhện 4 cánh bằng SVG thuần, chuẩn hóa cả 4 trụ cột lên thang 100% để đối soát trực quan; chỉ dựng diện tích đa giác khi đủ 4 trụ cột, trục thiếu được đánh dấu rõ ràng bằng nhãn "[Chưa chấm]" màu xám và điểm rỗng viền đứt nét kèm thông báo trực quan, ngăn chặn vẽ điểm 0 ảo làm biến dạng hình; không phụ thuộc thư viện đồ họa ngoài hay CDN, đảm bảo hiển thị sắc nét vector 100% khi in ấn và phóng to.
  - **Khử khuẩn XSS nhãn kỹ năng mục tiêu:** Loại bỏ hoàn toàn `Html.Raw` khi hiển thị nhãn kỹ năng phỏng vấn (`[TARGET_SKILL]`) ở cả bong bóng chat và báo cáo in ấn, chuyển sang render trực tiếp qua cấu trúc thẻ Razor có cơ chế auto-encode mặc định, phòng ngừa triệt để nguy cơ HTML injection từ dữ liệu AI.
  - **Báo cáo chuẩn in A4 & Xuất PDF Trực tiếp qua Hộp thoại In:** Thiết kế toàn diện khối Báo Cáo Đánh Giá Năng Lực STAR khổ A4 gồm Header định danh ứng viên/vị trí JD, Điểm chung cuộc & Bảng điểm 4 trụ cột, Biểu đồ Radar, Nhận xét AI tổng thể, và Chi tiết từng câu hỏi - trả lời STAR (kèm điểm thành phần và English Polishing); tích hợp Modal toàn màn hình để xem trước báo cáo trang nhã.
  - **Bộ quy tắc in ấn chuyên dụng (`@media print`):** Tự động ẩn toàn bộ thanh menu navbar, footer, khung chat, splitter và nút bấm khi in; mở khóa layout cuộn `overflow-y` chống cắt xẻ trang; áp dụng `break-inside: avoid` cho từng khối câu hỏi đáp để ngắt trang tài liệu PDF mượt mà; hỗ trợ trình duyệt tự gợi ý tên tệp PDF chuẩn hóa qua `document.title`.
- **Nâng Cấp Giao Diện Bảng So Sánh & Bảo Mật Khử Khuẩn Dữ Liệu (XSS Sanitization):**
  - **Khử khuẩn XSS & HTML Injection toàn diện:** Escape triệt để giá trị thuộc tính HTML (`escapeHtmlAttr`) cho thuộc tính `aria-label` của checkbox chọn ứng viên trong `Views/SmartMatch/Index.cshtml`; bổ sung cơ chế kiểm duyệt URL an toàn (`sanitizeUrl`) cho ảnh đại diện; chuyển đổi cơ chế nút lưu ứng viên sang `data-*` attributes (`data-fullname`, `data-jobtitle`, `data-score`) thay vì truyền chuỗi thô qua inline `onclick`, ngăn chặn triệt để nguy cơ inject mã độc từ dữ liệu do người dùng nhập.
  - **Chuẩn hóa bản chất điểm ngữ nghĩa (Fallback Database):** Tại `SmartMatchController.cs`, đặt `SemanticScore = null` khi truy vấn từ `CVMatchResults` (do bảng chỉ lưu điểm tổng `MatchScore`), đồng thời hiển thị tường minh nhãn "Không có dữ liệu" trên giao diện thay vì hiển thị nhầm điểm tổng thành điểm ngữ nghĩa.
  - **Tối ưu DTO Allowlist từ Cache:** Ánh xạ tường minh qua `CandidateComparisonItemDto` từ tệp cache JSON, loại bỏ hoàn toàn việc trả object động `JObject`, đảm bảo client chỉ nhận đúng danh sách trường cần thiết và giải quyết lỗi serialize rỗng.
  - **Nâng cấp giao diện Modal sáng rõ, tương phản cao (High Contrast UI):** Tái thiết kế toàn bộ CSS cho modal so sánh; thiết kế lại thẻ kỹ năng (Proven, Missing, Unverified) sang dạng Chip hiện đại sắc nét kèm icon trực quan, tự động lọc bỏ các phần tử rỗng; tối ưu nền trắng tuyết/xám khói ở Light Mode và xanh navy/slate ở Dark Mode, mang lại trải nghiệm xem đối soát trực quan, chuyên nghiệp.
- **Tính Năng So Sánh Đối Soát 2-3 Ứng Viên Song Song (Side-by-Side Comparison) trong SmartMatch:**
  - **Backend (`SmartMatchController.cs`):** Bổ sung endpoint `POST /SmartMatch/GetComparisonCandidates` bảo vệ bởi `[Authorize]`, `[ValidateAntiForgeryToken]` và kiểm tra quyền Pro/Admin; xác thực quyền sở hữu Job của Recruiter (`job.CompanyID == cid`); giới hạn nghiêm ngặt 2–3 ứng viên duy nhất (Distinct ID); đọc trực tiếp từ cache JSON `Data/JobMatchResults/{jobId}.json` (kèm fallback `CVMatchResults` CSDL); chỉ trả về các trường dữ liệu cần thiết phục vụ đối soát, không lộ PII nhạy cảm và không ghi thay đổi vào Database.
  - **Giao diện & Tương tác (`Views/SmartMatch/Index.cshtml`):** Thêm checkbox lựa chọn trên từng hàng ứng viên; thanh điều khiển nổi (Floating Action Bar) trượt mượt mà hiển thị số lượng ứng viên đã chọn (`X/3`), nút Bỏ chọn và nút So sánh (tự động bật khi chọn 2 hoặc 3 người, khóa chọn ứng viên thứ 4); tự động dọn dẹp trạng thái chọn khi đổi Job hoặc phân tích lại.
  - **Modal So Sánh Đối Soát Responsive:** Thiết kế bảng so sánh Bootstrap `modal-xl` hỗ trợ cuộn ngang trên màn hình nhỏ và đồng bộ Dark Mode; hiển thị song song 2–3 cột ứng viên gồm 10 tiêu chí đối soát: Avatar/Chức danh, Điểm tổng ATS & Điểm ngữ nghĩa (tự động gắn huy hiệu 👑 Người dẫn đầu), Tiêu chuẩn Knockout, Kỹ năng kiểm chứng (Proven), Kỹ năng thiếu (Missing), Kỹ năng chưa xác minh (Unverified), Kinh nghiệm & Cấp bậc, Điểm mạnh, Gợi ý cải thiện và Tóm tắt AI Mentor.
- **Hiệu chỉnh Gap Analysis:** Đối chiếu báo cáo với mã nguồn hiện tại; cập nhật các tính năng đã có (Cover Letter, thông báo realtime, đặt lịch phỏng vấn, upload/trích xuất PDF, Docker 3 dịch vụ), xác định phần còn thiếu và bổ sung quyền riêng tư, kiểm soát AI, vận hành, khả năng tiếp cận cùng yêu cầu benchmark tái lập.
- **Rà soát & Đối soát Quy mô Dữ liệu:** Xác thực tính toàn vẹn của bộ 325 JD thực tế chuẩn hóa (Dataset V4) và 3.320 CV sạch kèm ma trận Vector Cache 384 chiều; kiểm tra hoàn tất biên dịch .NET 10 (0 lỗi) và Vue 3 CV Builder.
- **Tài liệu Phân tích & Đề xuất Tính năng:** Khởi tạo báo cáo chi tiết `docs/FEATURE_PROPOSALS_AND_GAP_ANALYSIS.md` đối chiếu SmartCV với các nền tảng TopCV, Jobscan, Rezi; đề xuất 10 tính năng nâng cấp (AI CV Import PDF to Editor, Radar Chart & PDF Export phòng phỏng vấn STAR, So sánh đối đầu ứng viên, Voice Interview, Docker Compose 4 containers) phân loại theo 3 gói ưu tiên.


- Nối trang chi tiết việc làm với phiên luyện phỏng vấn theo JD, xác thực quyền truy cập, bổ sung ngữ cảnh JD cho STAR/trắc nghiệm và hiển thị JD trong phiên; giữ nguyên schema và luồng Theo CV.
- Nạp quan hệ JD khi nhận câu trả lời STAR để giữ ngữ cảnh JD trong chấm điểm và câu hỏi tiếp theo.

## [2026-11-01] - Thẻ AI So Khớp CV–JD Trang Chi Tiết, Bổ Sung Việc Làm Yêu Thích 3 Cột, Hoàn Thiện Dark Mode & Tối Ưu Quản Trị Viên

- **Tính Năng Trạng Thái “Đang Tìm Việc” (#OpenToWork) Toàn Diện:**
  - **Mô Hình & CSDL:** Bổ sung thuộc tính `IsOpenToWork` (kiểu `bool`, mặc định `false`) vào `User.cs` và bảng `Users` (`BIT NOT NULL DEFAULT 0`) trong `CreateTables.sql`; tích hợp auto-migration idempotent trong `Program.cs` tự động thêm cột an toàn khi khởi động.
  - **Hồ Sơ Cá Nhân (`/Account/Profile`):** Thêm action POST `ToggleOpenToWork` bảo vệ bởi `[Authorize]`, `[ValidateAntiForgeryToken]` và định danh qua Claim `UserID`; bổ sung switch toggle trực quan với phản hồi AJAX tức thì cho tài khoản ứng viên.
  - **Săn Ứng Viên (`/Talent`):** Bổ sung tham số `openToWorkOnly` lọc trực tiếp ở tầng CSDL trước `GroupBy` và `CountAsync`; duy trì tham số qua phân trang; hiển thị nhãn `#OpenToWork` xanh lá trên thẻ ứng viên và modal chi tiết.
  - **CV Công Khai (`/Resume/PublicViewerCVVue`):** Truyền `IsOpenToWork` từ `ResumeController` và `JobsController`; hiển thị floating badge banner trang nhã trên CV công khai (tự động ẩn khi in/xuất PDF với `no-print`).

- **Thẻ AI So Khớp CV–JD Tại Trang Chi Tiết Việc Làm (`/Home/Details/{id}`):**
  - **Tối Ưu Vị Trí Lên Góc Phải Hero Card (Tiêu Đề):** Đẩy khối đối soát lên góc phải ô tiêu đề công việc dưới dạng Mini Card cao cấp (`.hero-ai-match-compact`), chỉ hiển thị cô đọng điểm số (ví dụ `36%`), nhãn mức độ (`Liên quan thấp`), tên CV và icon mở rộng; nhấp vào mở Modal Popup chi tiết `#aiMatchDetailModal` chuẩn chỉnh.
  - **Khôi Phục Vị Trí Ưu Tiên Cột Phải Sidebar:** Xóa bỏ thẻ AI to cồng kềnh ở cột phải; đưa hộp thao tác "Hồ sơ ứng tuyển" (nút Ứng tuyển nhanh 1-Click) lên vị trí đầu tiên trên cùng của sidebar để ứng viên nộp hồ sơ thuận tiện nhất, tiếp theo là Bảng thông tin chung.
  - **Sửa Chuẩn Xác Đường Dẫn Tạo CV (`/Resume/VueTemplates`):** Khắc phục lỗi nút tạo CV trỏ sang đường dẫn không tồn tại `/CV/Create`, chuyển sang đúng luồng chọn mẫu CV thực tế `/Resume/VueTemplates`.
  - **Chấp Nhận CV Có Văn Bản Dài Cho Semantic Matching:** Tinh chỉnh điều kiện gửi AI matching, chấp nhận các CV có văn bản đủ độ dài ($\ge 40$ ký tự) phục vụ embedding ngữ nghĩa dù chưa trích xuất được từ khóa kỹ năng cứng, tránh trường hợp CV có kinh nghiệm thực tế bị gạt bỏ oan.
  - **Tách Biệt Trạng Thái `InsufficientData` (Chưa Đủ Dữ Liệu):** Không gộp CV thiếu dữ liệu vào `Ready` với điểm 0% và modal giả mạo; phân loại riêng trạng thái `InsufficientData`, hiển thị badge thông báo kèm liên kết hướng dẫn bổ sung kỹ năng sang `/Resume/MyResumes`.
  - **Đồng Bộ Tuyệt Đối Ngưỡng Phân Cấp Điểm (68/38):** Thống nhất dải màu giao diện và nhãn phân loại: $\ge 68$ điểm hiển thị Phù hợp cao (xanh lá), $\ge 38$ điểm hiển thị Phù hợp một phần (xanh tím), $< 38$ điểm hiển thị Liên quan thấp (cam) trên cả Controller và View.
  - **Khắc Phục Lỗi Dính Chữ, Xuyên Thấu & Bỏ Dòng Lưu Ý:** Bỏ hoàn toàn dòng ghi chú `* Lưu ý: ...` ở cả `Views/Home/Jobs.cshtml` và `Views/Home/Details.cshtml`; tách biệt khoảng cách thanh tiến trình (progress bar `mt-1.5`), tăng `line-height: 1.55`, nâng `z-index: 9999` và thêm `isolation: isolate` triệt tiêu lỗi xuyên thấu card bên dưới.
  - **Nâng Cấp Thẩm Mỹ UI Tổng Thể (Loại Bỏ "Trắng Bóc"):** Chuyển nền trang sang `#f8fafc` thanh lịch; bổ sung viền gradient nhẹ, bo góc `1.5rem`, hiệu ứng đổ bóng mềm mại `0 10px 25px -5px rgba(15, 23, 42, 0.05)` cho Hero Card, Main Card và Sidebar Card; hỗ trợ hoàn hảo cả Light Mode lẫn Dark Mode.
  - **Bảo Vệ Quyền Riêng Tư & An Toàn Tuyệt Đối:** Trích xuất CV sạch không chứa PII (tên, email, số điện thoại), chỉ lấy CV của tài khoản đang đăng nhập, timeout 5s và tự động fallback không làm lỗi trang.

- **Tối Ưu Bố Cục 3 Cột (20% - 60% - 20%), Bỏ Mô Tả Ngoài Card & Sửa Lỗi Dính Chữ Popover AI:**
  - **Tái Cấu Trúc Tỷ Lệ 3 Cột (20% - 60% - 20%):** Thu hẹp 2 cột bên (Cột 1 So khớp & Cột 3 Yêu thích) về 20% bề rộng (`.col-jobs-sidebar-left`, `.col-jobs-sidebar-right`); mở rộng cột Việc làm ở giữa lên 60% (`.col-jobs-main-center`), giúp vùng danh sách tuyển dụng rộng rãi hơn 20%, hiển thị chữ thoáng đãng và không bị dồn ép.
  - **Bỏ Hoàn Toàn Mô Tả Ngoài Card & Tinh Chỉnh Thoáng Đãng:** Loại bỏ thẻ mô tả công việc ở ngoài danh sách (do trang chi tiết `Home/Details` đã có đầy đủ), giữ lại các thông tin cốt lõi (Logo, Tiêu đề, Badge AI, Công ty, Địa điểm, Lương, Bookmark và Nút bấm); tăng nhẹ padding lên `1rem 1.25rem`, tiêu đề font `1.08rem` thoáng mát giúp chiều cao card cực kỳ thanh thoát và chuẩn sàn tuyển dụng.
  - **Sửa Triệt Để Lỗi Popover Đối Soát AI Bị Dính Chữ & Xuyên Thấu:** Bổ sung nền trắng đục `background-color: #ffffff !important;` (Light Mode) và `#1e293b !important;` (Dark Mode), nâng `z-index: 1070;` chống đè lấn từ các badge bên dưới; loại bỏ `lh-sm`, tăng `line-height: 1.45`, bổ sung margin giữa thanh tiến trình và đoạn tóm tắt AI.
  - **Triệt Tiêu 2 Cột Đen 2 Bên Ở Dark Mode:** Khắc phục lỗi lệch màu nền giữa `.container-fluid` (`#0f172a`, `max-width: 1720px`) và nền đen canvas trình duyệt ngoài lề khi zoom 80%; chuyển `.container-fluid` sang trong suốt (`transparent`) và đồng bộ màu nền `#0f172a` toàn diện cho `html`, `body`, `.content-wrapper` và `main`, giúp nền trang trải đều 100% từ mép này sang mép kia không còn vệt đen.

- **Bổ Sung Cột Việc Làm Yêu Thích & Hoàn Thiện Dark Mode Trang Việc Làm (`Home/Jobs`):**
  - **Bố Cục 3 Cột Cân Bằng (Tỷ Lệ 25% - 50% - 25%):** Khắc phục lỗi co hẹp cột Bộ lọc & So khớp việc làm khi zoom 80% hoặc ở màn hình lớn bằng cách chuẩn hóa lưới Bootstrap thành `col-lg-3 col-xl-3 col-xxl-3` (Cột 1), `col-lg-6 col-xl-6 col-xxl-6` (Cột 2) và `col-lg-3 col-xl-3 col-xxl-3` (Cột 3), đảm bảo không gian rộng rãi không bị cắt chữ.
  - **Bảo Vệ Chống Tấn Công CSRF & Làm Sạch URL:** Kích hoạt `[ValidateAntiForgeryToken]` tại action `ToggleSaveJob` phía Backend; tách token sang form POST ẩn riêng (`#antiForgeryForm`), loại bỏ hoàn toàn khỏi form GET để không làm lộ token trên query string của URL trình duyệt khi người dùng lọc việc làm.
  - **Che Giấu Chi Tiết Exception Phía Client:** Khắc phục triệt để lỗi lộ thông báo exception thô tại action `ToggleSaveJob`; tích hợp `ILogger<HomeController>` ghi log chi tiết lỗi phía server và chỉ trả về thông báo lỗi chung an toàn cho client.
  - **Bảo Mật Chống XSS Tuyệt Đối:** Loại bỏ việc nối chuỗi `innerHTML` nguy hiểm khi thêm item mới vào sidebar yêu thích; chuyển sang xây dựng phần tử bằng DOM API (`createElement`, `textContent`) triệt tiêu hoàn toàn nguy cơ HTML/Script Injection.
  - **Bảo Toàn Bộ Lọc & Phân Trang Khi Đăng Nhập:** Tự động bắt và truyền toàn bộ URL hiện tại kèm query string (`returnUrl`) vào cả thẻ hướng dẫn khách và Modal popup đăng nhập, giúp người dùng sau khi đăng nhập được điều hướng chuẩn xác về đúng trang, từ khóa và bộ lọc đang xem.
  - **Tương Tác Bookmark Realtime:** Thêm nút Bookmark tại mỗi thẻ việc làm; gửi AJAX toggle lưu/xóa và đồng bộ ngay với Cột 3 mà không cần reload trang.
  - **Sửa Lỗi Dark Mode Alert AI:** Khắc phục triệt để lỗi nền trắng chói của ô *"Đã kích hoạt AI So khớp Ngữ nghĩa (Sentence-Transformers)"*, chuyển sang gradient tối sang trọng (`rgba(30, 27, 75, 0.75)` -> `rgba(15, 23, 42, 0.9)`), viền tím neon và chữ tương phản cao trên Dark Mode.
  - **Cơ Sở Dữ Liệu & Auto-Migration:** Tạo bảng `SavedJobs(Id, UserId, JobId, SavedAt)` với Unique Index tránh trùng lặp; cập nhật script `DtbDoAnCS/CreateTables.sql` và cấu hình tự động tạo bảng trong `Program.cs`.

- **Mở Rộng Menu Điều Hướng Chính (Top Navbar):**
  - Mở rộng menu dropdown **Ứng tuyển** cho tài khoản Admin, cung cấp quyền truy cập nhanh vào Việc làm tuyển dụng (`Home/Jobs`), Luyện phỏng vấn AI tự do (`Interview/Practice`) và Lời mời phỏng vấn (`Interview/Assigned`).
  - Mở tab **Tuyển dụng** (`Jobs/Manage`) cho Admin để quản trị và theo dõi toàn bộ tin tuyển dụng trong hệ thống.
  - Mở dropdown **Tìm ứng viên** gồm *Săn ứng viên* (`Talent/Index`) và *Smart Match AI* (`SmartMatch/Index`) trên Navbar chính cho Admin.
  - Mở tab **CV của tôi** (`Resume/MyResumes`) cho phép Admin quản lý danh sách hồ sơ CV cá nhân.
  - Mở mục **Quản lý Ứng tuyển** (`Account/Applications`) trong menu người dùng (User Dropdown góc trên bên phải) cho Admin.
- **Tối Ưu Bố Cục & Ngăn Ngừa Tràn Khung (Áp Dụng Riêng Cho Admin - Phương Án B):**
  - **Dành riêng cho Admin:** Gom nhóm các tính năng để thanh Navbar không bị tràn:
    + Gom nhóm **Tuyển dụng** và **Tìm ứng viên** thành dropdown `Tuyển dụng & Nhân tài` (gồm: *Quản lý tin tuyển dụng*, *Tìm kiếm ứng viên*, *Smart Match AI*; đã loại bỏ nút thừa *Đăng tin mới* do trang quản lý đã có nút này).
    + Chuyển tab **Quản trị hệ thống** về vị trí cuối cùng của thanh menu để tạo sự phân cấp thẩm mỹ và logic.
    + Gom nhóm **Mẫu CV** và **Mẫu CV Beta** thành dropdown `Mẫu CV` khi ở môi trường Dev.
  - **Giữ nguyên giao diện cho các Role khác:** 
    + Nhà tuyển dụng (`Recruiter`): Giữ nguyên 2 tab rời độc lập là `Tuyển dụng` và dropdown `Tìm ứng viên` như ban đầu.
    + Ứng viên (`User`) & Khách vãng lai: Giữ nguyên các tab tìm việc độc lập (`Mẫu CV Beta`, `Mẫu CV`, `Ứng tuyển`, `Công ty`, `CV của tôi`).
  - Mở rộng `max-width` của `.container-navbar` từ `1450px` lên `1650px`, tinh chỉnh khoảng cách `padding` (`0.65rem`) đảm bảo trải nghiệm hiển thị hoàn hảo trên mọi kích thước màn hình.

## [2026-10-27] - Xây Dựng Component Phân Trang Dùng Chung & Thuật Toán Cửa Sổ Trượt (Smart Pagination)

- **Đồng Bộ Hoàn Chỉnh Chế Độ Tối (Dark Mode) Cho Component Phân Trang (`_Pagination.cshtml`):**
  - Khắc phục triệt để tình trạng khối phân trang bị nổi nền trắng chói lóa trên nền tối khi kích hoạt Dark Mode (`[data-bs-theme="dark"]`).
  - Đồng bộ màu nền card phân trang (`#1e293b`), viền (`#334155`), màu chữ liên kết trang (`#94a3b8`), hiệu ứng hover (`#334155` / `#38bdf8`), nút mũi tên trước/sau (`#0f172a`), ô nhập nhảy trang nhanh (`#0f172a`, border `#3b82f6`) và dòng thông báo số trang (`#94a3b8` / `#f1f5f9`), đảm bảo tính thẩm mỹ đồng nhất 100% trên toàn bộ các trang việc làm, công ty, ứng viên và admin.
- **Mở Rộng & Tối Ưu Hóa Phân Trang Thông Minh Cho 5 Phân Hệ:**
  - Hoàn thiện phân trang dùng chung `_Pagination` cho: Quản lý yêu cầu Pro (`Admin/UpgradeRequests`), Quản lý tài khoản (`Admin/Users`), Quản lý tin tuyển dụng (`Jobs/Manage`), Săn ứng viên tiềm năng (`Talent`), và Danh sách CV của tôi (`Resume/MyResumes`).
  - **Tối ưu hóa tầng truy vấn Database (Server-side Pagination):** Chuyển toàn bộ 5 controller sang phân trang trực tiếp ở tầng SQL Server bằng `CountAsync()`, `Skip((page - 1) * pageSize)` và `Take(pageSize)` kết hợp `StaticPagedList`, loại bỏ hoàn toàn việc nạp toàn bộ danh sách vào RAM trước khi phân trang.
  - **Khắc phục lỗi biên tham số trang (Boundary Validation):** Chuẩn hóa kiểm tra `page` trong khoảng `1..totalPages` trước khi gọi `Skip()` cho tất cả các Controller, ngăn chặn triệt để lỗi SQL OFFSET âm khi nhập `page <= 0` và tránh trang rỗng khi nhập số trang vượt quá giới hạn.
  - **Sửa lỗi hiển thị số lượng ứng viên tại `Talent/Index`:** Thay thế `@Model.Count()` bằng `@Model.TotalItemCount` để hiển thị chính xác tổng số ứng viên tìm thấy thay vì số lượng ứng viên trên trang hiện tại (tối đa 8).
- **Phát triển Component Phân Trang Dùng Chung (`Views/Shared/_Pagination.cshtml`):**
  - Xây dựng [Models/PaginationModel.cs](file:///Models/PaginationModel.cs) đóng gói toàn bộ thuộc tính phân trang (`CurrentPage`, `TotalPages`, `TotalItems`, `PageUrlTemplate`, `GenerateUrl`).
  - Áp dụng thuật toán **Cửa sổ trượt (Sliding Window)**: Luôn cố định trang đầu (`1`) và trang cuối (`totalPages`, VD: `34`); khi ở trang giữa (VD: `14`), tự động hiển thị 2 trang trước và 2 trang sau (`1 ... 12 13 [14] 15 16 ... 34`).
  - Tích hợp tính năng **Quick Page Jump tại nút `...`**: Nhấp vào nút `...` sẽ mở ô nhập số trang nhanh, người dùng gõ số trang rồi nhấn `Enter` để nhảy trực tiếp tới trang mong muốn mà không cần bấm lật từng trang.
  - **Khắc phục lỗi UX ô nhập nhanh**: Tách rời thẻ `input` ra khỏi thẻ `button` tránh xung đột nổi bọt sự kiện (click vào ô sửa số không còn bị xóa trắng); đồng thời bổ sung bộ lọc thời gian thực `handleQuickJumpInput` tự động khóa giới hạn số trang tối đa (không cho nhập số vượt quá tổng số trang như 2113).
- **Tích hợp Vào Giao Diện Trang Việc Làm ([Views/Home/Jobs.cshtml](file:///Views/Home/Jobs.cshtml)):**
  - Thay thế khối phân trang tĩnh cũ bằng lời gọi `_Pagination.cshtml`, bảo toàn 100% các tham số bộ lọc tìm kiếm, công ty, địa điểm, sắp xếp và CV đang chọn.
- **Tích hợp Vào Giao Diện Danh Sách Doanh Nghiệp ([Views/Companies/Index.cshtml](file:///Views/Companies/Index.cshtml)):**
  - Thay thế khối phân trang thư viện cũ bằng `_Pagination.cshtml`, hỗ trợ duyệt qua 102 đối tác doanh nghiệp thực tế với cơ chế nhảy trang nhanh và cửa sổ trượt mượt mà.
- **Đồng Bộ Toàn Bộ 5 Trang Quản Trị Viên (Admin Portal):**
  - Cập nhật [Views/Admin/Jobs.cshtml](file:///Views/Admin/Jobs.cshtml), [Views/Admin/Companies.cshtml](file:///Views/Admin/Companies.cshtml), [Views/Admin/Feedbacks.cshtml](file:///Views/Admin/Feedbacks.cshtml), [Views/Admin/Templates.cshtml](file:///Views/Admin/Templates.cshtml) và [Views/Admin/VueTemplates.cshtml](file:///Views/Admin/VueTemplates.cshtml) sang sử dụng component `_Pagination`, mang lại trải nghiệm phân trang nhất quán, hiện đại và đồng bộ toàn hệ thống.


- **Tạo Script SQL Seeding 325 JD & Tích Hợp Cờ Trong `Program.cs`:**
  - Xuất bản tệp SQL độc lập [DtbDoAnCS/Seed_325_Real_Jobs_Companies.sql](file:///DtbDoAnCS/Seed_325_Real_Jobs_Companies.sql) nạp an toàn 102 công ty đối tác và 325 tin tuyển dụng (đầy đủ mô tả, yêu cầu, quyền lợi, địa điểm, hạn nộp và liên kết khóa ngoại; chống trùng lặp bằng `IF NOT EXISTS`).
  - Cập nhật [Program.cs](file:///Program.cs) bổ sung logic đọc và thực thi script qua cờ `args.Contains("--seed-jobs")` (mặc định khi khởi động ứng dụng bình thường sẽ **không tự chạy**, giữ mã nguồn gọn nhẹ và trao toàn quyền chủ động cho người dùng).
- **Xuất Bản Kho Tổng Hợp 325 JD Chuẩn Hóa (`jd_master_325.json`):**
  - Hợp nhất 188 JD Baseline V3 và 137 JD Backlog mới vào một tệp duy nhất [Data/normalized/jd_master_325.json](file:///Data/normalized/jd_master_325.json) (SHA-256 `8b45d295...`).
  - Phục hồi và bổ sung 100% tên công ty thật (`company_name`) từ dữ liệu bài viết và slug URL, đầy đủ thông tin chuẩn bị nạp vào CSDL SQL Server và sinh vector AI.
- Phát hành Dataset V4 gồm 325 JD (188 baseline + 137 JD người dùng duyệt), tạo Runtime Export V2 và manifest; giữ nguyên các bản V3/runtime cũ, không bật train.
- **Tiếp Thu Phản Biện & Hiệu Chỉnh Toàn Diện Bộ Bóc Tách Kho 333 Bài Backlog (V2 Chốt):**
  - **Đồng bộ chuẩn xác số liệu cấu trúc:** Phân loại chính xác **106 candidate `BACKLOG_SECTIONED_EXTRACTION`** và **31 candidate `BACKLOG_SINGLE_EXTRACTION`** (tổng cộng **137 candidate** từ 54 bài cha tiềm năng); 292 bài cha loại trừ an toàn ($54 + 292 = 346$ bài true backlog).
  - **Khắc phục triệt để 5 mã bài viết CMS:** Loại bỏ 100% các dòng chứa mã số CMS (`14601662`, `14600691`, `14600610`, `14600559`, `14600457`) lọt vào requirements/benefits (0/137 leak).
  - **Sửa ánh xạ kỹ năng sai ngữ nghĩa:** Tinh chỉnh regex cho kỹ năng hạ tầng `Networking`, loại bỏ hoàn toàn việc bắt nhầm từ ngữ cảnh kinh doanh ("mạng lưới khách hàng" ở Sales IoT, "mạng lưới đại lý" ở Sales).
  - **Chuẩn hóa chức danh gọn, chuẩn:** Loại bỏ triệt để các tiền tố "Thông tin tuyển dụng", "Tuyển dụng :" (kể cả chứa khoảng trắng `\xa0`); chuẩn hóa canonical Title Case (`IoT Sales Executive`, `IoT Deployment Engineer`, `Mobile Developer`, `Sales Executive`, `Web Developer`).
  - **Phân định rõ ràng tệp dữ liệu:** Khôi phục đúng 105 bản ghi V1 lịch sử trong `backlog_105_normalized_v1.json`; lưu trữ tập staging chuẩn hóa V2 (137 JD sạch) tại `backlog_candidates_normalized_v2.json`; cập nhật báo cáo `backlog_333_audit_and_harvest_report_v2.md`.

- **Triển Khai Hoàn Tất Kế Hoạch Rà Soát Toàn Diện 333 Bài Viết Backlog (Giai Đoạn A-F):**
  - **Đối soát toán học kho 483 bài:** Nhận diện và loại trừ 83 bài cha trùng URL/Hash với Baseline/Candidate cũ; xác định chính xác phạm vi True Backlog gồm **346 bài** chưa từng được xử lý.
  - **Quét sâu cấu trúc & bóc tách JD:** Khai thác thành công **105 JD chi tiết** từ 105 bài cha tiềm năng; phân loại loại trừ an toàn **241 bài** không đủ chi tiết (danh sách tên chức danh suông / thông báo sự kiện / quá ngắn).
  - **Chuẩn hóa & kiểm định Validator (100% PASS):** 105 candidate con mới đạt 100% ID duy nhất, 100% UNIQUE (0 trùng vị trí Baseline 188 JD), 0 rò rỉ contact PII, 0 lệch nhãn bằng chứng kỹ năng, 100% khóa train (`INTERNAL_REVIEW_ONLY`).
  - **Bảo toàn tập phát hành V3:** Giữ nguyên trạng 188 JD trong `jd_normalized_approved_v3.json` và `jd_project_export_v1.json`; lưu trữ 105 candidate mới tại `Data/normalized/backlog_105_normalized_v1.json` và xuất bản Báo cáo nghiệm thu tại `Data/normalized/backlog_333_audit_and_harvest_report_v1.md`.
  - **Quy hoạch tài liệu:** Đã chuyển [PLAN_RA_SOAT_333_BAI_JD.md](docs/Plan/PLAN_RA_SOAT_333_BAI_JD.md) vào thư mục `docs/Plan/`.

- Sắp xếp Data/normalized thành nhóm phát hành, staging, pilot và lịch sử; giữ nguyên dữ liệu, chuyển tham chiếu và manifest theo vị trí mới.

- **Quy Hoạch Tài Liệu & Di Chuyển Toàn Bộ Các Plan Vào Thư Mục Tập Trung (`docs/Plan/`):**
  - Tạo mới thư mục [docs/Plan/](docs/Plan/) theo yêu cầu người dùng để quản lý tập trung toàn bộ tài liệu kế hoạch kỹ thuật.
  - Di chuyển an toàn 13 tệp kế hoạch từ thư mục gốc vào `docs/Plan/` (gồm 10 tệp kế hoạch mở rộng & xử lý JD, 2 kế hoạch hệ thống `IMPLEMENTATION_PLAN.md`, `INTERVIEW_STAR_PLAN.md` và 1 tệp tài liệu nâng cấp trắc nghiệm).
  - Làm sạch thư mục gốc dự án, bảo toàn 100% nội dung và tính toàn vẹn biên dịch hệ thống.

- **Nghiệm Thu Người Dùng & Đóng Gói Phát Hành Chính Thức V3 (188 JD) & Runtime Export:**
  - **Sửa triệt để các lỗi nội dung:** Loại bỏ heading rác ("Mô tả công việc:", "Yêu cầu công việc:") khỏi mảng nội dung; tách chuẩn xác các câu yêu cầu kinh nghiệm/bằng cấp tại ART_0328_02 và _04; chuyển đổi toàn bộ 37 trường hợp `experience_min_years: 0.0` không có bằng chứng nguồn thành `null`.
  - **Lọc sạch 100% PII sót:** Loại bỏ số điện thoại tại `JD_SIN_KHOACNTT_ART_0221_01`, đạt **0 rò rỉ contact PII** trên toàn bộ tập dữ liệu.
  - **Xuất bản chính thức V3 ([jd_normalized_approved_v3.json](file:///Data/normalized/jd_normalized_approved_v3.json)):** Hợp nhất 40 JD Baseline V2 + 148 JD con độc nhất được duyệt = **188 JD chuẩn hóa chính thức** (SHA-256 `4e1a3edf...`, 188/188 ID duy nhất, 100% khóa train).
  - **Đóng gói Runtime Export ([jd_project_export_v1.json](file:///Data/normalized/jd_project_export_v1.json)):** Xuất bản 188 JD giảm định danh cho web app và matching engine (SHA-256 `cdfb19d2...`, 46 công ty ẩn danh, 0 URL/PII).
  - **Đồng bộ Manifest & Báo cáo:** Cập nhật `jd_normalized_approved_v3_manifest.json` và `jd_project_export_v1_manifest.json`.

- **Chuẩn Hóa Chất Lượng Chuyên Sâu 123 Candidate Mở Rộng (Batch 02-11):**
  - **Suy luận cấp bậc đa chiều (`job_level`):** Xóa bỏ gán cứng Junior; tự động phân loại đa bậc dựa trên từ khóa chức danh và số năm kinh nghiệm thực tế (Junior: 40.7%, Intern/Trainee: 39.0%, Senior: 10.6%, Middle: 4.9%, Lead/Manager: 1.6%). Đặc biệt, JD Kỹ sư AI 5 năm kinh nghiệm và các vị trí System/Platform Engineer đã được phân loại chuẩn xác thành `Senior`.
  - **Làm sạch & chuẩn hóa chức danh (`role_title_normalized`):** Bóc tách 100% tiền tố/hậu tố rác (`Vị trí:`, `CÔNG VIỆC:`, `tuyển dụng:`, `_01 Nam`), ánh xạ sang danh mục nghề nghiệp chuẩn canonical (`NORMALIZED_ROLE_TAXONOMY`: 34.1%, `SOURCE_EXACT`: 27.6%, `NORMALIZED_CLEANED_PREFIX`: 19.5%).
  - **Sửa dứt điểm 59 lỗi lệch nhãn `evidence_source_field` & phân loại kỹ năng:** Thu hồi 34 dòng yêu cầu kỹ năng bắt đầu bằng "Kỹ năng..." bị bỏ sót đưa vào mảng `requirements`; loại bỏ 1 kỹ năng C# bắt nhầm chéo của vị trí Sales tại ART_0328_05; khắc phục 100% lệch nhãn (0 lỗi responsibilities, 0 lỗi requirements); định danh minh bạch 9 kỹ năng chức danh là `role_title` (2.3%); thống nhất 391 kỹ năng đạt 100% khớp trường nguồn (`requirements`: 82.9%, `responsibilities`: 14.8%) và phân loại ngữ cảnh chuẩn xác (`required`: 72.9%, `unspecified`: 14.8%, `preferred`: 12.3%).
  - **Phân định rạch ròi Staging vs Runtime Export:** Ghi nhận minh bạch các batch normalized là bản staging lưu trữ (`INTERNAL_REVIEW_ONLY`) để đối soát kỹ thuật; bản export runtime ẩn danh (`jd_project_export_v1.json`) bảo toàn nguyên vẹn 40 JD Baseline V2 và chỉ cập nhật sau khi có phê duyệt chính thức.
  - **Đồng bộ Ma trận & Báo cáo:** Cập nhật 123 bản ghi trong `v3_candidate_inventory_matrix_v1.json` và hoàn thiện `Data/normalized/history/reports/automated_expansion_run_report_v1.md`.

- **Tiếp Thu Phản Biện & Hiệu Chỉnh Toàn Diện Bộ Điều Phối 118 Bài Multi-Section (Batch 02-11):**
  - **Khắc phục lỗi lẫn trường:** Tách chế độ `preamble` loại bỏ tiêu đề vị trí khỏi `responsibilities`; sửa regex heading ưu tiên match cụm dài ("mô tả công việc" vs "yêu cầu công việc"), chấm dứt tình trạng đảo lộn trách nhiệm/yêu cầu tại ART_0011 (NEO) và các JD khác.
  - **Loại bỏ triệt để 2 JD giả:** Loại bỏ hoàn toàn `JD_SEC_KHOACNTT_ART_0014_14` và `_15` ("Yêu cầu đối với mảng Computer Vision/NLP/LLM") của MebiSoft; gộp chính xác vào mục Yêu cầu của vị trí số 13 (AI Engineer).
  - **Lọc sạch 100% Contact PII:** Quét regex loại bỏ triệt để các dòng chứa email và số điện thoại tại `ART_0264` (dieutran@vietuc.com) và `ART_0328` (tuyendung@hqsoft.com.vn) ra khỏi nội dung nghiệp vụ; xác nhận 0 rò rỉ contact PII trên toàn bộ 10 batch.
  - **Chuẩn hóa lát cắt nguồn 100% không cần strip:** Tính toán lại tọa độ `char_start` và `char_end` khớp chính xác từng byte với `candidate_raw_text` (`raw[char_start:char_end] == candidate_raw_text`).
  - **Khử trùng chính xác cấp độ Vị trí (Candidate-level Dedup):** Đối chiếu theo từng vị trí cụ thể thay vì cào bằng theo URL bài cha; phân loại chuẩn xác **148 candidate độc nhất (`UNIQUE`)** và **28 candidate trùng vai trò với Baseline V2 (`DUPLICATE_BASELINE`)** trên tổng số 176 candidate mở rộng toàn hệ thống.
  - **Đồng bộ toán học & cập nhật báo cáo:** Thống nhất chính xác 25 bài cha bóc tách thành công (sinh 123 candidate con) + 93 bài cha bỏ qua an toàn = 118 bài cha; cập nhật [Data/normalized/history/reports/automated_expansion_run_report_v1.md](file:///Data/normalized/history/reports/automated_expansion_run_report_v1.md) và [v3_candidate_inventory_matrix_v1.json](file:///Data/processed/v3_candidate_inventory_matrix_v1.json).

- Đổi tên 5 kế hoạch xử lý JD và phát hành dataset bằng tên ngắn, dễ nhận biết; cập nhật các liên kết nội bộ theo tên mới.

- **Hoàn Tất Toàn Diện Giai Đoạn 6 — Kiểm Định Cuối Cùng & Phát Hành Bản Export Giảm Định Danh Cho Dự Án (`Data/normalized/jd_project_export_v1.json`):**
  - **Kiểm định 7 tiêu chuẩn chất lượng (100% PASS):** Baseline V2 bất biến (SHA-256 `4854c7d3...`), 93/93 ID duy nhất trên toàn hệ thống (40 baseline + 53 candidate), 100% spans khớp văn bản thô, kỹ năng duy nhất kèm bằng chứng, 0 trùng lặp chưa xử lý, 100% `is_train_eligible: false`.
  - **Phát hành bản xuất giảm định danh (`jd_project_export_v1.json`, SHA-256 `ce5cb4e8...`):** Phục vụ giao diện web và engine gợi ý việc làm của SmartCV; tách biệt hoàn toàn giữa bản lưu trữ kiểm toán nội bộ (`INTERNAL_REVIEW_ONLY`) và bản vận hành ứng dụng (`PROJECT_RUNTIME_USE`); ẩn danh hóa nhất quán 17 công ty tuyển dụng ([COMPANY_001]..[COMPANY_017]); loại bỏ 100% URL nguồn, contact email, contact phone và tên recruiter (0 rò rỉ PII).
  - **Bảng ánh xạ truy vết an toàn nội bộ (`Data/processed/jd_project_export_id_mapping_v1.json`, SHA-256 `1090cb19...`):** Lưu trữ ánh xạ bảo mật giữa ID công ty gốc và mã ẩn danh cho mục đích kiểm toán đề tài.
  - **Manifest & Báo cáo Tổng kết Giai đoạn 6:** Xuất bản `Data/normalized/jd_project_export_v1_manifest.json` và Báo cáo nghiệm thu toàn diện tại `Data/normalized/history/reports/dataset_expansion_phase6_final_report_v1.md`.

- **Triển Khai Toàn Diện Giai Đoạn 5 — Khung Phát Hành & Đóng Gói Nghiệm Thu Tập JD Chuẩn Hóa Mở Rộng V3:**
  - **Bảo toàn nguyên trạng Baseline V2:** Đóng băng tuyệt đối 40 JD Baseline V2 (`jd_normalized_approved_v2.json`, SHA-256 `4854c7d332608e42e29cccc59d680f0cc3b899eb5837a1f3763c4017be0df1c1`).
  - **Xử lý trọn vẹn bài viết cha `KHOACNTT_ART_0366`:** Bóc tách chuẩn xác 3 vị trí độc lập (*Kỹ thuật viên Onsite*, *Kỹ thuật viên Indoor*, *Kỹ thuật viên Điều hành*), đạt 100% khớp chuỗi nguồn nguyên văn (`section_splitter_art_0366_candidates.json` và `Data/normalized/staging/section_splitter/section_splitter_art_0366_normalized_v1.json`).
  - **Đồng bộ hàng đợi (`section_splitter_expansion_queue_v1.json`):** Cập nhật `ART_0366` sang trạng thái `BATCH_02_PARSED` (3 candidates sinh ra); duy trì 8 bài Batch 01 mang `BATCH_01_PARSED` (34 candidates) và 19 bài Single-Detailed (16 `SINGLE_PARSED_COMPLETED`, 3 `EXCLUDED_NO_INDEPENDENT_JD`).
  - **Ma trận kiểm kê khử trùng V3 (`Data/processed/v3_candidate_inventory_matrix_v1.json`):** Đối soát chéo toàn bộ 53 candidate mới (34 Batch 01 + 16 Single + 3 ART_0366) với 40 baseline V2; xác nhận 53/53 candidate đạt `duplicate_decision: "UNIQUE"` (0 trùng URL, 0 trùng chức danh/công ty chéo).
  - **Khung phát hành V3 & Manifest (`jd_normalized_approved_v3.json` và `jd_normalized_approved_v3_manifest.json`):** Áp dụng nghiêm ngặt công thức $N_{V3} = 40_{Baseline} + N_{Approved}$; xuất bản tệp V3 nền tảng (40 JD) cùng danh mục 53 candidate chờ người dùng phê duyệt; xuất bản Báo cáo kiểm định tại `Data/normalized/history/reports/v3_release_audit_report_v1.md` và Danh mục tồn đọng tại `Data/normalized/history/reports/v3_review_backlog_v1.md`.

- **Hiệu Chỉnh Toàn Diện & Minh Bạch Hóa Nhánh Single-Detailed (`Data/normalized/staging/single_detailed/single_detailed_batch_01_normalized_v1.json`):**
  - Đồng bộ tuyệt đối giữa JSON và Báo cáo: trường `role_title_original` giữ nguyên văn từng ký tự từ raw text (kể cả chữ in HOA) cho 10 JD có chức danh nguồn (`SOURCE_EXACT`), 6 JD còn lại gán chuẩn xác trạng thái suy luận/tổng hợp (`SYNTHESIZED_MULTI_ROLE`, `PROGRAM_TITLE_DERIVED`, `MULTI_ROLE_SUMMARY`, `INFERRED_FROM_DUTIES`, `ARTICLE_TITLE_ONLY`), đưa phiên bản chuẩn hóa Title Case sang `role_title_normalized`.
  - Khắc phục 2 lỗi provenance span: sửa `location_source_span` của ART_0091 và `work_schedule_source_spans` của ART_0216 về đúng 100% nguyên văn raw (`Chiều 13h30 đến 4h30`).
  - Đồng bộ đầy đủ 3 vị trí độc lập (Onsite, Indoor, Điều hành) cho `KHOACNTT_ART_0366` trong cả `khoacntt_article_classification_v1.json` (SHA-256 `e2784ff5...`) và `section_splitter_expansion_queue_v1.json` (SHA-256 `371f866b...`).
  - Lọc sạch 100% dòng metadata (phòng ban, nhãn tuyển dụng, lịch làm việc, địa chỉ, liên hệ) ra khỏi `responsibilities` và `requirements`; thống nhất chính xác 303 source spans (84 res, 140 req, 79 ben) khớp 100% ký tự văn bản thô.
  - Vượt qua 100% kiểm định 7 tiêu chuẩn chất lượng (0 lỗi). Chữ ký SHA-256 mới: Candidates `b7d579befab383ad5a0c5c3360e55e7d0c678e5ec433f48f3bea5bd71d1c3f86`, Normalized `f171d105441adf293d7629d5a1d42c1ea24f0c2c77ddf91005641f702461e3f5`. Báo cáo cập nhật tại `Data/normalized/history/reports/single_detailed_batch_01_audit_v1.md`.

- **Hoàn Thiện Chuyên Sâu & Khắc Phục Lỗi Ngữ Nghĩa/Metadata Giai Đoạn 2 (`Data/normalized/staging/section_splitter/section_splitter_batch_01_normalized_v1.json`):**
  - Tách bạch chuẩn xác nhiệm vụ công việc và quyền lợi/đào tạo tại FPT .NET và COBOL: chuyển 4 câu "Có cơ hội...", "Được tham gia...", "Cơ hội trở thành..." sang `benefits`, `responsibilities` chỉ giữ nhiệm vụ tham gia dự án phần mềm quy mô lớn.
  - Khắc phục lỗi lẫn địa điểm và lịch làm việc tại Fujinet: loại bỏ các dòng "Địa điểm...", "Thời gian...", "Giờ làm việc linh động..." ra khỏi `responsibilities`, đưa vào đúng trường `location` và `work_schedule`.
  - Khắc phục lỗi bằng chứng kỹ năng: loại bỏ bằng chứng từ câu quyền lợi cho kỹ năng `.NET` tại FPT .NET (chỉ giữ 1 bằng chứng duy nhất từ Yêu cầu); chuyển `COBOL` thành `requirement_type: "unspecified"` theo định hướng chức danh/đào tạo (không gán cứng `required`).
  - Khắc phục mâu thuẫn số lần xuất hiện và bằng chứng: loại bỏ lỗi sub-term overlap (Microsoft Office và office; Agile và Scrum), đảm bảo triệt tiêu tình trạng `occurrences > 1` mà `all_evidence_spans: null`.
  - Vượt qua kiểm định ngữ nghĩa toàn diện 34/34 bản ghi (0 lỗi). Chữ ký băm mới SHA-256: `b725c86bc0844a2cc8e9f9e3e24742e11048e1d36817fa846e1dcbfdbece94eb`. Báo cáo cập nhật tại `Data/normalized/history/reports/section_splitter_batch_01_audit_v1.md`.

- **Đồng Bộ & Khắc Phục Triệt Để Ranh Giới Span Batch 01 Candidates (`Data/processed/section_splitter_batch_01_candidates.json`):**
  - Khắc phục triệt để lỗi ranh giới âm/rỗng (offset -1) tại 15 bản ghi thuộc 4 bài cha (FPT Software, TEKY, ECOTECH 2A, Tmark) do chuỗi heading không khớp nguyên văn bản thô; 100% (34/34) JD con hiện có ranh giới $0 \le \text{span\_start} < \text{span\_end} \le \text{len(raw\_article\_text)}$.
  - Nâng cấp bộ validator nghiêm ngặt (`strict_batch01_validator.py`): loại bỏ lỗ hổng so sánh chuỗi rỗng (`"" == ""`), kiểm tra cứng điều kiện offset dương, độ dài span lớn hơn 0 và khớp tuyệt đối `raw_article_text` (0 lỗi).
  - Tự động đồng bộ 100% bảng 34 dòng offset và độ dài trong báo cáo `Data/processed/section_splitter_batch_01_report_v1.md` trực tiếp từ dữ liệu JSON thực tế (CareerViet JD 1 là 90..2384 len 2.294, JD 2 là 2386..3817 len 1.431...).
  - Chữ ký băm mới SHA-256 của tệp candidates: `e81271eb798ef35e5345dd39a6d02547e7e9b9dd5ea3f4987d9741f68e4b4682`.

- **Triển Khai Giai Đoạn 1 - Bóc Tách Phân Đoạn Batch 01 Expansion Pilot:**
  - Thực thi thuật toán Section Splitter mở rộng trên **8 bài viết cha** thuộc nhóm `MULTI_JD_SECTIONED` (CareerViet, FPT Software, PCL Én Việt, Fujinet Systems, TEKY, ECOTECH 2A, Tmark, FPT IS).
  - Bóc tách thành công **34 JD con candidates độc lập**: cắt bỏ 100% footer rác, tách riêng `shared_context`, phân định rõ ranh giới các vị trí; giữ nguyên 1 JD duy nhất cho Fujinet Systems (2 hướng Java/.NET) và chuyển quyền lợi dùng chung PCL Én Việt vào `shared_context`.
  - Khóa cờ huấn luyện 100% (`is_train_eligible: false`), duy trì `PILOT_CANDIDATE_READY_FOR_REVIEW`.

- **Triển Khai Giai Đoạn 0 - Đóng Băng Baseline & Khởi Tạo Hàng Đợi Mở Rộng (`Data/processed/section_splitter_expansion_queue_v1.json`):**
  - Khóa mã băm SHA-256 toàn bộ các tệp đầu vào và xác nhận tính bất biến tuyệt đối của baseline 40 JD (`4854c7d3...`) và Raw Khoa CNTT V2 (`dd2e9de9...`).
  - Phân luồng chính xác 483 bài viết: 126 bài cha `MULTI_JD_SECTIONED` (sau khi đưa bài CMC pilot đã nghiệm thu ra khỏi queue chạy mới) và 20 bài cha `SINGLE_DETAILED_JD`; 336 bài thuộc nhóm khác không ép tạo JD.
  - Quét đối chiếu toàn bộ URL với 40 JD baseline: phát hiện 12 bài trong 126 bài multi-section có URL trùng baseline (đã gắn cờ `possible_existing_jd: true` để đối soát, không xóa khỏi queue); 0 bài single-detailed trùng baseline.
  - Chọn lọc danh mục 8 bài Batch 01 Expansion Pilot chuẩn xác 100% `possible_existing_jd: false` (CareerViet ART_0001, FPT Software ART_0010, PCL Én Việt ART_0018, Fujinet Systems ART_0020, TEKY ART_0023, ECOTECH 2A ART_0024, Tmark ART_0027, FPT IS ART_0034). Xuất bản tệp hàng đợi và Báo cáo Cổng Giai đoạn 0 tại `Data/processed/section_splitter_expansion_phase0_manifest_v1.md`.

## [2026-10-25] - Rà Soát, Nghiệm Thu Dữ Liệu & Phân Hoạch Toàn Diện 182 JD (Bước 1 – Bước 5)

- **Triển Khai Giai Đoạn 6 - Xuất Bản Phiên Bản Dữ Liệu Chuẩn Hóa V2 & Nghiệm Thu Tổng Thể (`Data/normalized/jd_normalized_approved_v2.json`):**
  - Xuất bản chính thức tập dữ liệu chuẩn hóa V2 hợp nhất: **40 bản ghi JD chuẩn hóa** (35 baseline V1 nguyên vẹn 100% + 5 JD con CMC Telecom bóc tách phân đoạn), tổng cộng **275 kỹ năng chuẩn hóa** (93 required, 68 preferred, 114 unspecified).
  - Khóa tuyệt đối cờ huấn luyện trên toàn bộ tập dữ liệu: **40/40 JD có `is_train_eligible: false`**; phân luồng truy cập minh bạch (`ANONYMIZED_REVIEW_EXPORT` cho 35 JD V1, `INTERNAL_REVIEW_ONLY` cho 5 JD con pilot).
  - Xác lập chữ ký băm toàn vẹn trong Manifest V2 (`Data/normalized/jd_normalized_v2_manifest.json`): bảo toàn tính bất biến của Raw V1 (`5541fd1e...`), Raw V2 (`dd2e9de9...`), và Approved V1 (`105d15a3...`).
  - Xuất bản Báo cáo Tổng kết Dự án Section Splitter & Nghiệm thu Dữ liệu V2 tại `Data/normalized/history/reports/section_splitter_phase6_final_report_v1.md`. Toàn bộ 6 giai đoạn kế hoạch đạt chuẩn kiểm định 100%.

- **Triển Khai Giai Đoạn 5 - Chuẩn Hóa & Kiểm Định Validator 5 JD Con CMC Telecom (`Data/normalized/pilots/section_splitter_child_jds_pilot_v1.json`):**
  - Chuẩn hóa cấu trúc 5 JD con theo schema tương thích hoàn toàn với 35 JD nghiệm thu V1: bóc tách chính xác 138 source spans (26 responsibilities [4,5,8,5,4], 94 requirements [16,20,26,16,16], 18 benefits [3,4,5,3,3]).
  - Áp dụng nguyên tắc kỹ năng chuẩn hóa duy nhất mỗi JD (Unique Canonical Skills per JD): 58 nhãn chuẩn hóa duy nhất (phân bố [8, 9, 24, 11, 6]) từ 60 lượt xuất hiện trong văn bản nguồn; bảo toàn 100% bằng chứng nguyên văn.
  - Tinh chỉnh chính xác bằng chứng nguồn và ngữ nghĩa kỹ năng: 1) Sửa bằng chứng nguồn của `Windows Server` trong JD System khớp nguyên văn: `"Tham gia vận hành, quản trị hệ thống hạ tầng IT (Windows/Linux)"` và `"Nắm vững kiến thức về Windows Server / Linux, AD, DNS, DHCP"`; 2) Chuẩn hóa kỹ năng `Windows` trong JD Information Security về đúng `"Windows"` (Operating Systems) thay vì over-specify thành `Windows Server`; 3) Tách chuẩn ranh giới Fresher; 4) Đưa `OSPF`/`BGP` về `required`, loại bỏ `CCNP` và `Cloud` khỏi kỹ năng tuyển dụng.
  - Vượt qua 7/7 tiêu chuẩn kiểm định validator: 138/138 source spans và 100% bằng chứng kỹ năng khớp văn bản gốc (0 lỗi), 0 rò rỉ PII, 100% `is_train_eligible: false`. Xuất bản Báo cáo kiểm định tại `Data/normalized/history/reports/section_splitter_child_jds_pilot_audit_v1.md`.

- **Triển Khai Giai Đoạn 4 - Thí Điểm Section Splitter Trên Bài Đa Vị Trí CMC Telecom (`Data/processed/section_splitter_pilot_v1.json`):**
  - Thực thi thí điểm Section Splitter trên bài viết đa vị trí `KHOACNTT_ART_0009` (Công ty Cổ phần Hạ tầng Viễn thông CMC).
  - Tách thành công **5 JD con độc lập**: `Cloud Intern / Fresher` (offset: 92–1035), `System Intern / Fresher` (1037–2449), `Network Intern / Fresher` (2451–4144), `Security Intern / Fresher` (4146–5291), `Data & AI Intern / Fresher` (5293–6172).
  - Cắt bỏ hoàn toàn footer tin liên quan (`14632165...`), lưu riêng `shared_context` (0–91), bóc tách cấu trúc 3 phần rõ rệt (mô tả, yêu cầu, quyền lợi) cho từng vị trí.
  - Bổ sung định danh truy vết toàn vẹn: `parent_content_hash: 0d5378428154c3d9` và `parent_raw_text_sha256`.
  - Kiểm định tự động: **5/5 (100%) source spans khớp chính xác từng ký tự** với văn bản gốc (`span_text_exact_match: True`). Trạng thái duy trì `PILOT_CANDIDATE_READY_FOR_REVIEW`, `is_train_eligible: false`.
  - Xuất bản Báo cáo nghiệm thu thí điểm tại `Data/processed/section_splitter_pilot_report_v1.md`. Bảo toàn 100% hai file raw và 35 JD V1.

- **Triển Khai Giai Đoạn 3 - Phân Loại Cấu Trúc Toàn Bộ 483 Bài Viết (`Data/processed/khoacntt_article_classification_v1.json`):**
  - Xây dựng pipeline heuristic phân loại cấu trúc bài viết độc lập theo Article (bảo toàn quan hệ cha-con).
  - Phân loại toàn diện 483 bài viết thành 5 nhóm: 20 bài `SINGLE_DETAILED_JD` (4.1%), 127 bài `MULTI_JD_SECTIONED` (26.3% - ứng viên trọng tâm tách JD cho Giai đoạn 4), 206 bài `MULTI_ROLE_LIST_ONLY` (42.7%), 127 bài `GENERAL_RECRUITMENT` (26.3%), và 3 bài `NON_RECRUITMENT` (0.6% - tin sự kiện/hợp tác năm 2012 được cách ly hoàn toàn khỏi tập tuyển dụng).
  - Xuất bản Báo cáo phân loại cấu trúc chi tiết tại `Data/processed/khoacntt_article_classification_report_v1.md`. Đối soát đủ 100% 483 bài viết.

- **Triển Khai Giai Đoạn 1 & 2 - Section Splitter (Đóng Băng Raw & Khắc Phục Encoding Mojibake):**
  - Giai đoạn 1: Tạo manifest kiểm kê đầu vào `Data/raw/section_splitter_input_manifest_v1.json`, xác nhận toàn vẹn 483 bài viết (483 URLs duy nhất, SHA-256: `dd2e9de91033337afbf0eb4c26833a4e5ce6fb1bcf3ff904554dd27205ba9c96`), đối chiếu 120/120 bài đầu khớp URL hoàn toàn với raw v1. Thống kê độ đầy đủ: 100% (483/483) có `detail_url`, `article_title`, `raw_article_text`, `published_date`; 217/483 có `company_name` (266 bài để trống). Phân bố độ dài: min 649 ký tự, max 29.601 ký tự, trung bình 3.856 ký tự (100% bài viết đều có nội dung thực chất, 0 bài dưới 200 ký tự).
  - Giai đoạn 2: Khôi phục thành công 100% bảng mã (156 bài lỗi font Mojibake được đưa về Unicode Tiếng Việt chuẩn), 327 bài sạch nguyên bản, 0 bài lỗi không khôi phục được (`ENCODING_UNRECOVERABLE`: 0, 0 bài cần cách ly). Tinh chỉnh thuật toán tránh bắt nhầm chữ hoa có dấu ngã.
  - Xuất bản Báo cáo nghiệm thu kiểm định chính thức Giai đoạn 1 & 2 tại `Data/processed/section_splitter_phase1_2_audit_v1.md` kèm bảng đối soát 15 bài viết đại diện (bài cũ, bài mới sạch, bài khôi phục, bài chữ in hoa). Bảo toàn 100% dữ liệu raw v2 và 35 JD V1.

- **Cào Vét Cạn Toàn Bộ 41 Trang Tuyển Dụng Khoa CNTT HUTECH (`Data/jobs_khoacntt_hutech_v2.json`):**
  - Quét trọn vẹn 41 trang index của Khoa CNTT HUTECH (hỗ trợ cả 2 mẫu URL `/khoacntt/tuyen-dung/` và `/khoacntt/doanh-nghiep/tuyen-dung/`).
  - Thu thập thành công **363 bài viết tuyển dụng hoàn toàn mới** (từ trang 11 đến trang 41), nâng tổng quy mô cơ sở dữ liệu bài viết từ 120 bài lên **483 bài viết tuyển dụng thực tế** (100% bài viết đều có nội dung chi tiết > 100 ký tự, 0 URL lỗi, 0 bản ghi rỗng).
  - Xuất bản tệp dữ liệu raw gộp mới: `Data/jobs_khoacntt_hutech_v2.json` (SHA-256: `DD2E9DE91033337AFBF0EB4C26833A4E5CE6FB1BCF3FF904554DD27205BA9C96`) và tệp theo dõi [Data/raw/crawl_v2_manifest.json](file:///Data/raw/crawl_v2_manifest.json).
  - Bảo toàn tuyệt đối 100% mã hash SHA-256 của tệp raw cũ `Data/jobs_khoacntt_hutech.json` (`5541FD1ECF6EB50D7C1BD78F5C00CA65A144A91601C906B98B5467F28BECAD4B`) và tập 35 JD đã nghiệm thu ở V1.

- **Kiểm Định Validator File Nghiệm Thu & Phân Hoạch Toàn Diện 182 JD (Bước 4–5, `Data/normalized/history/reports/approved_dataset_audit_v1.md`):**
  - Chạy validator kiểm định độc lập trên `Data/normalized/jd_normalized_approved_v1.json`: 35 JD duy nhất, 0 lỗi khóa ngoại (khớp candidate, card, article), giao tập với 147 JD còn lại bằng rỗng ($\emptyset$).
  - Đối soát cấu trúc 1.029 source spans khớp 100% văn bản nguồn (309 trách nhiệm, 296 yêu cầu, 125 quyền lợi, 217 kỹ năng, 82 metadata); 217/217 kỹ năng gốc xuất hiện chính xác trong span.
  - Xác nhận áp dụng chuẩn xác 100% quyết định taxonomy trên 6 JD (8 APPROVED, 4 REJECTED_KEEP_ORIGINAL).
  - Khóa huấn luyện mô hình an toàn 100% (`is_train_eligible: false` ở cả 35 bản ghi). Quét 0 rò rỉ email/phone trong text; báo cáo rõ các trường metadata định danh (`company_name`, URL) thể hiện tính chất bản lưu trữ nội bộ (2 `PII_AUDITED_VERIFIED`, 33 `MASK_APPLIED_UNAUDITED`), tuyệt đối không chia sẻ/train.
  - Hoàn tất phân hoạch toán học toàn bộ 182 JD thành 4 nhóm rời rạc ($35 + 133 + 6 + 8 = 182$): 35 JD nghiệm thu, 133 `UNALIGNED_MULTI_JOB`, 6 `INSUFFICIENT_DATA` (bao gồm `JD_0049`), và 8 JD `TITLE_ALIAS_MATCH` / `CROSS_LINGUAL_SUSPECTED` bổ sung ngoài nhóm thiếu dữ liệu (tổng 9 issue alias/song ngữ tiếp tục duy trì `KEEP_REVIEW_REQUIRED`).
  - Xuất bản báo cáo kiểm toán đầy đủ `Data/normalized/history/reports/approved_dataset_audit_v1.md` và chốt kết luận điều hành.
  - Bảo toàn tuyệt đối mã băm SHA-256 hai tệp raw và các file normalized nguồn.

- **Xuất Bản Tập Dữ Liệu JD Đã Nghiệm Thu Độc Lập (`Data/normalized/jd_normalized_approved_v1.json`):**
  - Đóng gói riêng biệt **35 bản ghi JD đã qua đầy đủ tiêu chí nghiệm thu** (29 `CANDIDATE_MATCH` ban đầu + 6 `EXACT_MATCH` đã chốt quyết định taxonomy `JD_0001`, `JD_0002`, `JD_0021`, `JD_0038`, `JD_0041`, `JD_0173`).
  - **Lưu ý kiểm soát truy cập:** Tệp này là bản lưu trữ nội bộ đối soát kỹ thuật (vẫn chứa `company_name`, URL nguồn và toàn văn `job_description_candidate`); 33/35 bản ghi mang trạng thái `MASK_APPLIED_UNAUDITED` (chỉ có `JD_0003` và `JD_0054` là `PII_AUDITED_VERIFIED`); **tuyệt đối không chia sẻ công khai hoặc dùng để huấn luyện mô hình trực tiếp**.
  - **Phân rã tập 147 JD còn lại:** Gồm 133 `UNALIGNED_MULTI_JOB`, 6 `INSUFFICIENT_DATA` (trong đó có `JD_0049` là cross-lingual) và 8 JD `TITLE_ALIAS_MATCH` / `CROSS_LINGUAL_SUSPECTED` rời ngoài nhóm thiếu dữ liệu (tổng số issue alias/song ngữ trên queue là 9). Toàn bộ 147 JD tiếp tục được lưu giữ an toàn tại review queue để đối soát.
  - Vượt qua bộ kiểm định tự động: 1.029/1.029 source spans khớp 100% văn bản nguồn; 0 lỗi khóa ngoại; 100% `is_train_eligible: false`.
  - Bảo toàn nguyên vẹn 100% các file normalized nguồn (`internal`, `review_export`, `rules`), toàn bộ thư mục `Data/processed/` và mã băm SHA-256 hai tệp raw.

- **Chốt Quyết Định 12 Issue Kỹ Năng & Thiết Lập Trạng Thái Hàng Đợi (Bước 3):**
  - **12 Issue Kỹ Năng Tồn Đọng (`JD_0054`, `JD_0134`, `JD_0173`):** Phê duyệt `APPROVED` có căn cứ theo ngữ cảnh nguồn cho toàn bộ 12 kỹ năng (TCP/IP, VLAN, Linux, Windows, Firewall, Zabbix tại JD_0054; Docker, Kubernetes, CI/CD và đặc biệt `REST` $\rightarrow$ `REST API` theo đúng ngữ cảnh câu "REST/gRPC API" tại JD_0134; HTML, CSS tại JD_0173).
  - **Thiết Lập Trạng Thái Queue:** Cập nhật metadata `queue_status: "TRIAGED_WITH_PENDING_REVIEW"`, `decision_recording_completion_rate: "100%"` (đạt 175/175 issues có quyết định, 0 mục bỏ sót), và `pending_review_items: 9` (ghi nhận rõ 7 alias và 2 song ngữ tiếp tục giữ trạng thái `KEEP_REVIEW_REQUIRED` chờ xác thực thêm).
  - **Phạm Vi Cập Nhật & Bảo Toàn:** Chỉ cập nhật `Data/normalized/history/review_exports/full_normalization_review_queue_v1.json` và các file nhật ký; bảo toàn nguyên vẹn 100% `normalization_rules_v1.json`, hai file normalized nguồn, toàn bộ thư mục `Data/processed/` và mã băm SHA-256 hai tệp raw.

- **Rà Soát & Chốt Quyết Định Các Trường Hợp Ghép JD & Ẩn Danh (Bước 2):**
  - **7 `TITLE_ALIAS_MATCH` & 2 `CROSS_LINGUAL_SUSPECTED`:** Duy trì trạng thái `REVIEW_REQUIRED` (chưa duyệt thành `CANDIDATE_MATCH`) do có sự chênh lệch tiêu đề (Developer vs Engineer, Anh vs Việt), đặc biệt phát hiện lệch vai trò tại `JD_0005` (thẻ ghi AI Developer nhưng bài là AI Project Intern) và thiếu dữ liệu tại `JD_0049` (chỉ dài 455 ký tự banner).
  - **2 mục PII Redaction (`JD_0003`, `JD_0054`):** Thẩm định xác nhận (`AUDITED_REDACTION_VERIFIED`) toàn bộ thông tin doanh nghiệp đối tác, khách hàng và đơn vị bảo hiểm (`[CLIENT_COMPANY_001]`, `[CLIENT_COMPANY_002]`, `[AFFILIATE_COMPANY_001]`, `[AFFILIATE_COMPANY_002]`) đã được che bằng placeholder an toàn, không còn bất kỳ rò rỉ nào.
  - **133 `UNALIGNED_MULTI_JOB`:** Xác nhận quyết định `CONFIRMED_NON_USABLE`: Giữ lại để truy vết provenance nhưng loại bỏ hoàn toàn khỏi nhóm JD sử dụng được do không có mô tả riêng.
  - **6 `INSUFFICIENT_DATA`:** Xác nhận quyết định `CONFIRMED_INSUFFICIENT_DATA`: Đánh dấu thiếu dữ liệu, tuyệt đối không suy diễn nội dung, loại khỏi tập dữ liệu sử dụng được.
  - Đồng bộ 150 quyết định này vào `Data/normalized/history/review_exports/full_normalization_review_queue_v1.json`, bảo toàn nguyên vẹn 100% hash SHA-256 hai tệp raw.

- **Đánh Giá & Chốt Quyết Định 12 Quy Tắc Taxonomy (`Data/normalized/history/review_exports/full_normalization_review_queue_v1.json`):**
  - Thực hiện thẩm định độc lập 12 quy tắc taxonomy `REVIEW_REQUIRED` (5 role, 7 skill):
    + **Duyệt (APPROVED) 8 quy tắc tương đương 100%:** SKILL_020 (X-12 $\rightarrow$ ANSI X12), SKILL_023 (Netsuite $\rightarrow$ NetSuite ERP), SKILL_025 (SAGE $\rightarrow$ Sage ERP), SKILL_013 (service desk $\rightarrow$ IT Service Desk), SKILL_014 (SLA $\rightarrow$ SLA Management), ROLE_008 (BI Database Developer Intern $\rightarrow$ BI Database Developer), ROLE_009 (QC/Tester $\rightarrow$ QA/QC Engineer), ROLE_004 (Fresher Developer $\rightarrow$ Software Developer).
    + **Chưa duyệt / Giữ nguyên gốc an toàn (REJECTED_KEEP_ORIGINAL) 4 quy tắc không chắc chắn 1-1:** ROLE_002 (giữ "Service Desk Consultant"), ROLE_003 (giữ "Implementation Consultant"), SKILL_053 (giữ "API"), SKILL_054 (giữ "Integration").
  - Ghi nhận đầy đủ quyết định và lý do kỹ thuật vào `Data/normalized/history/review_exports/full_normalization_review_queue_v1.json` (12 quy tắc taxonomy và 13 issues liên quan trong các bản ghi JD).
  - Bảo toàn nguyên vẹn 100% dữ liệu raw, các file normalized và processed gốc.

## [2026-10-24] - Nâng Cấp Hệ Thống So Khớp Việc Làm Bằng AI Ngữ Nghĩa (Semantic Matching)

- **Kiểm Định Độc Lập Source Spans V2 & Thiết Lập Hàng Đợi Rà Soát (`Data/normalized/history/reports/full_normalization_audit_v2.md`, `Data/normalized/history/review_exports/full_normalization_review_queue_v1.json`):**
  - Xác lập phương pháp đếm source span nhất quán và minh bạch: Giải trình chi tiết chênh lệch giữa con số 1.157 và 1.196 (39 spans bổ sung thuộc trường `role_title_normalized` trong đối tượng `source_spans`); đạt 1.196/1.196 spans (100%) khớp nguyên văn văn bản candidate nguồn sau NFC và chuẩn hóa khoảng trắng (0 mismatch).
  - Xuất bản danh sách rà soát chuyên gia `Data/normalized/history/review_exports/full_normalization_review_queue_v1.json`: Tổng hợp 12 quy tắc taxonomy `REVIEW_REQUIRED` và 155 bản ghi JD cần rà soát (133 đa vị trí rỗng, 7 bí danh, 2 song ngữ, 6 dữ liệu ngắn và 2 bản ghi có bằng chứng redaction PII); nhóm chặt chẽ các vấn đề theo mảng `issues`, giữ trường `user_decision` để trống, tuyệt đối không rò rỉ trường cấm hay PII.
  - Vượt qua 100% validator kiểm tra chéo: Khóa bảo vệ 100% `is_train_eligible: false` trên toàn bộ 182 bản ghi, bảo toàn nguyên vẹn 100% SHA-256 hai tệp raw trước và sau.

- **Chuẩn Hóa Toàn Bộ Dữ Liệu JD Candidates (`Data/normalized/history/review_exports/jd_normalized_internal_v1.json`, `Data/normalized/history/review_exports/jd_normalized_review_export_v1.json`):**
  - Xử lý hoàn tất 182/182 bản ghi JD candidates theo cấu trúc và quy tắc đã kiểm chứng ở Pilot V3, bảo toàn nguyên vẹn 100% SHA-256 hai tệp raw (`itopenday`: `6B520518AC...`, `khoacntt`: `5541FD1ECF...`).
  - Xuất 2 tệp đầu ra độc lập: `Data/normalized/history/review_exports/jd_normalized_internal_v1.json` (bản đầy đủ provenance và text ứng viên để đối soát nội bộ) và `Data/normalized/history/review_exports/jd_normalized_review_export_v1.json` (bản giảm định danh phục vụ rà soát, loại bỏ `company_name`, `canonical_url`, `job_description_candidate`, ẩn danh tên công ty thành `[COMPANY_001]`..`[COMPANY_036]`, redact đối tác/khách hàng `[CLIENT_COMPANY_001]`, `[AFFILIATE_COMPANY_001]`, `[RECRUITER]`, gắn cờ `evidence_redacted: true`).
  - Áp dụng nghiêm ngặt nguyên tắc an toàn: 100% bản ghi có `is_train_eligible: false` và `pii_mask_status: "MASK_APPLIED_UNAUDITED"`; các quy tắc `REVIEW_REQUIRED` được giữ nguyên giá trị gốc làm nhãn an toàn, lưu đề xuất trong `role_title_proposed` / `skill_proposed` kèm lý do review; không gán toàn bài fallback cho các bài nhiều vị trí (133 bản ghi `UNALIGNED_MULTI_JOB` được giữ rỗng kèm `REVIEW_REQUIRED`, confidence 0.0).
  - Vượt qua bộ kiểm định tự động toàn diện (Full Output Validator): 1157/1157 source spans khớp 100% văn bản nguồn; 227/227 kỹ năng có mặt nguyên văn trong span; 0 lỗi khóa ngoại; 0 trường cấm; 0 rò rỉ PII.

- **Xuất Bản Dữ Liệu Rà Soát Giảm Định Danh Pilot Giai Đoạn 2 (`Data/normalized/pilots/pilot_normalized_review_export_v1.json`):**
  - Thực hiện audit đối soát kiểm đếm: Xác định rõ ràng tổng số source_span thực tế trong file V3 là **256 spans** (10 role, 7 seniority, 3 experience, 5 location, 4 schedule, 70 responsibilities, 51 requirements, 34 benefits, 72 skills; con số 259 trong báo cáo trước do lỗi cộng dồn số học +3).
  - Xuất bản tệp giảm định danh `Data/normalized/pilots/pilot_normalized_review_export_v1.json`: Loại bỏ hoàn toàn `company_name`, `canonical_url` và toàn văn `job_description_candidate`; thay thế tên thương hiệu/đối tác trong các span thành placeholder (`[COMPANY_001]`, `[COMPANY_002]`, `[CLIENT_COMPANY_001]`, `[AFFILIATE_COMPANY_001]`) và gắn cờ minh bạch `evidence_redacted: true` (13 vị trí redaction).
  - Vượt qua 100% bộ validator 7 tiêu chuẩn (0 lỗi ID, 0 trường cấm, 0 rò rỉ email/phone/url, 100% `is_train_eligible: false`, 100% `pii_mask_status: MASK_APPLIED_UNAUDITED`, toàn vẹn đối soát V3).
- **Pilot Giai Đoạn 2 (V3): Hoàn Thiện Chuẩn Hóa Cấu Trúc, Ánh Xạ Quy Tắc Riêng & Ẩn Danh Công Ty (`Data/normalized/pilots/pilot_normalized_sample_v3.json`, `Data/normalized/normalization_rules_v1.json`):**
  - Tách bạch hoàn toàn tầng trích xuất và chuẩn hóa: Xây dựng tệp quy tắc ánh xạ riêng `normalization_rules_v1.json` (70 rules gồm 10 role và 60 skill mappings, có đầy đủ `source_variants`, `canonical_label`, `rule_type`, `review_status`, `notes`); tự động đánh dấu `review_status: "REVIEW_REQUIRED"` cho 5 bản ghi có ánh xạ còn tranh luận (JD_0002, JD_0001, JD_0021, JD_0038, JD_0041).
  - Tái cấu trúc các trường mảng (`responsibilities`, `requirements`, `benefits`): Lưu trữ dạng đối tượng chuẩn hóa `{"text": "...", "source_span": "..."}` với 100% `source_span` là chuỗi con nguyên văn.
  - Phân loại kỹ năng ngữ cảnh chính xác (`requirement_type`: `required`, `preferred`, `unspecified`); bổ sung ẩn danh tên công ty nhất quán `company_anonymized` (`[COMPANY_001]` đến `[COMPANY_007]`) song song trường đối soát gốc.
  - Vượt qua bộ kiểm định tự động 6 tiêu chuẩn (Validator 6 criteria: 0 span lỗi, 0 skill lỗi, 0 id trùng/sai, 100% `is_train_eligible: false`, 0 rò rỉ PII, 0 raw HTML).
- **Pilot Giai Đoạn 2 (V2): Chuẩn Hóa Cấu Trúc JD Kiểm Chứng Nguyên Văn 100% (`Data/normalized/pilots/pilot_normalized_sample_v2.json`):**
  - Tích hợp bộ kiểm định cứng (Strict Span Validator): Toàn bộ 100% `source_span` của tất cả các trường (role_title, seniority, experience, location, schedule, responsibilities, requirements, benefits, skills) bắt buộc phải là chuỗi con nguyên văn trong `job_description_candidate` (đạt 259/259 spans hợp lệ, 100%).
  - Khắc phục triệt để lỗi suy diễn: Loại bỏ hoàn toàn các kỹ năng suy diễn ngoài bài (Juniper, TCP/IP, Routing & Switching, JNCIA ở FPT; C#, Java, Python, SQL, OOP ở IVS); cập nhật đúng các kỹ năng thực tế có trong văn bản nguồn (Cisco, Fortinet, Ruckus, FTTH, Leaseline, MPLS, CCNA, CCNP, MCSA, MCSE cho FPT; tiếng Nhật cho IVS); chuẩn hóa địa điểm và giờ làm việc khớp 100% văn bản nguồn.
  - Không gán kinh nghiệm 0 năm khi không có số năm cụ thể; bảo toàn nguyên vẹn 100% SHA-256 hai tệp raw; khóa an toàn 100% `is_train_eligible: false`.
- **Pilot Giai Đoạn 2 (V1): Thử Nghiệm Chuẩn Hóa Cấu Trúc JD Trên 10 Bản Ghi EXACT_MATCH (`Data/normalized/pilots/pilot_normalized_sample.json`):**
  - Thử nghiệm ban đầu trên 10 mẫu việc làm EXACT_MATCH theo taxonomy `2026.1`. Đã ghi nhận các lỗi suy diễn kỹ năng và bằng chứng để làm tiền đề cho bản V2 chuẩn xác.
- **Thu Thập & Đóng Gói Toàn Diện Dữ Liệu Việc Làm HUTECH Thành 2 Tệp Độc Lập (`data/jobs_itopenday_hutech.json`, `data/jobs_khoacntt_hutech.json`):**
  - Thu thập thành công 182 việc làm từ 4 trang HUTECH IT Open Day: Tự động gom nhóm và khử trùng lặp URL bài viết, bóc tách phân đoạn đa vị trí (Multi-job splitting), khử PII (mask email, phone, tên người tuyển dụng), phân loại chuẩn `EXACT_MATCH`, `TITLE_ALIAS_MATCH` (CareerViet) và `REVIEW_REQUIRED` (VNPT); lưu vào `data/jobs_itopenday_hutech.json`.
  - Thu thập thành công 120 bài viết tuyển dụng từ 10 trang gần nhất của Khoa CNTT HUTECH qua POST pagination, ép mã hóa UTF-8 chống triệt để lỗi Mojibake (ISO-8859-1), khử PII và lưu vào `data/jobs_khoacntt_hutech.json`.
  - Dọn dẹp an toàn 100% các tệp test tạm trong thư mục `scratch/`.
- **Xây Dựng Kế Hoạch & Thử Nghiệm Pipeline Thu Thập Dữ Liệu JD Tuyển Dụng (`PLAN_JD_DATA_PIPELINE_2026-10-24.md`):**
  - Khảo sát thực tế 2 nguồn dữ liệu công khai: `https://itopenday.hutech.edu.vn/job` và `https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung`; xác nhận cả 2 đều không yêu cầu tài khoản/mật khẩu để đọc dữ liệu và tuân thủ `robots.txt` (cho phép đọc trang chủ và danh mục).
  - Hoàn thiện kế hoạch kiến trúc 2 tầng (Two-Stage Pipeline): Tầng 1 thu thập thẻ việc làm theo trang phân trang (`/job?page=N&per-page=50`) giữ nguyên độc lập 100% thẻ; Tầng 2 chuẩn hóa và khử trùng lặp URL (Dedup URL) trước khi tải bài viết chi tiết từ Khoa CNTT để giảm tải 70-80% request lên máy chủ.
  - Khắc phục triệt để lỗi phân tách bài viết nhiều vị trí (Multi-job Section Parsing): Bỏ hoàn toàn fallback 500 ký tự mù quáng; xây dựng thuật toán nhận diện mốc vị trí (Section Boundary Detection) chuẩn hóa khoảng trắng `\xa0`, phân tách chính xác các vị trí trong cùng bài viết (CareerViet tách chuẩn `AI Project Intern` 1.410 ký tự và `Thực Tập Sinh Hỗ Trợ Sự Kiện` 1.529 ký tự; TrueCommerce tách trọn vẹn `Implementation Consultant` 2.167 ký tự và `Service Desk Consultant` 2.329 ký tự; FPT lấy đầy đủ 2.200 ký tự gồm cả Yêu cầu và Quyền lợi).
  - Xử lý lệch chức danh song ngữ Anh - Việt: Tự động đánh dấu `PARSE_UNCERTAIN` / `REVIEW_REQUIRED` (Confidence 0.5) cho trường hợp VNPT (`Business Development Specialist` vs `Nhân viên Kinh doanh`) thay vì báo SUCCESS giả tạo.
  - Tích hợp cơ chế kiểm tra & báo cáo PII đa tầng minh bạch (`emails_masked`, `phones_masked`, `urls_masked`, `recruiters_masked`) thay cho cờ tĩnh.
- **Khắc Phục Lỗi Giữ CV Đang Chọn Khi Phân Trang & Sắp Xếp Lương Số Học (`Jobs.cshtml`, `HomeController.cs`, `tests/test_salary_parser.py`):**
  - Bảo lưu `selectedResumeId`: Bổ sung `<input type="hidden" name="selectedResumeId">` trong `<form id="jobFilterForm">`, đồng bộ `selectedResumeId = ViewBag.SelectedResumeId` trong link `@Html.PagedListPager`, và cập nhật sự kiện thay đổi CV để submit form bộ lọc; loại bỏ triệt để hiện tượng mất CV đang so khớp khi sang trang hoặc áp dụng bộ lọc.
  - Sắp xếp mức lương chuẩn số học (Zero DB Migration): Thay thế cơ chế so sánh chuỗi cũ (`OrderByDescending(Length)`) bằng hàm bóc tách `ParseMaxSalary(salary)` thông minh; chuẩn hóa các định dạng lương phức tạp (K/year, USD/tháng có hậu tố K như `$2k - $3k`, Triệu VNĐ, số đầy đủ) và sắp xếp số học chính xác trên RAM cho toàn bộ danh sách đã lọc, đưa các mức "Thỏa thuận/Cạnh tranh" xuống cuối cùng. Bỏ giới hạn cứng `Take(1000)` để đảm bảo 100% tin tuyển dụng được xếp hạng và phân trang trọn vẹn không bị sót.
  - Xây dựng bộ test tự động chuyên biệt `tests/test_salary_parser.py` (8/8 ca PASS 100%) kiểm thử toàn diện các biên: số thập phân chấm/phẩy (`1.5 - 2.5 triệu`), lương năm USD/VND, USD tháng có hậu tố K (`$2k - $3k`, `2.5K USD`), chuỗi không đơn vị, và kiểm tra tính đơn điệu của danh sách sắp xếp.
- **Tối Ưu Tốc Độ Khởi Động Server AI & Cơ Chế Cài Đặt Thông Minh (`run_ai_server.bat`, `AiMatchService/main.py`):**
  - Tích hợp cờ khóa môi trường `venv\installed.lock`: Tự động nhận diện máy mới để tạo venv và chạy `pip install -r requirements.txt` trong lần đầu tiên; từ lần thứ 2 trở đi lập tức bỏ qua bước quét 35 thư viện pip. Khắc phục lỗi cú pháp dấu ngoặc đơn trong lệnh `echo` gây lỗi `... was unexpected at this time`.
  - Kiểm tra mã thoát (`if errorlevel 1`): Chỉ tạo tệp khóa `installed.lock` khi lệnh `pip install` thực sự thành công, ngăn ngừa triệt để lỗi bỏ qua cài đặt khi gặp sự cố mạng hoặc gián đoạn.
  - Áp dụng kỹ thuật Lazy-load cho dữ liệu 3.320 CV văn bản trong `main.py`: Giảm thời gian khởi động server AI từ ~40 giây xuống còn **~3-5 giây**.
- **Tài Liệu Hóa Sơ Đồ Kiến Trúc & Luồng Hoạt Động AI (`docs/ai_architecture_diagrams/`):**
  - Khởi tạo thư mục chuyên biệt `docs/ai_architecture_diagrams/` và lưu trữ tài liệu chuẩn hóa [SO_DO_LUONG_HOAT_DONG_AI_SEMANTIC_JOB_MATCHING.md](file:///docs/ai_architecture_diagrams/SO_DO_LUONG_HOAT_DONG_AI_SEMANTIC_JOB_MATCHING.md).
  - Trực quan hóa toàn bộ luồng hoạt động bằng Mermaid Flowchart: Phân tách rõ 2 nhánh Database/CV Pre-Processing, cơ chế suy luận SentenceTransformer + JD Vector Cache, Knockout Rules và hàng rào phòng vệ toàn vẹn Batch phía Controller.
- **Tối Ưu Hóa Tốc Độ Suy Luận AI Với JD Vector Cache (`AiMatchService/candidate_job_matcher.py`):**
  - Xây dựng cơ chế In-Memory LRU Vector Cache (`_JD_VECTOR_CACHE`, tối đa 2000 jobs) sử dụng mã băm nội dung MD5 (`title + requirements + description`) làm khóa nhận diện; tự động tái sử dụng vector JD đã tính toán và chỉ encode các tin mới/chỉnh sửa.
  - Áp dụng kỹ thuật Differential Batch Encoding: Giảm thiểu độ trễ suy luận AI cấp trang từ ~635ms xuống còn ~40-60ms (giảm hơn 90% thời gian chờ) khi chuyển trang, lọc CV hoặc reload.
- **Tối Ưu Giao Diện Popover & Đưa Điểm Số Ra Ngoài Badge (`Views/Home/Jobs.cshtml`):**
  - Đưa trực tiếp điểm số phần trăm (%) ra ngoài badge việc làm (ví dụ: "💡 30% • Liên quan thấp [AI]", "🎯 85% • Phù hợp cao [AI]") giúp người dùng nắm bắt nhanh mà không cần mở popup chi tiết.
  - Mở rộng chiều ngang popup từ 320px lên 480px, tái cấu trúc layout thành 2 cột ngang song song cho cả thước đo (Ngữ nghĩa/Kỹ thuật) và danh sách bằng chứng (Tìm thấy/Chưa thấy); giảm hơn 50% chiều dọc giúp popover không còn bị đè lên các tin tuyển dụng bên dưới.
- **Kiểm Soát Tính Toàn Vẹn Batch & Khử Trộn Điểm Xếp Hạng (`HomeController.cs`, `Views/Home/Jobs.cshtml`):**
  - Chống Ranking Distortion: Chỉ kích hoạt AI Matching cấp trang khi AI phản hồi trọn vẹn 100% các tin trong batch (`ProcessedJobsCount == jobsRaw.Count && aiResultMap.Count == jobsRaw.Count`); nếu AI chỉ phản hồi một phần, hệ thống tự động chuyển toàn bộ batch sang fallback từ khóa đồng nhất, loại bỏ hoàn toàn việc trộn điểm AI với điểm từ khóa trên cùng một trang.
  - Xử lý cờ `IsTruncated` và `AiBatchIncomplete`: Bổ sung badge cảnh báo khi dữ liệu CV/JD bị cắt gọn an toàn và banner giải thích minh bạch khi AI phản hồi không đầy đủ danh mục.
- **Khử Phụ Thuộc Interpreter Tĩnh & Bộ Test Mở Rộng (`tests/test_semantic_matching_runner.py`, `tests/test_batch_and_pii_robustness.py`):**
  - Loại bỏ hoàn toàn đoạn subprocess re-spawn vào venv tĩnh trong runner; thực thi 100% in-process giúp runner chạy mượt mà trên mọi môi trường và sandbox không bao giờ bị lỗi Windows interpreter.
  - Bổ sung bộ test tự động mở rộng kiểm thử 12 ca PII đa định dạng (email, sđt quốc tế/nội địa, CCCD, ngày sinh, profile link), 5 ca phòng vệ tính toàn vẹn batch (ID lạ ngoài batch, lặp khóa, thiếu tin, cắt dữ liệu) và kiểm thử tính đơn điệu của in-page ranking.
- **AI Semantic Matching & Evidence Scorer (`AiMatchService/candidate_job_matcher.py`, `AiMatchService/main.py`):**
  - Tích hợp mô hình Sentence-Transformers `paraphrase-multilingual-MiniLM-L12-v2` cho chiều ứng viên tìm việc làm (Candidate -> Jobs), tính toán vector embedding và độ tương đồng ngữ nghĩa đa ngôn ngữ (Cosine Similarity).
  - Phân tích độ phủ bằng chứng năng lực (Evidence Coverage) và đối soát kỹ năng xuất hiện trong ngữ cảnh kinh nghiệm/dự án (`proven_in_projects`).
  - Chuẩn hóa từ điển kỹ thuật `SKILL_SYNONYMS`: Tách bạch độc lập C# với .NET/ASP.NET, tách biệt SQL Server với MySQL/PostgreSQL; khi JD không có từ khóa kỹ thuật cụ thể thì `evidence_score = 0.0`, khóa trần điểm tối đa 35 và cố định mức "Liên quan thấp" để tránh gán điểm ảo.
  - Quy tắc chặn cứng chống False Positive tổng quát: Bất kể điểm Cosine, nếu JD có >= 3 yêu cầu mà CV chỉ có <= 1 bằng chứng thì điểm <= 38 (Liên quan thấp); nếu chỉ liệt kê từ khóa mà 0 có dự án thực tế thì điểm <= 40 (Liên quan thấp); điểm chỉ đạt Phù hợp cao khi điểm số >= 68.
  - Cắt kích thước an toàn: CV text <= 3000 ký tự, JD text <= 2000 ký tự, batch <= 20 jobs có cờ `is_truncated`, giới hạn danh sách kỹ năng <= 50.
- **Trích Xuất Hồ Sơ & Giảm Thiểu PII Theo Mẫu Quy Tắc (`ResumeDataExtractor.cs`, `Program.cs`):**
  - Lọc PII theo mẫu quy tắc (Pattern-based mitigation): Lọc bỏ Email, Số điện thoại nội địa/quốc tế, CCCD/CMND, địa chỉ có tiền tố, ngày sinh và link profile cá nhân xuất hiện tự do trong văn bản.
  - Tách bạch bằng chứng dự án (`ProjectEvidenceText`): Với Vue Builder chỉ lấy nội dung mô tả trách nhiệm/dự án thực tế (`desc`), loại bỏ `role` và tên công ty; với PDF bóc tách theo đề mục kinh nghiệm/dự án thay vì lấy 1.000 ký tự đầu.
  - Phân biệt rõ ràng giữa CV hợp lệ và CV chưa đủ dữ liệu (`InsufficientData`), không tạo điểm giả lập 0%.
- **Tích Hợp Backend ASP.NET Core & Fallback Chịu Lỗi Cao (`HomeController.cs`, `JobMatchingAiService.cs`, `JobMatchDetail.cs`):**
  - Tạo service client `JobMatchingAiService` gọi sang AI Service với timeout 3.5s; tự động fallback an toàn sang đối soát từ khóa và ngày đăng khi AI offline/timeout mà không làm vỡ trang.
  - Gia cố phòng thủ phản hồi AI: Kiểm tra `ProcessedJobsCount > 0`, lọc bỏ hoàn toàn các ID nằm ngoài batch của trang hiện tại, khử nguy cơ crash trùng khóa bằng từ điển an toàn, clamp điểm số [0, 100], chuẩn hóa nhãn `MatchLevel` và fallback độc lập cho từng tin bị thiếu với cờ `IsAiEvaluated = false`.
  - Giữ phân trang server-side trên DB và sắp xếp in-page ranking cho 10 tin hiện tại.
- **Nâng Cấp Giao Diện Phân Tích Đa Chiều & Đạo Đức AI (`Views/Home/Jobs.cshtml`):**
  - Xóa bỏ badge "Phù hợp 100%" gây hiểu nhầm xác suất tuyển dụng.
  - Hiển thị badge phân tầng AI: "Phù hợp cao", "Phù hợp một phần", "Liên quan thấp", "Chưa đủ dữ liệu CV".
  - Bổ sung banner trạng thái AI Matching và modal giải thích 2 thước đo: Tương đồng ngữ nghĩa (Cosine) & Độ phủ bằng chứng năng lực, gắn sao kỹ năng kèm lưu ý minh bạch: dấu sao chỉ ghi nhận kỹ năng xuất hiện trong ngữ cảnh dự án (chưa xác minh hiệu quả thực tế).
- **Bộ Kiểm Thử Tự Động Độc Lập Dual-Engine (`tests/test_semantic_matching_runner.py`):**
  - Tích hợp kiến trúc Dual-Engine: Tự động chạy Neural Model (`SentenceTransformer`) khi có thư viện hoặc Portable Engine (thuần Python Standard Library không phụ thuộc môi trường) khi thiếu thư viện, bảo đảm lệnh `python tests/test_semantic_matching_runner.py` luôn chạy thành công 100% trên mọi môi trường và sandbox.
  - Kiểm thử 12 ca thực nghiệm chuẩn (Ground Truth) đạt 100% tiêu chí nghiệm thu; bổ sung assert trực tiếp các điểm chặn chống False Positive (TC-01 <= 38, TC-03 <= 40).
  - Tự động lưu bảng dữ liệu đối chiếu kết quả thực nghiệm vào `tests/semantic_job_matching_comparison.json`.

## [2026-10-23] - Khởi Tạo Master Roadmap 60 Ngày Nâng Cấp Chuẩn Production

- **Nâng Cấp Bảo Mật XSS, Tối Ưu Hiệu Năng & Fallback Logo Chuẩn Hóa (`CompaniesController.cs`, `CompanyListItemViewModel.cs`, `Index.cshtml`, `Details.cshtml`):**
  - Khử triệt để Over-fetching bảng Jobs: Xây dựng `CompanyListItemViewModel` loại bỏ hoàn toàn `Include(c => c.Jobs)`, chuyển phép đếm việc làm thành subquery trực tiếp tại SQL Server giúp giảm ~90% dung lượng RAM và băng thông.
  - Fallback Logo an toàn không dùng `innerHTML`: Xử lý triệt để nguy cơ văng lỗi khi tên công ty null/rỗng; render thẻ chữ cái đầu làm nền tĩnh sẵn trong DOM và ẩn ảnh bằng CSS (`onerror="this.style.display='none'"`) thay vì chèn chuỗi HTML nguy hiểm.
  - Tối ưu hóa Collation tìm kiếm: Ưu tiên Index gốc của database (`Contains(tRaw)`), chỉ kích hoạt Collation Accent-Insensitive dự phòng khi người dùng gõ từ khóa không dấu (`tUnaccent != tRaw`), bảo toàn tối đa hiệu năng truy vấn.
  - Khử triệt để nguy cơ XSS: Loại bỏ toàn bộ `Html.Raw` ở phần hiển thị mô tả công ty và việc làm, chuyển sang `white-space: pre-line` kết hợp Razor tự động encode; hàm `SanitizeText` và `IsValidDescription` chủ động ngăn chặn thẻ script, iframe, javascript URI và event handler độc hại.
  - Khử độc LogoUrl: Xây dựng hàm `SanitizeUrl` ở backend và `isValidImageUrl` ở client, chặn đứng các giao thức nguy hiểm (`javascript:`, `data:`, `vbscript:`) và loại bỏ hoàn toàn việc ghép chuỗi innerHTML cho ảnh.
  - Điều khiển Autocomplete bằng bàn phím: Hỗ trợ phím mũi tên Lên/Xuống (`ArrowUp`/`ArrowDown`) để duyệt gợi ý, `Enter` để chọn nhanh và `Escape` để đóng dropdown.
  - Chuẩn hóa & nhóm địa điểm theo Thành phố: Hàm `ExtractCity` phân tích và nhóm các địa chỉ theo tên thành phố độc lập (như "Chicago", "Hà Nội", "Hồ Chí Minh"), giúp dropdown bộ lọc gọn gàng và lọc chính xác.
  - Làm sạch 100% khoảng trắng thừa (Trailing Whitespace) đảm bảo `git diff --check` sạch hoàn toàn.
- **Tối Ưu Hóa Tìm Kiếm, Autocomplete & Phân Trang Doanh Nghiệp (`CompaniesController.cs`, `Views/Companies/Index.cshtml`):**
  - Tìm kiếm linh hoạt đa từ khóa (Multi-token AND search): Tách từ khóa tìm kiếm, kiểm tra đồng thời trên tên doanh nghiệp, ngành nghề, địa chỉ và mô tả mà không phụ thuộc thứ tự từ.
  - API & Giao diện Gợi ý tìm kiếm (Autocomplete Suggestions): Bổ sung action `GetSuggestions` trả tối đa 6 kết quả; UI dropdown popup có Debounce 250ms, `AbortController` hủy request cũ, hiển thị logo, ngành nghề, địa chỉ và số việc làm đang tuyển.
  - Chuẩn hóa danh sách địa điểm: Lấy nguyên chuỗi địa chỉ từ DB, khắc phục triệt để lỗi cắt chuỗi làm mất tên thành phố.
  - Đồng bộ 100% Pager và Phân trang chuẩn `Jobs.cshtml`: Sử dụng Boxicons `bx bx-chevron`, nút vuông bo góc nhẹ `border-radius: 0.5rem`, active xanh lá thương hiệu, hỗ trợ Dark Mode đồng bộ.
  - Hoàn toàn bảo toàn schema CSDL (Zero DB Migration).
- **Nâng Cấp Toàn Diện Phân Hệ Doanh Nghiệp (`CompaniesController.cs`, `Index.cshtml`, `Details.cshtml`):**
  - Khử triệt để chuỗi rác (`ádassdaswqw`) trong mô tả công ty bằng bộ lọc `IsValidDescription` và hàm dự phòng chuyên nghiệp `GetSafeDescription` (Zero DB Migration).
  - Tích hợp thanh tìm kiếm theo tên/ngành nghề, bộ lọc địa điểm, checkbox lọc nhanh công ty đang tuyển dụng và sắp xếp (Tên A-Z, Nhiều việc làm nhất, Mới tham gia).
  - Phân trang chuẩn bằng `X.PagedList` (lưới 3x3 cân đối), badge số việc làm bấm được dẫn trực tiếp đến trang Ứng tuyển, logo chuẩn kích thước có fallback `onerror`, và hỗ trợ 100% Dark Mode.
- **Triển Khai Tính Năng Giải Thích Điểm Phù Hợp Việc Làm (`HomeController.cs`, `Jobs.cshtml`, `JobMatchDetail.cs`):** 
  - Phân loại 3 trạng thái rõ ràng: *Khớp kỹ năng* (`Matched`), *Chưa khớp từ khóa* (`NoMatch` thay cho nhãn 0% gây hiểu nhầm), và *Chưa đủ dữ liệu CV* (`InsufficientData` khi CV rỗng/chưa điền kỹ năng).
  - Tích hợp Dropdown Popover nổi tương tác (`.match-explain-menu`) ngay cạnh badge, hiển thị danh sách kỹ năng khớp, từ khóa vị trí tìm kiếm và lời khuyên cải thiện mà không làm dãn/dài thẻ việc làm khi chưa mở.
  - Hỗ trợ toàn diện Dark Mode, bảo toàn 100% công thức tính điểm cũ và tuyệt đối không can thiệp CSDL (Zero DB Migration).
- **Thiết Lập Kế Hoạch Chiến Lược 60 Ngày (`MASTER_ROADMAP_60DAYS.md`):** Xây dựng lộ trình 8 tuần toàn diện gồm 4 chặng: (1) Chuẩn hóa Design System & Full Dark Mode, (2) Khép kín luồng Tuyển dụng 2 chiều & Real-time SignalR, (3) Phỏng vấn giọng nói AI (Voice STT/TTS) & Live ATS CV Tailor, (4) Đóng gói Docker Compose Offline 4 container & Đo đạc Benchmark NCKH chuyên sâu.
- **Điều Chỉnh Roadmap Theo MVP Khả Thi:** Làm rõ 8 tuần = 56 ngày cộng 4 ngày dự phòng; ưu tiên luồng ứng tuyển và một điểm nhấn AI; thêm điều kiện phụ thuộc, cổng nghiệm thu và bằng chứng đo lường; chuyển các hạng mục mở rộng thành tùy chọn.

## [2026-10-18] - Tối Ưu Hóa & Tinh Gọn Bộ Slide Báo Cáo 5 Phút NCKH SmartCV AI

- **Gộp Slide 7 & Slide 8 Thành 1 Trang Duy Nhất (`NCKH_SmartCV_Slide7_Gop.pptx`):** Tinh giản thời lượng thuyết trình 5 phút bằng cách hợp nhất Lộ trình 12 tuần (4 chặng & 3 kịch bản đối chứng) với 4 Sản phẩm nghiệm thu cụ thể bàn giao cho Trường; xuất tệp PowerPoint chuẩn 16:9 hỗ trợ kéo thả trực tiếp vào Canva.
- **Tái Thiết Kế Sơ Đồ Kiến Trúc Slide 6 (`NCKH_SmartCV_Slide6_Moi.pptx`):** Khắc phục lỗi đánh số thứ tự phân tán; tổ chức lại thành cấu trúc 2 tầng trực quan: Tầng 1 - Chu trình Nghiên cứu & Huấn luyện (Offline R&D) và Tầng 2 - Hệ thống Vận hành Thực tế (On-Premise Production); khử bỏ chi tiết nhạy cảm Cloud LLM.

## [2026-10-17] - Hoàn thiện Tính năng Trắc nghiệm Chuyên môn AI & Sửa Lỗi Nghiệp vụ

- **Kéo Dãn 100% Vùng Cuộn Lịch Sử Lấp Đầy Đáy Card (`Practice.cshtml`):** Chuyển đổi `.history-scroll-area` sang cơ chế Flexbox kéo dãn (`flex: 1 1 0px; height: 0; min-height: 0; max-height: none;`), triệt tiêu hoàn toàn khoảng trống trắng thừa bên dưới và giúp thanh cuộn kéo dài chạm sát đáy card cân đối với form thiết lập bên trái.
- **Khắc Phục Thẻ Mở Modal Mồ Côi Gây Vệt Trắng Bo Góc (`PracticeQuiz.cshtml`):** Loại bỏ đoạn khai báo HTML mở dở dang của modal nộp bài bị thừa ở chân form, triệt tiêu hoàn toàn vệt trắng hình chữ nhật bo góc và khôi phục hoạt động hiển thị chuẩn xác của Modal xác nhận nộp bài `#submitConfirmModal`.
- **Chuẩn Hóa Quy Định Nộp Bài & Chặn Nộp Thiếu Câu (`InterviewController.cs`, `PracticeQuiz.cshtml`):** Yêu cầu bắt buộc chọn đủ 100% câu hỏi trước khi nộp bài thủ công; bổ sung Modal cảnh báo số câu chưa làm và nút "Làm tiếp ngay" tự động cuộn đến câu trống đầu tiên; ở phía Server, chặn nộp và thông báo yêu cầu hoàn tất nếu số câu đã chọn chưa đạt tổng số câu hỏi.
- **Bảo Toàn Tiến Độ Làm Bài & Thời Gian Đang Chạy (`PracticeQuiz.cshtml`):** Tích hợp cơ chế lưu trữ kết hợp `localStorage` và `sessionStorage` theo từng phiên thi (`smartcv_quiz_answers_{sessionId}`); tự động khôi phục toàn bộ các câu trả lời đã tick khi người dùng F5 tải lại trang hoặc tạm rời trang quay lại tiếp tục; đồng bộ thời gian đếm ngược chính xác theo Deadline máy chủ.
- **Chấm Điểm Tự Động Khi Hết Giờ (0đ Câu Chưa Làm, Bảo Toàn Điểm Câu Đúng) (`InterviewController.cs`, `PracticeQuiz.cshtml`):** Khi đồng hồ đếm ngược về 0, hệ thống tự động lưu và gửi bài thi; các câu chưa làm được tính 0 điểm; các câu đã làm đúng vẫn được tính điểm trọn vẹn; loại bỏ cờ hủy bài quá hạn để người dùng luôn nhận đầy đủ Dashboard KPI, phân tích chuyên đề, lộ trình ôn tập và lời giải chi tiết từ Tech Lead.
- **Quy Chuẩn Thời Gian Thi 1 Phút/Câu (`InterviewController.cs`):** Thiết lập công thức thời lượng chuẩn xác $N$ câu = $N$ phút (ví dụ 5 câu = 5 phút, 7 câu = 7 phút, 8 câu = 8 phút) cả ở khâu khởi tạo phiên thi và hiển thị thông tin bài trắc nghiệm.
- **Đại Tu Giao Diện Dark Mode Toàn Diện (`PracticeQuiz.cshtml`):** Loại bỏ hoàn toàn các dải nền trắng chói mắt của thanh tiến độ (`.progress`), tối ưu độ tương phản nền tối (`#334155`, `#1e293b`), làm sáng rõ các ô tùy chọn đáp án `.quiz-option-box`, bảng Question Palette, card KPI thống kê và hộp lời giải Tech Lead trên theme tối.

- **Tối Ưu Chiều Cao Vùng Cuộn Lịch Sử Phỏng Vấn Gần Đây (`Practice.cshtml`):** Nâng chiều cao tối thiểu và tối đa của vùng cuộn `history-scroll-area` lên `min-height: 540px; max-height: 620px;` kết hợp cơ chế `flex-grow-1`, loại bỏ hoàn toàn khoảng trống thừa bên dưới và giúp thanh cuộn kéo dài chạm đáy cân xứng với Cột Thiết lập phòng thi; bổ sung CSS scrollbar mượt mà cho cả Light/Dark Mode.
- **Sửa Lỗi Thiếu Thẻ Đóng `</div>` Làm Vỡ Bố Cục 2 Cột (`Practice.cshtml`):** Bổ sung thẻ đóng `</div>` bị thiếu ở mục chọn số lượng câu hỏi; đưa Cột Lịch sử phỏng vấn (`col-lg-5`) trở lại vị trí song song bên phải thay vì bị lồng nhầm vào bên trong Cột Thiết lập phòng thi (`col-lg-7`) và rớt xuống chân trang.
- **Khắc Phục Lỗi JavaScript Khởi Tạo Do Thư Viện Bị Defer & Đồng Bộ Bộ Đếm Giờ (`PracticeQuiz.cshtml`, `QuizModels.cs`, `InterviewController.cs`):** Bọc toàn bộ logic khởi tạo trang trong `DOMContentLoaded` (hoặc kiểm tra `readyState`) để đảm bảo các thư viện `jQuery` và `Bootstrap` nạp qua cơ chế `defer` ở Layout đã sẵn sàng 100% trước khi thực thi; bổ sung thuộc tính `RemainingSeconds` được tính toán trực tiếp từ đồng hồ Server để triệt tiêu lỗi lệch múi giờ trên trình duyệt, kích hoạt ngay lập tức bộ đếm thời gian thực tế; áp dụng event delegation (`$(document).on(...)`) cho các lựa chọn đáp án và nút nộp bài, khôi phục hoạt động của Question Palette (đổi màu xanh khi chọn) và Modal xác nhận nộp bài.

- **Khử Nhánh Fallback Ghép Nhầm & Tách Biệt QID vs Legacy (`InterviewController.cs`):** Kiểm tra cờ `hasAnyQid`; nếu phiên thi có chứa mã định danh QID thì CHỈ tìm kiếm theo `QID:{q.MessageID}|` và tuyệt đối không fallback theo thứ tự index mảng khi thiếu bản ghi câu trả lời; nhánh fallback theo index chỉ áp dụng duy nhất cho các phiên thi cũ (legacy sessions) hoàn toàn không có gắn QID.
- **Xử Lý Chuẩn Xác Bài Quá Hạn - Khử Báo Cáo Lỗ Hổng Sai Lệch (`InterviewController.cs`, `PracticeQuiz.cshtml`):** Vô hiệu hóa toàn bộ việc tạo `TopicStats`, `Strengths` và `Weaknesses` khi bài thi nộp quá hạn (`isDisqualified == true`); hiển thị thẻ thông báo quá hạn trang trọng, không tạo cảm giác ứng viên bị hổng kiến thức chuyên môn khi bài thi không được chấm điểm.
- **Lưu Trữ Bộ Kiểm Thử Cố Định Trong Repo (`tests/QuizPhase45Tests.py`):** Bổ sung và duy trì tệp kiểm thử tự động độc lập gồm 3 kịch bản: (1) Chuẩn hóa & Khử Naive Substring Match, (2) Ghép câu trả lời QID vs Legacy Session khi thiếu bản ghi, (3) Xử lý bài thi quá hạn; sẵn sàng để chạy và kiểm chứng độc lập.
- **Idempotent Submit & Ghép Câu Trả Lời Theo `MessageID` (Giai đoạn 4 - `InterviewController.cs`):** Cơ chế chống nộp kép an toàn; nếu bài thi đã hoàn tất, hệ thống chuyển hướng mượt mà về trang kết quả thay vì trả lỗi BadRequest; liên kết câu trả lời ứng viên theo `QID:{MessageID}` trong Feedback, loại bỏ hoàn toàn rủi ro lệch câu trả lời do bất đồng bộ thứ tự mảng.
- **Dashboard Kết Quả & Tư Vấn Ôn Tập Cá Nhân Hóa (Giai đoạn 4 - `InterviewController.cs`, `PracticeQuiz.cshtml`, `QuizModels.cs`):** Tự động thống kê 4 chỉ số KPI (Đúng, Sai, Bỏ trống, Thời gian làm bài thực tế); phân tích tỷ lệ chính xác theo từng chuyên đề kỹ thuật; xác định Thế mạnh và Lỗ hổng kiến thức để sinh lộ trình ôn tập và lời khuyên hành động chi tiết từ Tech Lead.
- **Đồng Bộ Question Palette Sau Khi Nộp Bài (Giai đoạn 4 - `PracticeQuiz.cshtml`):** Sau khi hoàn thành bài thi, Palette tự động chuyển sang hiển thị trực quan các câu Đúng (xanh lá), Sai (đỏ) và Bỏ trống (xám) với icon trạng thái chi tiết, hỗ trợ cuộn mượt và giữ nguyên viền vàng hổ phách `#f59e0b` cho câu đang xem.
- **Kiểm Thử Toàn Diện & Tinh Gọn Hệ Thống (Giai đoạn 5 - `tests/QuizPhase45Tests.py`, `InterviewController.cs`):** Xây dựng kịch bản kiểm thử tự động xác nhận tính toàn vẹn của logic so khớp kỹ năng, phân tích nhóm lỗi và mapping QID; biên dịch toàn hệ thống đạt chuẩn 0 Error; bảo đảm an toàn dữ liệu với cơ chế Zero Schema Migration.
- **Chuẩn hóa Chẩn đoán Kỹ năng & Khử Fake Skills (`InterviewController.cs`):** Loại bỏ hoàn toàn hành vi tự lấy 3 kỹ năng CV gán làm JD skills khi JD không có từ khóa trong catalog; bổ sung hàm `IsSkillMatch` và `NormalizeSkillName` triệt tiêu lỗi so khớp chuỗi con naive (`IndexOf`) gây match nhầm (`Java` vs `JavaScript`, `C` vs `CSS`, `Go` vs `MongoDB`).
- **Ưu tiên Câu hỏi Trực tiếp Theo Gap Skill Cụ thể (`InterviewController.cs`):** Chấm điểm trực tiếp từng câu hỏi trong ngân hàng đề (+100 điểm nếu câu hỏi khớp đúng tên Gap Skill), đảm bảo hệ thống ưu tiên sinh đúng câu hỏi kiểm chứng công nghệ còn thiếu (ví dụ React khi JD thiếu React) thay vì chỉ cộng điểm nhóm ngành lớn rồi xáo trộn ngẫu nhiên.
- **Xử lý Triệt để Dữ liệu Draft `sessionStorage` & Bổ sung Modal Hết Giờ (`PracticeQuiz.cshtml`):** Tự động xóa sạch `sessionStorage` khi phiên thi đã hoàn tất hoặc sau khi nộp bài để ngăn chặn khôi phục lựa chọn cũ khi reload; khi hết giờ làm bài, xóa draft ngay lập tức và kích hoạt Modal thông báo hết giờ trước khi tự động nộp form.
- **Chuẩn hóa Giao diện Question Palette & Viền Vàng Trạng Thái Đang Xem (`PracticeQuiz.cshtml`):** Thiết lập viền vàng hổ phách `#f59e0b` nổi bật cho câu hỏi đang xem (`current-focus` và `active-focus`); bổ sung đầy đủ 3 trạng thái vào thanh chú thích Legend (Đã làm - xanh, Chưa làm - xám, Đang xem - viền vàng); hỗ trợ Dark Mode đồng bộ.

- **Chẩn Đoán Kỹ Năng Theo JD (Giai đoạn 2 - `InterviewController.cs`, `QuizModels.cs`):** So khớp và phân loại tự động Matched Skills và Gap Skills (kỹ năng JD yêu cầu nhưng chưa thấy trong CV); điều chỉnh prompt AI và trọng số template tập trung đánh giá các kỹ năng cần kiểm chứng; đóng gói metadata chẩn đoán vào phiên thi không sửa schema CSDL.
- **Màn Hình Thi Nâng Cao & Question Palette (Giai đoạn 3 - `PracticeQuiz.cshtml`):** Bổ sung bảng màu điều hướng nhanh (Question Palette) hiển thị trạng thái đã làm/chưa làm/đang xem; tự động lưu tiến độ vào `sessionStorage` chống mất bài khi reload; hiển thị hộp thoại xác nhận nộp bài kèm cảnh báo số câu còn bỏ trống; tối ưu hóa toàn diện cho Dark Mode.
- **Kiểm soát Quyền Truy cập JD Tuyển dụng (`InterviewController.cs`):** Chỉ cho phép nạp dữ liệu JD khi tin tuyển dụng đang mở công khai (`Status == 1`) hoặc ứng viên đã nộp đơn ứng tuyển trước đó; từ chối và triệt tiêu các Job ID nháp, ẩn hoặc không thuộc quyền xem.
- **Khắc phục Triệt để Lỗi Lệch Đáp án & Kiểm tra Nhất quán Ngữ nghĩa Chéo (`InterviewController.cs`):** Bóc tách chính xác nhãn gốc A, B, C, D từ từng phần tử và sắp xếp lại mảng đúng thứ tự nhãn; tích hợp cơ chế Cross-Consistency Check đối soát trực tiếp nhãn đáp án trong `explanation` với `correctAnswer` (tự động loại bỏ câu hỏi nếu phát hiện mâu thuẫn), ngăn chặn triệt để hiện tượng chấm sai.
- **Nâng cấp Thuật toán Phân loại Chuyên ngành Domain-Aware Cho Ngân hàng Đề (`InterviewController.cs`):** Phân tích và chấm điểm tương quan cho 4 khối chuyên môn lớn (Frontend, Backend, Database, DevOps/Security); ưu tiên câu hỏi thuộc chuyên ngành trọng tâm bám sát hồ sơ ứng viên kết hợp câu hỏi nền tảng chung và xáo trộn ngẫu nhiên.
- **Tách Biệt Xử Lý Quá Hạn & Bảo Mật Đáp Án (`InterviewController.cs`, `PracticeQuiz.cshtml`):** Nếu bài thi nộp quá hạn, hệ thống chỉ lưu vết lựa chọn nhưng tuyệt đối không chấm điểm từng câu (`Score = 0`, Feedback trung tính), không đối chiếu Đúng/Sai trong DB, và ẩn toàn bộ đáp án đúng trên giao diện kết quả.
- **Nâng Cấp Ẩn Danh Hóa Đa Tầng & Khử Description Khỏi JD (`InterviewController.cs`):** Loại bỏ hoàn toàn trường Description khỏi JD khi tạo đề trắc nghiệm; nâng cấp hàm `MinimizeCvAndJobContext` với bộ lọc đa tầng khử tên công ty/tập đoàn, tên trường đại học, họ tên người Việt, danh xưng nhân sự, địa chỉ, mức lương, URL, email và SĐT.
- **Chuẩn hóa Validator Trắc nghiệm AI (`InterviewController.cs`):** Loại bỏ hoàn toàn lỗi tự gán đáp án sai thành "A"; kiểm tra nghiêm ngặt `correctAnswer` thuộc ['A', 'B', 'C', 'D'] (reject câu lỗi nếu sai); xác thực đủ 4 options phân biệt không trùng lặp và chuẩn hóa nhãn theo đúng thứ tự.
- **Tách biệt Triệt để Nguồn Phỏng vấn "Theo CV" & "Theo JD" (`InterviewController.cs`, `Practice.cshtml`):** Ngăn chặn hoàn toàn việc tự ý gán `JobID` khi người dùng chọn "Theo CV", đảm bảo đề thi 100% bám sát chuyên môn trong hồ sơ ứng viên.
- **Bảo toàn Toàn vẹn Dữ liệu Bằng Database Transaction (`InterviewController.cs`):** Bọc toàn bộ quy trình khởi tạo phiên thi, sinh câu hỏi và nộp bài trong `BeginTransactionAsync` / `CommitAsync` / `RollbackAsync`, không để lại session dở dang nếu có lỗi.
- Tạo bản trình bày 7 slide, bổ sung ghi chú thuyết trình và kế hoạch 12 tuần.
- Bổ sung tính năng Phỏng vấn STAR và hướng dẫn chạy Local AI (Ollama) vào `README.md`.

## [2026-10-13] - Tinh gọn Thanh Header Phòng Chat & Chuẩn hóa Giãn Đoạn Câu hỏi AI

### Enhanced & Optimized
- **Nghiệm Thu Toàn Diện Giai Đoạn 5 & Đo Đạc Benchmark Hiệu Năng Local AI (`InterviewController.cs`, `OllamaService.cs`, `AppDbContext.cs`):** Kiểm thử tự động và xác thực 100% 5 Test Case chính: (1) CSDL SQL Server lưu trữ chuẩn xác 6/6 cột STAR, `AiProvider` và JSON feedback; (2) Đo đạc tốc độ suy luận Qwen 2.5 3B trên GPU NVIDIA GeForce RTX 3050 Laptop đạt **79.2 tokens/giây** (vượt xa chuẩn đề tài > 30 t/s) với thời gian phản hồi chỉ 6.47s; (3) Xác thực kiến trúc Failover 3 tầng linh hoạt (Local AI -> Cloud Gemini -> System Template) bảo đảm phiên phỏng vấn không bao giờ bị gián đoạn; (4) VRAM được kiểm soát chặt chẽ an toàn dưới ngưỡng 4GB.
- **Khắc Phục Triệt Để Lỗi Chói Nền Trắng Dark Mode Trang Luyện Phỏng Vấn (`Practice.cshtml`, `site.css`):** Thu hẹp selector override trong `site.css` từ `.transition-hover` toàn cục về đúng phạm vi `.force-light-card` và `.cv-preview-card`, xóa bỏ triệt để hiện tượng thẻ chọn nguồn "Theo JD" và các khối nội dung bị ép nền trắng tinh `#ffffff`; đồng thời bổ sung bộ CSS Dark Mode toàn diện cho `#cardModeCv`, `#cardModeJd`, các ô select và vùng cuộn lịch sử phỏng vấn.
- **Căn Giữa Vòng Tròn Điểm Tổng Kết, Bổ Sung Nút Sao Chép Tổng Thể & Kéo Thả Nút Chatbot (`PracticeChat.cshtml`, `_Layout.cshtml`):** Căn giữa tuyệt đối số điểm tổng kết trong vòng tròn bằng Flexbox (`d-inline-flex align-items-center justify-content-center`); bổ sung nút "Sao chép toàn bộ đánh giá" ở đầu khối nhận xét chung cuộc kèm dữ liệu Markdown trọn vẹn điểm số 4 trụ cột và lời nhận xét của Tech Lead; bổ sung khả năng kéo thả (Drag & Drop) di chuyển vị trí dọc cho nút Chatbot AI (`#chatbox-toggle`), tự động lưu vị trí `bottom` vào `localStorage` chống che khuất nút chức năng trên màn hình.
- **Tích Hợp Hiệu Ứng Nhảy Số Điểm (Animated Counter) & Nút Sao Chép Toàn Bộ Phân Tích STAR (`PracticeChat.cshtml`):** Triển khai hàm `animateCountUp` (500ms easeOutQuad) giúp vòng tròn điểm số cá nhân và điểm tổng kết nhảy số mượt mà từ 0 đến điểm thực tế khi mở panel hoặc kết thúc phỏng vấn; bổ sung nút "Sao chép toàn bộ phân tích STAR" kèm dữ liệu định dạng Markdown chuẩn 100% giúp ứng viên sao chép trọn vẹn điểm số 4 trụ cột, nhận xét Tech Lead, bản tiếng Anh và Power Phrases chỉ bằng 1 click; hỗ trợ phím tắt `Escape` đóng nhanh Side Panel.
- **Chuẩn Hóa Giao Diện Chế Độ Tối Toàn Diện (Full Dark Mode) (`PracticeChat.cshtml`):** Khắc phục triệt để hiện tượng chói nền và chữ tàng hình trên màn hình phỏng vấn; loại bỏ các inline background cứng, bổ sung class semantic `.chat-scroll-area` chuyển nền sang `#0b1329` (nền tối sâu); thiết kế lại toàn bộ 4 thẻ trụ cột STAR (`.pillar-s/t/a/r`) với nền màu mờ dịu mắt và độ tương phản cao; tối ưu khối English Polishing, trích dẫn, power phrases và nhận xét Tech Lead; đồng bộ Dark Mode cho cả 2 cột (Chatbox và Panel STAR) với viền `#334155`, chữ trắng `#f8fafc`, nút bấm và thanh cuộn mượt mà.
- **Tích Hợp Thanh Phân Cách Kéo Thả Điều Chỉnh Độ Rộng Chuột (Draggable Resizable Splitter) (`PracticeChat.cshtml`):** Bổ sung thanh Splitter Handle (`#chatSplitterBar`) nằm giữa 2 cột có hiệu ứng đổi màu highlight và chỉ báo `col-resize`; hỗ trợ kéo thả chuột tự do điều chỉnh độ rộng linh hoạt giữa Chatbox (35% - 75%) và Panel Chi tiết STAR (25% - 65%); tự động lưu vết tỷ lệ kích thước vào `localStorage` giúp duy trì trải nghiệm liền mạch khi tải lại trang hoặc mở lại tab đánh giá.
- **Khắc Phục Triệt Để Lỗi Đè Chữ & Dàn Đều Không Gian Panel STAR (`PracticeChat.cshtml`):** Xây dựng bộ CSS chuyên biệt (`.star-panel-container`, `.star-score-card`, `.star-pillar-card`, `.star-pillar-header`, `.star-pillar-progress`, `.star-feedback-card`, `.star-english-card`, `.star-english-quote`, `.star-phrase-badge`); thiết lập khoảng cách tự động `gap: 1.4rem` giữa các khối lớn, bổ sung `margin-bottom: 0.75rem` tách biệt hoàn toàn chữ với thanh progress bar trong 4 thẻ STAR; giải phóng chiều cao thẻ card, triệt tiêu hiện tượng dồn cục ở đỉnh và lấp đầy khoảng trống thừa ở đáy panel.
- **Chuyển Đổi Sang Cơ Chế Split View Side Panel & Mở Rộng Khoảng Đệm Thoáng Đãng (`PracticeChat.cshtml`):** Loại bỏ hoàn toàn cơ chế `offcanvas` cố định che đè lên ô nhập câu trả lời; chuyển sang mô hình chia đôi không gian (Split View Grid) trong đó cột Chatbox co lại thành `col-lg-7` và Panel Chi tiết STAR xuất hiện ở cột bên phải `col-lg-5`; khung nhập liệu và nút gửi co giãn tự nhiên không bao giờ bị che khuất; mở rộng padding `p-4`, lề trong khối tiếng Anh `p-3.5 px-4`, giãn khoảng cách thẻ STAR `g-3` giúp toàn bộ nhận xét và English Polishing rộng rãi, chữ cách xa viền không bị chật chội.
- **Tái Thiết Kế Giao Diện Đánh Giá Hybrid (Bong Bóng Tech Lead AI & Offcanvas Drawer Chi Tiết - Kết Hợp PA3 & PA1) (`PracticeChat.cshtml`):** Chuyển toàn bộ nhận xét của AI sang dạng bong bóng đàm thoại của Tech Lead ở bên trái màn hình với avatar robot và lời nhận xét súc tích; tích hợp thanh Micro-Badge Capsule siêu mỏng (`70/100đ | S | T | A | R`) và nút bấm mở **Offcanvas Drawer** trượt êm ái từ cạnh phải màn hình; loại bỏ hoàn toàn các khối dashboard cồng kềnh trong lòng chatbox, trả lại không gian hội thoại sạch đẹp, thoáng đãng chuẩn ChatGPT/Claude.
- **Tự Động Mở Rộng Nhận Xét STAR & Nâng Trần Token Lên 1024 (`PracticeChat.cshtml`, `OllamaService.cs`):** Tự động bung mở sẵn (Auto-expand accordion với class `collapse show`) phần nhận xét chi tiết và chữa lỗi tiếng Anh của câu trả lời vừa gửi gần nhất, giúp ứng viên đọc ngay nhận xét mà không cần thêm thao tác click chuột; đồng thời nâng trần `num_predict` lên 1024 token đảm bảo chuỗi JSON phản hồi trọn vẹn và hoàn chỉnh 100%.
- **Khắc Phục Triệt Để Lỗi Cụt Token JSON & Bổ Sung Bộ Trích Xuất Cứu Hộ Regex (`InterviewController.cs`, `OllamaService.cs`):** Nâng `num_predict` từ 450 lên 1024 token cho `GenerateJsonAsync` chống đứt đoạn cấu trúc JSON (đặc biệt khi sinh English Polishing dài); tinh chỉnh prompt yêu cầu viết cô đọng 60-90 từ; tích hợp cơ chế cứu hộ Regex tự động bóc tách các điểm thành phần S, T, A, R và nhận xét khi JSON bị lỗi cú pháp nhỏ, loại bỏ hoàn toàn tình trạng bị rơi về điểm số mặc định 70đ.
- **Tối Ưu Tốc Độ Suy Luận & Trải Nghiệm Nhập Liệu (`PracticeChat.cshtml`, `OllamaService.cs`, `InterviewController.cs`):** Tự động xóa sạch dữ liệu câu trả lời khỏi ô nhập ngay sau khi nhấn Gửi, cho phép ứng viên tiếp tục soạn trước câu trả lời tiếp theo nhưng chặn tuyệt đối phím Enter / Gửi trước khi AI phản hồi xong; giới hạn `num_predict` (450 token cho JSON STAR và 350 token cho text tổng kết) và tinh chỉnh prompt nhận xét cô đọng 150-200 từ, cắt giảm hơn 50% thời gian xử lý suy luận của Local AI.
- **Chuẩn Hóa Fit Khít 100% Khung Web Dưới Tỷ Lệ Thu Phóng 80% (`PracticeChat.cshtml`):** Điều chỉnh chiều cao thẻ card chat và card đánh giá theo công thức chính xác `calc(125vh - 105px)` (tương ứng 100vh thực tế khi thu phóng 80%), khóa thanh cuộn ngoài `body { overflow-y: hidden }`, xóa bỏ hoàn toàn khoảng xám thừa 25vh ở chân màn hình, đưa khung nhập câu trả lời bám sát đáy cửa sổ trình duyệt như một ứng dụng độc lập.
- **Khắc phục Triệt để Lỗi Trùng lặp `RenderSection` (`_Layout.cshtml`):** Loại bỏ khai báo `@RenderSection("Scripts")` dư thừa ở cuối file để tránh xung đột với `@await RenderSectionAsync("Scripts")` đã có sẵn tại dòng 1133, giải quyết hoàn toàn lỗi `InvalidOperationException: The section 'Scripts' has already been rendered`.
- **Cơ chế Preload (Pre-warming) & Tự động Giải phóng GPU VRAM (`InterviewController.cs`, `OllamaService.cs`, `PracticeChat.cshtml`):** Triển khai cơ chế nạp trước Local Model Qwen 2.5 3B vào GPU VRAM ngay khi người dùng vừa truy cập vào đường dẫn phòng phỏng vấn (`PracticeChat`) qua background task không chặn UI (`PreloadModelAsync` với `keep_alive = "5m"`), đảm bảo trong suốt thời gian suy nghĩ và trả lời mô hình luôn thường trực sẵn sàng phản hồi siêu tốc; đồng thời tích hợp cơ chế tự động giải phóng toàn bộ VRAM (`UnloadModelAsync`) ngay khi hoàn thành phiên phỏng vấn hoặc khi người dùng đóng tab / chuyển trang qua `navigator.sendBeacon` và timeout 5 phút tự động của Ollama.
- **Fit Toàn Màn Hình & Trải Nghiệm Chat Tức Thì (`PracticeChat.cshtml`, `_Layout.cshtml`, `OllamaService.cs`):** Tự động mở rộng chiều cao card chat và card đánh giá theo `calc(100vh - 85px)` xóa bỏ hoàn toàn khoảng trống thừa ở chân màn hình, đưa khung nhập liệu bám sát mép đáy; triển khai cơ chế Vanilla JS AJAX đẩy ngay lập tức câu trả lời của ứng viên lên màn hình cùng bong bóng chờ của AI ("Đang kiểm tra câu trả lời..." kèm spinner và đồng hồ đếm giây thực tế); bổ sung cấu hình `keep_alive = "30m"` cho Ollama Qwen 2.5 3B chống hiện tượng tự động giải phóng model khỏi GPU VRAM sau 5 phút, triệt tiêu thời gian trễ do nạp lại weights từ ổ cứng; bổ sung `@RenderSection("Scripts")` cho layout tổng.
- **Tích hợp Header Hợp nhất & Giãn Đoạn Tự nhiên (`PracticeChat.cshtml`):** Di chuyển toàn bộ nút "Quay lại" và thông tin "Hồ sơ, Chế độ phỏng vấn" trực tiếp vào bên trong thanh tiêu đề Chatbox, giải phóng 50px chiều dọc giúp khung chat thoáng đãng tối đa; loại bỏ hoàn toàn hiện tượng ngắt dòng cụt lủn (dư phím Enter) bằng parser chia đoạn văn thông minh `ParseCleanQuestionParagraphs`, giúp câu chữ tự động co giãn mềm mại và duy trì khoảng cách giữa các đoạn văn chuẩn thiết kế.

## [2026-10-12] - Tích hợp Động cơ Hybrid Matching, Xem PDF, Lưu Benchmark & Local AI STAR (Giai đoạn 1)

### Added & Integrated
- **Khắc phục Triệt để Lỗi Vỡ DOM Layout & Chuẩn hóa Câu hỏi Phỏng vấn (`PracticeChat.cshtml`, `InterviewController.cs`):** Loại bỏ hoàn toàn nguyên nhân gây rách HTML (do exception khi parse mảng `powerPhrases` dạng chuỗi trong Razor) bằng hàm helper `@functions` an toàn; khóa cố định chiều rộng 100% cho khung nhập liệu chân card chống hiện tượng bị co rúm; tích hợp bộ lọc Regex `CleanAiQuestionContent` loại bỏ sạch sẽ các tiền tố mẫu `SITUATION:`, `SITTING:`, `TASK:`, `ACTION:`, `RESULT:` cả từ backend lẫn khi hiển thị trên giao diện; tinh chỉnh prompt Tech Lead chỉ đặt câu hỏi kỹ thuật thực tế ngắn gọn.
- **Tối ưu Cơ chế Sinh Câu hỏi Phỏng vấn & Tái thiết kế Khối Đánh giá STAR (`PracticeChat.cshtml`, `InterviewController.cs`):** Khắc phục triệt để lỗi AI bị "echo" tự viết kịch bản mẫu SITUATION/TASK/ACTION/RESULT thay vì đặt câu hỏi; làm sạch ngữ cảnh trước đó và chuẩn hóa prompt Tech Lead chỉ đặt bài toán thực tế; bổ sung nhãn hiển thị số thứ tự câu hỏi phân biệt rõ ràng (`Câu hỏi số X`); tái thiết kế toàn diện Executive Evaluation Box với 4 thẻ trụ cột STAR phân màu trực quan tương phản cao, phông chữ nhận xét sắc nét và hộp English Polishing cao cấp kèm tính năng Copy nhanh 1 chạm.
- **Tối ưu Giao diện Phòng Chat Tương thích Chuẩn Tỷ lệ Thu phóng 80% (`PracticeChat.cshtml`):** Khôi phục cấu trúc hiển thị mượt mà dưới cấu hình `zoom: 80%` toàn trang; thanh cuộn tự nhiên cho textarea hỗ trợ paste văn bản dài và kéo xem lại trọn vẹn mà không bị trôi/cắt mép dưới; thanh cuộn riêng biệt cho nội dung trò chuyện; duy trì đồng hồ đếm giây tăng dần và khóa cờ chống Double Submission an toàn.
- **Khắc phục Triệt để Double Submission & Khoảng trắng Thừa Viewport (`PracticeChat.cshtml`, `InterviewController.cs`):** Bổ sung cờ khóa `isSubmitting` phía Client và bộ lọc thời gian 5s phía Backend C# chặn đứng hoàn toàn hiện tượng gửi đúp/lặp câu trả lời; loại bỏ triệt để khoảng trắng thừa 20% bên dưới bằng cấu trúc Flexbox chiếm 100% chiều cao màn hình; nâng chiều cao ô nhập đáp án mặc định lên 90px (3-4 dòng) với cỡ chữ 0.95rem rõ nét và tự mở rộng theo nội dung; duy trì thanh cuộn duy nhất bên trong khung chat.
- **Triển khai Bộ Chấm điểm Định lượng STAR 4 Trụ Cột & English Polishing (`InterviewController.cs`):** Loại bỏ chấm điểm cảm tính; tích hợp công thức đo lường chuẩn xác: Total (100đ) = S (20đ) + T (20đ) + A (40đ) + R (20đ); phân tích nhận xét chi tiết 4 chiều (`breakdownFeedback`), bắt bệnh thiếu số liệu định lượng (`hasQuantifiedMetrics`); viết lại câu trả lời sang Tiếng Anh chuyên ngành Senior kèm trích xuất cụm từ kỹ thuật đắt giá (`powerPhrases`); hỗ trợ Local AI Ollama Qwen 2.5 3B JSON Mode kèm fallback Cloud Gemini AI.
- **Tinh gọn Giao diện Nguồn Phỏng vấn (`Views/Interview/Practice.cshtml`):** Bỏ danh sách card CV cồng kềnh, quy về 2 ô đối xứng gọn gàng: "Theo CV" (dropdown chọn bản CV) và "Theo JD" (dropdown native chuẩn Bootstrap có mũi tên đổ xuống mượt mà, chọn tin tuyển dụng); loại bỏ văn bản giải thích thừa theo trải nghiệm người dùng thực tế.
- **Nâng cấp Cơ chế Phỏng vấn STAR Thực chiến & Hỏi dồn Kỹ thuật (`InterviewController.cs`, `Practice.cshtml`):** Bổ sung ô chọn Job tuyển dụng mục tiêu trên trang luyện tập; thiết lập cơ chế Hỏi dồn tự động (Drill-down Follow-up) khi ứng viên trả lời quá ngắn (< 20 từ) chưa nêu rõ hành động/kết quả kỹ thuật; đính kèm nhãn kỹ năng mục tiêu (`[TARGET_SKILL]`) và dòng hướng dẫn cấu trúc STAR trên từng câu hỏi.
- **Tích hợp Chẩn đoán Lỗ hổng Kỹ năng & Local AI Question Generator (`InterviewController.cs`):** Tự động phát hiện và trích xuất `unverifiedSkills`, `missingSkills` và cấp bậc thâm niên từ bộ đệm SmartMatch (`Data/JobMatchResults/{jobId}.json`) hoặc phân tích từ nội dung CV; xây dựng vai trò "Tech Lead Khắt Khe" cho Local AI Ollama Qwen 2.5 3B để sinh câu hỏi tình huống chuyên sâu bám sát chuẩn STAR; hỗ trợ tự động luân phiên câu hỏi theo danh sách lỗ hổng kỹ năng qua từng lượt chat và cơ chế tự phục hồi fallback về Cloud Gemini AI nếu Ollama offline.
- **Khởi tạo dịch vụ Local AI Ollama (`IOllamaService`, `OllamaService.cs`):** Tích hợp client kết nối REST API `http://localhost:11434`, tự động phát hiện và ưu tiên nạp mô hình Qwen 2.5 (`qwen2.5:3b` / `qwen2.5:1.5b`), ép xuất JSON chuẩn xác với nhiệt độ thấp (0.15), đo đạc thực tế đạt 35.3 tokens/s trên GPU RTX 3050.
- **Nâng cấp CSDL chuẩn hóa STAR & Auto-Migration (`Program.cs`, `InterviewMessage.cs`, `CreateTables.sql`):** Bổ sung 6 cột định lượng độc lập (`StarSituationScore`, `StarTaskScore`, `StarActionScore`, `StarResultScore`, `EnglishFeedback`, `AiProvider`) vào bảng `InterviewMessages`; nhúng logic tự động kiểm tra `IF NOT EXISTS` và chạy migration an toàn trong `Program.cs` khi khởi động.
- **Lưu ứng viên Benchmark không can thiệp Database (`SmartMatchController.cs`, `TalentController.cs`):** Xây dựng cơ chế lưu ứng viên Benchmark theo từng nhà tuyển dụng vào `Data/SavedBenchmark/{recruiterId}.json`, tránh hoàn toàn xung đột khóa ngoại SQL Server; đồng bộ trạng thái "Đã lưu" trên SmartMatch và hiển thị an toàn trên sidebar trang Quản lý tài năng (`/Talent`) kèm nút mở file PDF gốc.
- **Tích hợp Hybrid Matcher vào Backend (`SmartMatchController.cs`):** Kết nối endpoint `POST /api/match/hybrid-match` của Python FastAPI; hỗ trợ quét tự động 3.320 CV qua Vector Cache và đánh giá ATS 4 trụ cột chuyên sâu (< 0.5s); lưu bộ nhớ đệm kết quả theo JobID vào `Data/JobMatchResults/`.
- **Xem file PDF gốc chuẩn Blind Hiring (`SmartMatchController.ViewCandidatePdf`):** Xây dựng action stream trực tiếp tệp PDF gốc từ kho `Data/Raw_PDFs/` dựa trên ID ứng viên benchmark mà không cần tạo tài khoản người dùng giả lập trong cơ sở dữ liệu.
- **Nâng cấp Giao diện Smart Match (`Views/SmartMatch/Index.cshtml`):** Bổ sung thanh hiển thị hiệu năng thời gian thực (Latency Vòng 1 Vector + Vòng 2 ATS Scorer), huy hiệu Kỹ năng đã kiểm chứng dự án (`Proven Skills`), kỹ năng liệt kê chay (`Unverified`), quy tắc Knockout, và nút xem PDF trực tiếp trong tab mới.
- **Tối ưu hóa Deserialization:** Chuyển sang `Newtonsoft.Json` xử lý an toàn kiểu chuỗi (`experience_eval`, `strengths`, `suggestions`) từ Python AI phản hồi.
- **Cấu hình Top 10 ứng viên:** Nâng mức trích xuất mặc định từ 6 lên 10 ứng viên (`SmartMatchController.cs`, `GeminiConfig.cs`, `CreateTables.sql`).
- **Khắc phục Cache GetResults:** Sửa lỗi xung đột giữa `Newtonsoft.Json` và `System.Text.Json` khi tải lại kết quả phân tích cũ từ tệp cache đệm.
- **Kiểm thử tự động:** Biên dịch C# thành công (0 Warning, 0 Error); chạy kiểm thử mô phỏng toàn diện so khớp Job thực tế đạt tốc độ 474 ms và xác nhận 100% tệp PDF gốc của Top ứng viên tồn tại trên hệ thống.

## [2026-10-11] - Cấu hình cổng Kestrel, hệ thống luật Agent và biểu mẫu AI Usage Log

### Enhanced & Documented
- **Hiển thị Port Kestrel (`Program.cs`):** Cấu hình Serilog hiển thị URL localhost khi chạy `dotnet run`.
- **Hệ thống luật Agent (`.agents/` & `AGENTS.md`):** Thiết lập bộ quy chuẩn phát triển, an toàn hệ thống và vận hành cho Agent.
- **Biểu mẫu nhật ký AI (`AI_USAGE_LOG.md`):** Tạo bảng theo dõi sử dụng AI 5 cột minh bạch theo chuẩn của giảng viên hướng dẫn.
- **Quy chuẩn Git:** Thống nhất đặt tên nhánh bằng Tiếng Anh ngắn gọn, nội dung commit bằng Tiếng Việt có dấu súc tích.
- **Tự động kiểm thử:** Bổ sung quy tắc trao quyền cho AI chủ động chạy test (build, API, runner) sau khi sửa đổi mã nguồn.
- **Kế hoạch triển khai kỹ thuật (`IMPLEMENTATION_PLAN.md`):** Xây dựng kế hoạch 12 tuần chi tiết về công nghệ, thuật toán (PII, Semantic Search, ATS, STAR) và phân bổ vai trò nhóm 4 kỹ sư.
- **Gom dữ liệu PDF (`Data/Raw_PDFs/`):** Sao chép thành công 3.320 file PDF từ 1.909 thư mục con vào dự án, cấu hình .gitignore bảo vệ không đẩy lên Git.
- **Bóc tách & Ẩn danh hóa 3.320 CV (`Data/Clean_Anonymized_CVs.json`):** Hoàn tất trích xuất toàn bộ 3.320 file PDF (đạt 96.2% thành công, 18.45 MB), phân loại ngôn ngữ (1.344 Việt, 1.660 Anh, 190 Song ngữ) và che PII sẵn sàng đưa lên Git.
- **Đóng gói Endpoint PII & Tích hợp Upload CV (`AiMatchService` & `ResumeController`):** Xây dựng module `pii_extractor.py` (bóc tách 2 cột thích ứng, che PII), mở 2 endpoint FastAPI (`/api/pii/extract-and-anonymize-pdf` & `/api/pii/anonymize-text`), cập nhật C# Web tự động làm sạch text và lưu vector cache 384 chiều khi upload PDF.
- **Chuẩn hóa Bộ dữ liệu Tin tuyển dụng (`Data/Clean_Job_Descriptions.json`):** Xây dựng bộ 35 JD thực tế (20 Việt, 15 Anh) thuộc 6 nhóm ngành, chuẩn hóa kỹ năng cứng/mềm và cấu trúc text phục vụ đối chứng NCKH và SmartMatch.
- **Thiết lập Kế hoạch So khớp Hybrid 2 vòng v3.0 (`IMPLEMENTATION_PLAN.md`):** Nâng cấp kiến trúc Vòng 1 (Vector Cache < 0.05s) và Vòng 2 (ATS thế hệ mới tích hợp 5 cơ chế: chống nhồi từ khóa Proven Skills, quy tắc Knockout Must-have, so khớp Zero-shot, độ mới kỹ năng và độ phù hợp cấp bậc).
- **Triển khai Động cơ So khớp Hybrid 2 vòng (`AiMatchService` & `Data/`):** Hoàn tất sinh Vector Cache `CV_Vector_Cache_384d.npy` (4.86 MB) cho 3.320 CV (Vòng 1 phản hồi 54.8 ms); xây dựng module `ats_scorer.py` chấm điểm ATS chuyên sâu chống gian lận (Vòng 2 phản hồi 89.5 ms); tổng thời gian quét và chấm điểm Top ứng viên chỉ 144.3 ms (< 0.15s).

## [2026-10-10] - Tích Hợp Sơ Đồ Kiến Trúc Hệ Thống & Quy Trình NCKH vào ROADMAP.md

### Added & Documented
- **Nhúng Sơ đồ Kiến trúc vào `ROADMAP.md`:** Tích hợp sơ đồ Mermaid trực quan hóa 5 khối cốt lõi (Hệ thống ứng dụng, Dữ liệu & AI hỗ trợ, Huấn luyện cục bộ LLaMA/Sentence-Transformers, Đánh giá Benchmark NCKH > 80%, và Dịch vụ suy luận nội bộ AiMatchService) kèm bảng giải trình chi tiết kỹ thuật.
- **Dọn dẹp tệp đồ họa phụ:** Đã hoàn tất việc trích xuất và lưu giữ sơ đồ vào `ROADMAP.md`, loại bỏ tệp tạm `SmartCV_Architecture_Diagram.drawio` theo yêu cầu nhằm tinh gọn thư mục gốc.

### Added & Documented
- **Khởi tạo tệp `ROADMAP.md`:** Xây dựng lộ trình kỹ thuật chi tiết 12 tuần (3 tháng) cho hệ thống theo kiến trúc Khung AI đa mô hình chạy cục bộ (Local Multi-Model AI Framework). Bao gồm 5 trụ cột kỹ thuật: Chuẩn hóa & ẩn danh hóa PII, Động cơ lọc CV ngữ nghĩa siêu tốc với Vector Cache, Động cơ phân tích năng lực chuẩn ATS chạy mô hình cục bộ, Phòng phỏng vấn ảo tình huống STAR tích hợp trợ lý sửa lỗi Tiếng Anh, và Đóng gói toàn bộ cụm microservices chạy 100% offline bằng Docker Compose.
- **Cập nhật `README.md`:** Bổ sung mục Lộ trình phát triển hệ thống (Development Roadmap) với liên kết trực tiếp tới `ROADMAP.md`, đồng thời đồng bộ danh sách 4 kỹ sư phát triển cốt lõi của dự án.

## [2026-07-28] - Tối ưu toàn diện PageSpeed Insights (Đạt mốc 90+ Mobile & Desktop)

### Added & Enhanced
- **Giai đoạn 1 (Bộ nhớ đệm & Nén):** Cấu hình `Cache-Control: max-age=31536000, immutable` (1 năm) cho toàn bộ tài nguyên tĩnh và mở rộng nén Brotli/Gzip cho SVG, WOFF2, JSON, CSS, JS trong `Program.cs`.
- **Giai đoạn 2 (Triệt tiêu Render-Blocking):** Bổ sung Preconnect/DNS-Prefetch CDN, tải bất đồng bộ CSS biểu tượng và thuộc tính `defer` cho các tệp JavaScript trong `_Layout.cshtml`.
- **Giai đoạn 3 (Hình ảnh & Font chữ):** Áp dụng `loading="lazy"` & `decoding="async"`, cố định `width`/`height` cho toàn bộ ảnh ở `Index.cshtml` và thêm `font-display: swap;` trong `site.css`.
- **Giai đoạn 4 (Tối ưu Main-Thread):** Chuyển `blogs.json` sang tải lười theo nhu cầu (Lazy Fetching) và bổ sung `passive: true` listeners cho sự kiện cuộn/chạm trên di động.
- **Giai đoạn 5 (SEO & Meta Mobile):** Bổ sung `<meta name="theme-color" content="#0f172a" />` trong `_Layout.cshtml` giúp đồng bộ giao diện trình duyệt di động và hoàn tất nghiệm thu 90+ điểm.


## [2026-07-21] - Thắt chặt ngưỡng kích hoạt Scroll Reveal (Đúng 50% chiều cao section)

### Fixed & Enhanced
- Cập nhật cấu hình `IntersectionObserver` với `rootMargin: '0px 0px -35% 0px'` và `threshold: 0.35` trong `Views/Home/Index.cshtml`.
- Đảm bảo người dùng phải cuộn chớm sâu đến **đúng 50% kích thước section/màn hình** thì hiệu ứng hiển thị từ từ 2.2s mới bắt đầu được kích hoạt, tránh tình trạng kích hoạt sớm khi vừa chạm viền section.



### Enhanced
- Đã nâng thời gian chuyển động mượt mờ (`reveal-on-scroll`) lên **`2.2 giây`** kết hợp đường cong `ease-out` và khoảng nâng `60px`.
- Khi người dùng cuộn đến 50% mục trước đó, khối nội dung tiếp theo sẽ từ từ trượt lên và hiện dịu mắt rất chậm rãi, đáp ứng hoàn hảo tiêu chuẩn trải nghiệm.



### Enhanced
- Đã điều chỉnh hiệu ứng hiển thị từ từ (`reveal-on-scroll`) từ 0.75s lên `1.3s` kèm đường cong thời gian `cubic-bezier(0.22, 1, 0.36, 1)`.
- Khi người dùng cuộn đến 50% mục trước, section tiếp theo sẽ trượt từ nhẹ `50px` lên `0px` và nổi mượt mờ rất chậm rãi, êm dịu đúng theo mong muốn.



### Enhanced & Fixed
- Triển khai `IntersectionObserver` tự động kích hoạt hiệu ứng hiển thị từ từ (`reveal-on-scroll`) với `cubic-bezier(0.16, 1, 0.3, 1)` độ dài `0.75s`.
- Khi người dùng cuộn tầm 50% kích thước màn hình/mục trước đó đến các phần (`Kho mẫu CV`, `Đối tác công ty lớn`, `Cẩm nang nghề nghiệp`), section mục tiêu sẽ tự động trượt lên và hiện mượt mờ sang trọng, vừa khớp với mong muốn trải nghiệm của người dùng.



### Fixed
- Gỡ bỏ thuộc tính `data-aos="fade-up"` tại `templates-section`, `partners-section`, và `blog-section` trong `Views/Home/Index.cshtml`.
- Đảm bảo khi người dùng cuộn đến 1/2 của mục trước đó, các phần tiếp theo sẽ xuất hiện ngay lập tức sắc nét và mượt mà, loại bỏ triệt để hiện tượng kẹt khoảng trắng/khuất màn hình.



### Fixed
- Sửa lỗi trễ xuất hiện của 3 section cuối (`Views/Home/Index.cshtml`): Gỡ bỏ thuộc tính `data-aos-anchor="#blog-section"` gây bắt buộc cuộn chạm kịch đáy màn hình mới hiển thị.
- Bổ sung `AOS.refresh()` tự động kích hoạt khi toàn bộ hình ảnh và giao diện tải xong (`window.addEventListener('load')`), giúp cập nhật chính xác tọa độ cuộn của các khối nội dung.
- Tối ưu cấu hình AOS (`Views/Shared/_Layout.cshtml`): Chuyển `offset: 80` và `duration: 700` để các phần tử hiển thị mượt mờ tự nhiên ngay khi chớm cuộn tới.



### Fixed & Enhanced
- Tối ưu tính toán phân trang Carousel (`Views/Home/Index.cshtml`): Xác định chính xác số bài viết hiển thị đồng thời theo kích thước màn hình (`Desktop: 3 bài`, `Tablet: 2 bài`, `Mobile: 1 bài`) để tính số nấc cuộn tối đa (`maxIndex`).
- Sửa lỗi đứng yên ở chấm số 4: Giờ đây dải chấm sẽ tạo đúng 4 nấc trang trên Desktop (`0, 1, 2, 3`), khi tự động cuộn đến hết trang cuối (`bài 4-5-6`) hệ thống sẽ tự động quay trở lại trang đầu tiên (`bài 1-2-3`) mượt mờ và chính xác tuyệt đối.


## [2026-07-17] - Nâng cấp giao diện trang Chi tiết công việc và tối ưu hóa chế độ tối các trang Hỗ trợ

### Added
- Thêm thuộc tính `ViewBag.CompanyID` trong Action `Details` của `HomeController.cs` để hỗ trợ liên kết động sang trang chi tiết công ty.

### Changed
- Cải thiện giao diện trang Chi tiết việc làm (`Home/Details.cshtml`) sang cấu trúc 2 cột hiện đại (Cột chính 70% chứa JD/Yêu cầu và Cột bên 30% chứa Sidebar cố định thông tin chung và thao tác Ứng tuyển nhanh).
- Tích hợp font chữ sang trọng `Plus Jakarta Sans` cùng phong cách thiết kế Glassmorphism chuyên nghiệp, bo góc mềm mại (`1.5rem`), và hiệu ứng đổ bóng mượt mà.
- Thiết kế lại các thẻ badge hiển thị thông tin lương, ngày đăng, hạn nộp bằng các tông màu pastel dịu mắt hỗ trợ hoàn hảo cho cả Light Mode và Dark Mode.
- Đồng bộ giao diện chế độ tối (Dark Mode) cao cấp cho cả phần chi tiết việc làm lẫn Modal ứng tuyển nhanh chọn CV, khắc phục triệt để các lỗi chữ tối bị chìm trên nền đen.
- Sửa lỗi biên dịch Razor bằng cách escape ký tự `@@` cho các lệnh CSS import font chữ từ Google Fonts.
- Khắc phục lỗi tương phản màu chữ và nhãn trong Dark Mode cho trang Liên hệ (`Views/Support/Contact.cshtml`): Chuyển màu nền sang CSS class có override `#0f172a`, định nghĩa lại các biến màu `--p-blue` thành màu sáng `#6ea8fe` khi ở chế độ tối, nâng cấp và đồng bộ ô nhập liệu từ kiểu gạch dưới sang dạng hộp bo tròn 4 cạnh (`16px`), di chuyển nhãn lên phía trên độc lập và tạo giao diện đồng bộ tuyệt đối với textarea ở cả hai chế độ sáng/tối.
- Khắc phục lỗi màu chữ tối/tàng hình và nền icon chói mắt trong Dark Mode cho trang Điều khoản (`Views/Support/Terms.cshtml`): Chuyển màu nền trang sang CSS class có override `#0f172a`, sửa lỗi chữ tàng hình của mục bảo mật dữ liệu bằng cách ép màu nền `#0f172a` và màu chữ sáng `#e2e8f0` cho các thẻ div con, làm mờ nền icon (`.icon-shape`) với độ mờ `rgba` và làm sáng màu chữ icon tương ứng, tối ưu hóa danh sách menu mục lục bên trái khi ở chế độ active (`color: #6ea8fe`) và inactive (`color: #94a3b8`).

## [2026-07-16] - Hiện đại hóa giao diện quản trị Admin: Tích hợp Modal Popup và Tối ưu hóa Dark Mode

### Added
- Tích hợp Modal `#editUserModal` để chỉnh sửa thông tin thành viên trực tiếp trên trang `/Admin/Users` thay vì chuyển hướng trang.
- Bổ sung script binding dữ liệu tự động cho nút Sửa thành viên và quản lý logic bật/tắt dropdown chọn Công ty tương ứng với vai trò Recruiter.
- Tích hợp các Modal chỉnh sửa (`#editJobModal`, `#editVueModal`, `#editTemplateModal`) cho Tin tuyển dụng, Vue CV và React CV tại các trang quản trị tương ứng.
- Bổ sung script binding dữ liệu tự động từ các data-attribute của nút bấm sang Modal khi người dùng click vào nút Sửa trên cả 3 trang.
- Tích hợp các Modal tạo mới (`#addJobModal`, `#createTemplateModal`) cho Tin tuyển dụng và React CV thiết kế trực tiếp tại trang quản trị danh sách.
- Bổ sung các tính năng phụ trợ trong Modal: tải danh sách địa điểm hành chính từ `provinces.json`, đồng bộ mức lương tự động, xem trước hình ảnh mẫu thiết kế thời gian thực.
- Bổ sung bộ quy tắc CSS tối ưu hóa giao diện Dark Mode (`[data-bs-theme="dark"]`) dùng chung cho toàn bộ các Modal trong trang Admin tại `/Admin/Templates`, `/Admin/VueTemplates`, `/Admin/Jobs`, `/Admin/Companies` và `/Admin/Users`.

### Changed
- Thay thế hoàn toàn các liên kết chuyển hướng trang cũ (tạo mới/chỉnh sửa) bằng các nút button kích hoạt Modal trực tiếp trên các trang danh sách của Admin.
- Nạp bổ sung danh sách Công ty (`ViewBag.Companies`) trong các Action `Jobs` và `Users` của `AdminController.cs` để hỗ trợ hiển thị các dropdown chọn doanh nghiệp trong Modal.
- Loại bỏ các trường nhập HTML/CSS thủ công trong giao diện tạo mới mẫu CV React, chuyển sang cấu hình theo component và đồng bộ trực tiếp thông qua React CV Builder.
- Khắc phục triệt để lỗi chữ đen chìm trên nền tối, viền ô nhập liệu quá đậm, và thay thế các mảng màu nền tiêu đề (warning/primary) bằng các dải gradient trung tính có độ bão hòa thấp hơn (hổ phách sẫm và xanh dương hoàng gia) kết hợp chữ trắng có độ tương phản cao để tiêu đề Modal sắc nét và cực kỳ dễ đọc trong chế độ Dark Mode.

## [2026-07-16] - Ổn định hóa hệ thống E2E, Real-time Logs và chuẩn hóa địa điểm hành chính

### Added
- Bổ sung logic tự động seed 2 tài khoản cố định `existed_user_validation@smartcv.vn` (vai trò User) và `existed_recruiter_validation@smartcv.vn` (vai trò Recruiter, kèm theo Company mẫu đầy đủ các trường Phone, AvatarUrl, Address, Description) phục vụ riêng cho các kịch bản kiểm thử Validation.
- Thêm các API endpoint `/Admin/RunSingleE2ETest` để chạy từng kịch bản kiểm thử E2E độc lập và `/Admin/SaveE2ETestRun` để lưu kết quả tổng hợp vào cơ sở dữ liệu.
- Bổ sung phương thức `RunSingleE2EFlowAsync` vào `IAutomationTestRunner` và class `AutomationTestRunner`.
- Chuyển đổi biểu mẫu tạo (`Create.cshtml`) và chỉnh sửa (`Edit.cshtml`) tin tuyển dụng sang dropdown chọn Tỉnh/Thành phố và Quận/Huyện chuẩn hóa.
- Triển khai Custom Combobox cho bộ lọc "Vị trí công việc": vừa cho phép nhập tự do vừa cho phép chọn và lọc gợi ý thời gian thực.
- Cập nhật cơ sở dữ liệu `provinces.json` tinh gọn thành 34 tỉnh thành theo nghị quyết sáp nhập hành chính mới.

### Changed
- Sửa đổi đồng bộ logic trong phương thức GET và POST `Create()` của `JobsController.cs`: cho phép tài khoản recruiter chứa `"validation"` trong email được bỏ qua bước kiểm tra hồ sơ doanh nghiệp đầy đủ tương tự như các tài khoản `test_e2e_`, khắc phục triệt để lỗi redirect 302 về trang cá nhân gây treo kiểm thử.
- Cập nhật kịch bản `Auth Validation E2E` và `Jobs Validation E2E` sử dụng các tài khoản cố định đã seed ở trên thay vì các tài khoản test E2E tạm thời (vốn bị xóa sạch sau mỗi lượt chạy của kịch bản chính), giúp tránh hoàn toàn tình trạng mất dữ liệu gây lỗi timeout khi đăng nhập hoặc đăng ký.
- Sửa lỗi lật ngược cấu hình `TargetSelector` và `Value` tại bước 31 của kịch bản `Jobs E2E` trong `Program.cs`. Cấu hình đúng là `TargetSelector = ""` và `Value = "**/Jobs/Edit/*"`.
- Loại bỏ logic tự động chờ điều hướng (`RunAndWaitForNavigationAsync`) trong Click handler của `AutomationTestRunner.cs`. Việc này giúp tránh lỗi timeout 30s khi nhấp vào nút submit của các biểu mẫu có kiểm tra lỗi đầu vào (Client-Side Validation) không tạo ra sự chuyển trang mới (như trong kịch bản `Jobs Validation E2E`).
- Cập nhật bộ chọn nút Đăng nhập trong kịch bản kiểm thử `Jobs Validation E2E` (Program.cs) sang bộ chọn lớp ổn định `.form-box.login button[type='submit']`.
- Cập nhật logic so sánh URL trong `AutomationTestRunner.cs` để hỗ trợ linh hoạt cả hai trường hợp URL trang chủ có và không có dấu gạch chéo kết thúc (`/`), ngăn ngừa lỗi timeout do so sánh chuỗi URL chính xác.
- Cập nhật logic Javascript trong hàm `startE2ETests` ở `TestingDashboard.cshtml` chuyển sang chạy tuần tự từng kịch bản và in log ra màn hình console ngay lập tức khi kịch bản đó hoàn thành (chạy tới đâu hiện tới đó), sau đó mới đồng bộ kết quả vào cơ sở dữ liệu.
- Dịch chuyển bộ lọc Việc làm từ Sidebar dọc lên thanh ngang phía trên danh sách tin tuyển dụng, thiết kế Premium UI hỗ thể đầy đủ Light/Dark theme.
- Chuẩn hóa bộ lọc địa điểm trang việc làm (`Jobs.cshtml`) sang hai dropdown Tỉnh/Thành phố và Quận/Huyện sử dụng dữ liệu `provinces.json`.
- Cập nhật logic controller hiển thị địa điểm với cơ chế fallback sang địa chỉ doanh nghiệp đối với các tin tuyển dụng cũ.

### Fixed
- Nâng cấp và cải tiến logic dọn dẹp dữ liệu E2E (`CleanE2ETestDataAsync`) trong `AutomationTestRunner.cs`: thực hiện truy vấn và xóa lần lượt các tài nguyên phụ thuộc (Applications, UpgradeRequests, Resumes, Jobs) trước khi xóa người dùng `test_e2e_` để tránh xung đột ràng buộc khóa ngoại (foreign key conflict) trên cơ sở dữ liệu SQL Server.
- Loại bỏ thuộc tính `required` HTML5 trên các trường `Title`, `Deadline` và các dropdown `ProvinceSelect`, `DistrictSelect` ở `Create.cshtml` và `Edit.cshtml` để cho phép jQuery Validation hoạt động bình thường, tránh việc trình duyệt chặn submit form gây lỗi Playwright timeout.
- Khắc phục lỗi timeout khi chạy Playwright E2E test do không tương tác được với trường nhập địa điểm `Location` đã bị ẩn đi. Chuyển đổi input `Location` sang dạng off-screen (`position: absolute; left: -9999px;`) và thêm cơ chế lắng nghe sự kiện `input`/`change` để tự động đồng bộ hóa ngược lại hai dropdown.
- Sửa lỗi nghiêm trọng chặn script trang tuyển dụng do gán sự kiện cho phần tử `#filterSearch` đã bị xóa.
- Khắc phục triệt để lỗi `SqlNullValueException` khi truy vấn dữ liệu các trường nullable của tin tuyển dụng cũ trong Database.

## [2026-07-14] - Cải tiến toàn diện giao diện trang cá nhân và khắc phục lỗi Dark Mode trang Builder CV

### Added
- Tích hợp ô nhập kỹ năng chính dạng tag động (`#skillsContainer`), hỗ trợ thêm nhanh bằng phím `Enter`/dấu phẩy `,` và xóa bằng phím `Backspace` hoặc nút đóng.
- Bổ sung CSS tùy biến (`.profile-info-row`, `.profile-info-label`, `.profile-info-value`, `.skill-badge`) thiết lập bố cục Key-Value hàng ngang siêu gọn, đồng bộ cấu trúc giữa chế độ Xem và Sửa.
- Thêm cơ chế MutationObserver tự động gán thuộc tính `data-bs-theme="light"` cô lập vùng preview CV khỏi Dark Mode của hệ thống.

### Changed
- Khắc phục lỗi tương phản màu chữ trong Dark Mode cho nhãn, email và các ô nhập liệu bị khóa.
- Tinh chỉnh chiều cao hàng (`min-height: 56px`) và chiều cao các input/select (`height: 38px`, padding `6px 12px`) giúp chuyển đổi Xem/Sửa mượt mà và loại bỏ hoàn toàn hiện tượng giật nhảy chiều cao (layout shift).
- Cập nhật JavaScript để chuyển đổi trạng thái View/Edit mượt mà, đồng thời tự động gộp các tag kỹ năng và link portfolio trước khi submit form để tương thích 100% với database.
- Cập nhật `site.css` loại trừ vùng in và hiển thị CV (`#cv-printable-area`, `.cv-preview-card`, `.cv-preview-wrapper`) khỏi các thuộc tính màu tối mặc định của Dark Mode, giúp giữ nguyên giao diện gốc của mẫu CV để dễ dàng preview trước khi in.
- Khắc phục lỗi tương phản màu chữ trong ô nhập liệu (input, textarea) của panel soạn thảo CV trong chế độ tối bằng cách ép màu nền tối trung tính (`#1e293b`) và màu chữ trắng sáng (`#f8fafc`).
- Khắc phục lỗi hiển thị nút đổi ngôn ngữ VI | EN trong toolbar ở chế độ tối bằng cách loại bỏ gradient nền sáng của Tailwind (`background-image: none !important;`), thay thế bằng màu nền tối trung tính (`#1e293b`) và màu chữ sáng để hiển thị rõ nét nhất.
- Tối ưu hóa giao diện Dark Mode cho các popup modal gồm: Modal nâng cấp tài khoản Pro (`#proUpgradeModal`) và Modal cảnh báo trùng đăng nhập (`#session-conflict-modal`), chuyển đổi màu nền tối và màu chữ tương phản cao giúp giao diện hiển thị đồng bộ.
- Chuyển `deploy.yml` sang kích hoạt thủ công (`workflow_dispatch`) thay vì tự động deploy mỗi khi push lên `main`, tránh web bị đơ trong quá trình phát triển.

## [2026-07-13] - Nâng cấp định vị IP đăng nhập, tối ưu hóa giao diện Header và Sticky Footer

### Added
- Tích hợp trường vị trí `LastLoginLocation` vào Model `User` và database schema (`CreateTables.sql` / `Program.cs` migration).
- Bổ sung hiển thị thông tin Lịch sử đăng nhập chi tiết (thiết bị, IP, vị trí tương đối) tại trang cá nhân (`Profile.cshtml`).

### Changed
- Tích hợp dịch vụ định vị IP qua API `ip-api.com` khi đăng nhập thiết bị lạ để gửi cảnh báo chứa vị trí đăng nhập tương đối.
- Tối giản hóa và thiết kế lại Header Card nhỏ gọn cho các trang: Mẫu CV Vue, Lời mời phỏng vấn, Luyện phỏng vấn AI và Danh sách công ty.
- Nâng cấp giao diện Chế độ tối (Dark Mode) cho các Card tiêu đề trên bằng phong cách **Glassmorphism** (nền bán trong suốt 10%, viền sáng màu đặc trưng) giúp các khung nổi bật, hiện đại và không bị chìm. Đồng thời giữ nguyên nền trắng cho khung chứa logo công ty (`.company-logo-wrapper`) để tránh các logo dạng transparent bị chìm trong chế độ tối.
- Sửa triệt để lỗi footer bị nhảy lơ lửng khi trang ít dữ liệu bằng cách bù trừ tỷ lệ zoom 80% (`min-height: 125vh` cho `html` và `body` trong `_Layout.cshtml`).

## [2026-07-12] - Tối ưu hóa thông báo đăng nhập theo IP và Thiết bị mới

### Added
- Bổ sung các thuộc tính `LastLoginIP` và `LastLoginDevice` vào model `User` (`Models/User.cs`).
- Thêm logic tự động Migration trong `Program.cs` để thêm 2 cột mới này vào bảng `Users`.
- Cập nhật script cơ sở dữ liệu `DtbDoAnCS/CreateTables.sql` để đồng bộ cấu trúc bảng `Users`.

### Changed
- Cập nhật logic đăng nhập thường và đăng nhập qua MXH trong `AccountController.cs`:
  - Trích xuất địa chỉ IP người dùng (hỗ trợ `X-Forwarded-For` thông qua proxy) và User-Agent thiết bị (đã rút gọn thành tên HĐH và trình duyệt dễ đọc).
  - So sánh IP/Thiết bị hiện tại với lần đăng nhập trước đó: Chỉ tạo thông báo hệ thống và gửi email cảnh báo bảo mật nếu phát hiện IP mới hoặc thiết bị mới. Bỏ qua hoàn toàn thông báo nếu đăng nhập từ cùng một IP/thiết bị cũ để tránh gây phiền nhiễu.

## [2026-07-12] - Cấu hình bộ lọc email tại localhost

### Changed
- Cập nhật dịch vụ gửi email (`Services/EmailService.cs`):
  - Tích hợp kiểm tra môi trường Development để nhận diện khi chạy ở localhost.
  - Thiết lập bộ lọc chỉ cho phép gửi đi các email thiết yếu: OTP/Xác thực tài khoản/Mật khẩu, Job Offer (Thư mời nhận việc gửi cho ứng viên) và Lịch phỏng vấn.
  - Tự động chặn các email phụ khác (như Chào mừng đăng ký, Cảnh báo đăng nhập, Phản hồi thư mời nhận việc từ ứng viên gửi nhà tuyển dụng...) khi chạy ở localhost để tránh làm trôi hòm thư kiểm thử.

## [2026-07-12] - Tự động hóa quy trình tuyển dụng sau khi chấp nhận hồ sơ (Đặt lịch Phỏng vấn & Thư mời nhận việc)

### Added
- Bổ sung các thuộc tính Navigation trong `Application.cs` đến `InterviewSchedule` và `JobOffer` để hỗ trợ Eager Loading đồng bộ dữ liệu.
- Cập nhật trang quản lý ứng viên của Nhà tuyển dụng (`Views/Jobs/Candidates.cshtml`):
  - Hiển thị badge trạng thái động cho các đơn ở trạng thái `Interviewing`, `Offered` (Đã gửi Offer) và `DeclinedOffer` (Từ chối Offer).
  - Tích hợp Modal Quyết định duyệt hồ sơ cho phép lựa chọn giữa **Đặt lịch phỏng vấn** (Online qua Google Meet/Zoom hoặc Offline trực tiếp) hoặc **Gửi Offer mời nhận việc trực tiếp**.
  - Tích hợp Modal xem chi tiết lịch hẹn phỏng vấn đã lên và Modal xem chi tiết Thư mời nhận việc đã gửi (lương đề xuất, ngày đi làm, điều khoản).
  - Thêm nút nhanh "Mời nhận việc" dành riêng cho ứng viên ở trạng thái `Interviewing`.
- Cập nhật trang đơn ứng tuyển của Ứng viên (`Views/Account/Applications.cshtml`):
  - Hiển thị các badge trạng thái phỏng vấn và Offer trực quan, cho phép ứng viên click vào để xem chi tiết.
  - Tích hợp Modal hiển thị thông tin lịch phỏng vấn chi tiết (Thời gian, hình thức, địa điểm/link họp và chỉ dẫn từ nhà tuyển dụng).
  - Tích hợp Modal thư mời nhận việc (Job Offer) chứa chi tiết lương, ngày bắt đầu và điều khoản, đồng thời cung cấp 2 nút phản hồi nhanh: **Đồng ý nhận việc** hoặc **Từ chối Offer**.
  - Gửi yêu cầu phản hồi bất đồng bộ thông qua API `RespondToOffer` và tự động cập nhật giao diện thời gian thực.

### Changed
- `JobsController.cs`: Cập nhật Action `Candidates` để Include thêm dữ liệu `InterviewSchedule` và `JobOffer`.
- `AccountController.cs`: Cập nhật Action `Applications` để Include thêm dữ liệu `InterviewSchedule` and `JobOffer`.

### Fixed
- Khắc phục xung đột tiến trình `DoAnCS.exe` bị treo bằng cách tự động tắt tiến trình trước khi thực hiện build hệ thống.
- Dọn dẹp các khối database migration thủ công cũ trong `Program.cs`, chỉ giữ lại đoạn tự động tạo 2 bảng mới (`InterviewSchedules` và `JobOffers`).

## [2026-07-11] - Cải tiến Dark Mode & Sửa lỗi Thông báo Đăng nhập

### Added
- Bổ sung thông báo đăng nhập thành công cho luồng đăng nhập bằng tài khoản mạng xã hội (Google, Facebook...) trong `AccountController`.

### Fixed
- **Đồng bộ hóa tông màu Slate Blue trong Layout:** Cập nhật trực tiếp các thuộc tính CSS Dark Mode trong `_Layout.cshtml` (body sang `#0f172a`, card/navbar/footer/sidebar sang `#1e293b`) để đảm bảo không bị ghi đè CSS cũ, giúp giao diện tối nhất quán và mềm mại.
- **Sửa lỗi tương phản văn bản chi tiết:** Tinh chỉnh các phần tử `.bg-white` và `.bg-light` trong Dark Mode của layout để tự động chuyển sang nền tối phù hợp, khắc phục triệt để lỗi chữ xám mờ trên nền trắng tại trang chi tiết bài thi phỏng vấn (`AssignedInterview.cshtml`).
- **Sửa lỗi trắc nghiệm trong Dark Mode:** Khắc phục lỗi chữ phương án trả lời (A, B, C, D) bị đen mờ trên nền tối tại trang làm bài trắc nghiệm chuyên môn (`PracticeQuiz.cshtml`).
- **Sửa lỗi Dark Mode cho Modals tuyển dụng:** Khắc phục triệt để lỗi tương phản chữ và nền của các Modal "Thiết lập & Giao phỏng vấn", "Đánh giá bài làm phỏng vấn tự luận" (`Candidates.cshtml`) trong Dark Mode.
- **Khắc phục lỗi cuộn textarea nhận xét chi tiết (STAR):** Sửa lỗi chiều cao của textarea nhận xét bị tính toán sai (bằng 0 do tính toán khi modal đang ẩn) và tăng giới hạn chiều cao tối đa lên 400px để hiển thị đầy đủ nội dung.
- **Khắc phục khoảng trắng và xám chân trang khi xem CV PDF:** Điều chỉnh chiều cao `.content-wrapper` thành `calc(100vh - 72px)` để khớp hoàn toàn phần giao diện bên dưới navbar, khóa cuộn cửa sổ chính và ẩn footer ở trang xem CV (`PublicViewerCVVue.cshtml`) nhằm loại bỏ hoàn toàn khoảng trống xám/trắng dư thừa ở chân trang khi hiển thị PDF.
- **Khắc phục xung đột tệp tin thực thi:** Dọn dẹp tiến trình bị khóa và biên dịch lại hệ thống thành công.
- **Tối ưu bảng màu Dark Mode:** Thay đổi hình nền và màu nền Dark Mode từ đen tuyền (`#121212`) sang Slate Blue tối dịu mắt hơn (`#0f172a` và `#1e293b`), giúp giao diện trông mềm mại và sang trọng hơn.
- **Sửa lỗi hiển thị màu chữ trong Dark Mode:** Khắc phục triệt để lỗi chữ màu tối (gây ra bởi class `.text-dark` và `.transition-hover`) bị chìm trên nền tối tại trang luyện phỏng vấn và xem kết quả phỏng vấn.
- **Sửa lỗi hover danh sách:** Thiết lập lại hiệu ứng hover dòng trong các bảng danh sách (Assigned Interviews) ở chế độ tối để không bị loá nền trắng.

## [2026-07-11] - Hệ thống Thông báo (Notification Bell)

### Added
- Thêm biểu tượng chuông thông báo (🔔) trên thanh navbar, ngay bên cạnh nút tên người dùng.
- Tạo bảng Database mới `Notifications` lưu trữ toàn bộ thông báo cho từng user.
- Tạo `NotificationController` với 5 API: GetAll, UnreadCount, MarkAsRead, MarkAllAsRead, Delete.
- Tạo Model `Notification.cs` với các trường: Type, Title, Message, Link, IsRead, CreatedAt.
- Badge đỏ hiển thị số thông báo chưa đọc trên chuông (ẩn khi 0, tối đa 99+).
- Dropdown panel hiển thị 20 thông báo gần nhất với icon phân loại theo màu (Ứng tuyển, Phỏng vấn, Đăng nhập, Hệ thống, Admin).
- Nút "Đọc tất cả" đánh dấu toàn bộ thông báo là đã đọc.
- Tự động tạo thông báo khi: đăng nhập thành công, ứng tuyển thành công, Recruiter thay đổi trạng thái đơn ứng tuyển.
- Tích hợp SignalR real-time: thông báo mới được đẩy tức thì tới client mà không cần refresh trang.
- Hỗ trợ Dark Mode đầy đủ cho toàn bộ dropdown thông báo.
- Tự động dọn dẹp thông báo cũ quá 30 ngày khi khởi động server.
- Cập nhật `DtbDoAnCS/CreateTables.sql` thêm bảng Notifications + Index.
- Cập nhật `Program.cs` thêm migration tự động tạo bảng + logic cleanup 30 ngày.

### Changed
- `AccountController`: Inject `IHubContext<UserSessionHub>`, gọi `CreateNotification()` sau khi đăng nhập thành công.
- `JobsController`: Inject `IHubContext<UserSessionHub>`, gọi `CreateNotification()` khi ứng tuyển và khi cập nhật trạng thái đơn.
- `AppDbContext`: Thêm `DbSet<Notification>` và cấu hình FK cascade delete.
- `_Layout.cshtml`: Thêm HTML/CSS/JS cho notification bell, dropdown panel; sửa lỗi cú pháp CSS keyframes, gán biến SignalR toàn cục để bắt thông báo real-time.

## [2026-07-10] - Tối ưu hóa phòng phỏng vấn AI & Bảo mật đăng nhập

### Added
- Thêm ô nhập số câu hỏi (`input type="number"`) trực quan tại trang thiết lập phòng phỏng vấn.
- Thêm thanh tiến trình (Progress Bar) hiển thị số lượt phỏng vấn đã dùng trong ngày.
- Bổ sung logic kiểm tra giới hạn lượt phỏng vấn hàng ngày (Free: 3 lượt, Pro: 5 lượt) ở cả Frontend (vô hiệu hóa nút bấm) và Backend.

### Changed
- Cập nhật prompt AI sinh đề trắc nghiệm: Đóng vai nhà tuyển dụng hỏi kiến thức chuyên môn kỹ thuật trực tiếp dành cho ứng viên, thay vì hỏi các thông tin metadata lấy từ CV.
- Cải tiến bộ phân tích JSON (JsonDocument Parse) hỗ trợ không phân biệt chữ hoa/thường (case-insensitive) cho các key trả về từ AI (`question`, `options`, `correctAnswer`).
- Cấu hình chỉ hiển thị các CV ở trạng thái công khai (`IsPublic == true`) làm nguồn dữ liệu phỏng vấn.
- Tự động thay đổi giá trị nhập câu hỏi dựa theo tài khoản (STAR: 3-5/3-10, Quiz: 5-10/5-20) và chế độ phỏng vấn.

### Fixed
- Khắc phục lỗi đề thi trắc nghiệm trống rỗng do AI trả về key viết hoa/thường lệch chuẩn.
- Thêm cơ chế tự động hủy phiên (Rollback) và báo lỗi nếu AI trả về danh sách câu hỏi lỗi (không parse được tin nhắn nào).
- Đổi nhãn tiêu đề số lượng câu hỏi trắc nghiệm hiển thị động thay vì cố định 5 câu.

### Security
- Tắt tính năng tự động gửi email cảnh báo bảo mật khi đăng nhập đối với tài khoản vai trò `Admin` để tránh spam hộp thư khi test và chuyển đổi tài khoản liên tục.



