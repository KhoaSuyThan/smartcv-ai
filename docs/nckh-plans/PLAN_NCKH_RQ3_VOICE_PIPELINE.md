# KẾ HOẠCH CHI TIẾT THỰC NGHIỆM 2 (TUẦN 6 / RQ3) — BENCHMARK VOICE PIPELINE (FASTER-WHISPER STT & EDGE-TTS CACHE)

**Mã hạng mục:** `RQ3-EXP2-VOICE`  
**Cơ sở mã nguồn đối chiếu:** `AiMatchService/main.py` (`/api/speech/transcribe` dùng `faster-whisper base int8` 8 luồng CPU + `/api/speech/tts` dùng `edge-tts` với SHA-256 Disk Cache).

---

## 1. Mục tiêu Khoa học

1. Đo lường định lượng độ chính xác phiên âm (**WER**, **CER**, **Technical Term Recognition %**) và tốc độ thời gian thực (**RTF — Real-Time Factor = Thời gian xử lý / Thời lượng âm thanh**) của mô hình **Faster-Whisper `base` (`int8` CPU, 8 threads)** trên `15` mẫu âm thanh phỏng vấn IT.
2. Đánh giá đặc thù khó của SmartCV: **bài toán pha trộn ngôn ngữ (Code-switching)** khi ứng viên Việt Nam nói câu tiếng Việt nhưng chèn thuật ngữ kỹ thuật tiếng Anh (`ASP.NET Core`, `PostgreSQL`, `Redis`, `Docker`, `CI/CD`, `Kubernetes`).
3. Đối chứng **2 cấu hình STT**:
   - `V1_Baseline_Production`: Cấu hình mặc định đang chạy trên `main.py` (`language="vi"` hoặc `"en"`, không `initial_prompt`).
   - `V2_TechDomain_InitialPrompt`: Thử nghiệm truyền thêm `initial_prompt` chứa danh sách thuật ngữ IT phổ biến (cùng model `base int8`, không tăng RAM/CPU) để kiểm chứng mức giảm lỗi nhận diện từ khóa kỹ thuật.
4. Đo hiệu năng **Edge-TTS + SHA-256 Cache**: So sánh độ trễ **Cache Miss** (gọi tổng hợp giọng đọc Neural TTS) vs **Cache Hit** (đọc trực tiếp từ `AiMatchService/cache/tts/`).

---

## 2. Thiết kế `15` Mẫu Âm thanh Phỏng vấn Chuẩn hóa (`WAV PCM 16kHz Mono`)

Sinh từ `edge-tts` và chuẩn hóa giải mã qua `PyAV` sang chuẩn **WAV PCM 16kHz Mono** (đúng chuẩn đầu vào mà trình duyệt Web gửi tới `/api/speech/transcribe`):
- **Nhóm 1 (`5` mẫu — `VN_PURE`):** Tiếng Việt thuần phỏng vấn hành vi/kinh nghiệm (`vi-VN-HoaiMyNeural`, `vi-VN-NamMinhNeural`).
- **Nhóm 2 (`5` mẫu — `VN_CODE_SWITCH`):** Tiếng Việt pha thuật ngữ kỹ thuật tiếng Anh (`Docker`, `Kubernetes`, `Redis`, `SQL Server`, `Entity Framework`, `JWT`, `RESTful API`, `ReactJS`, `GitHub Actions`).
- **Nhóm 3 (`5` mẫu — `EN_TECH`):** Tiếng Anh phỏng vấn kỹ thuật (`en-US-JennyNeural`, `en-US-GuyNeural`, `language="en"`).

---

## 3. Chỉ số Đo lường Chuẩn xác

- **WER (Word Error Rate %):** Khoảng cách Levenshtein ở mức từ (chuẩn hóa chữ thường, bỏ dấu câu), kèm thuật toán ghép/chuẩn hóa số nếu cần.
- **CER (Character Error Rate %):** Khoảng cách Levenshtein ở mức ký tự (phản ánh chính xác cả lỗi dấu tiếng Việt lẫn sai chính tả thuật ngữ).
- **Technical Term Recall (%):** Tỷ lệ từ khóa kỹ thuật cốt lõi trong câu gốc được nhận diện đúng trong bản transcript.
- **RTF (Real-Time Factor):** `RTF < 1.0` nghĩa là xử lý nhanh hơn thời gian nói thực tế (`RTF = 0.20` tức đoạn audio 10s chỉ mất 2s xử lý).
- **TTS Speedup:** Tỷ lệ tăng tốc `Latency(Cache Miss) / Latency(Cache Hit)`.
