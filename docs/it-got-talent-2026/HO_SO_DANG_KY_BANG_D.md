# HỒ SƠ ĐĂNG KÝ DỰ THI IT GOT TALENT 2026 (LẦN THỨ 11) — BẢNG D

> **Cổng đăng ký chính thức:** `http://ITGotTalent.hutech.edu.vn`  
> **Bảng thi:** Bảng D — Trí tuệ nhân tạo, Chuỗi khối & AIoT (`AI, Blockchain & AIoT`)  
> **Lưu ý gấp:** Ban Tổ chức xét chọn tối đa **25 đội đăng ký sớm nhất mỗi bảng** vào Bán kết (hạn chỉnh sửa ý tưởng đến hết `22/12/2026`). Nên nộp bản này ngay để giữ suất, sau đó có thể tinh chỉnh thêm trước hạn chót.

---

## 1. Thông Tin Đội Thi (04 Thành Viên)

- **Tên đề tài (Tiếng Việt):** **SmartCV AI — Hệ thống AI Đa Mô Hình Cục Bộ (Local-First) Hỗ Trợ Sàng Lọc Hồ Sơ Chống Ảo Giác và Mô Phỏng Phỏng Vấn Giọng Nói Việt–Anh**
- **Tên đề tài (Tiếng Anh):** *SmartCV AI: A Privacy-Preserving Local Multi-Model AI Framework for Hallucination-Resistant Resume Screening and Bilingual Voice Mock Interviews*
- **Danh sách thành viên (chốt 01 Trưởng nhóm khi điền form):**
  1. **Nguyễn Võ Lê Khoa** — Kiến trúc hệ thống, Local AI Pipeline (QLoRA `smartcv-ats-3b`, Grounding Guardrail, ASP.NET Core).
  2. **Trần Thanh Hiệp** — Dịch vụ Python FastAPI, Vector Search 384d, PII Sanitizer v2 & Benchmark thực nghiệm.
  3. **Nguyễn Thành Nhất Nam** — Frontend Interactive CV Builder (Vue 3), Voice Analytics (WPM / Filler Words) & Webcam On-Device.
  4. **Trần Đức Huy** — Nghiệp vụ Tuyển dụng/Ứng viên, Bảo mật hệ thống, Thanh toán PayOS Pro & Kiểm thử tích hợp.

---

## 2. Đặt Vấn Đề & Tính Cấp Thiết Thực Tiễn

Các nền tảng tuyển dụng và hỗ trợ tạo CV hiện nay trên thị trường (TopCV, Cake, Kickresume hoặc các công cụ gọi API ChatGPT/Gemini thuần túy) đang tồn tại **4 điểm nghẽn lớn** đối với cả doanh nghiệp SME lẫn sinh viên/ứng viên tại Việt Nam:

1. **Rò rỉ dữ liệu cá nhân (PII) và chi phí API tăng tuyến tính:** Đẩy toàn bộ hồ sơ CV chứa họ tên, số điện thoại, email, địa chỉ lên Cloud LLM bên thứ ba tiềm ẩn rủi ro bảo mật dữ liệu cá nhân theo Nghị định 13/2023/NĐ-CP, đồng thời phát sinh chi phí token lớn khi sàng lọc hàng nghìn hồ sơ.
2. **Ảo giác AI (Hallucination) trong chấm điểm ATS:** Khi dùng các mô hình ngôn ngữ nhỏ chưa tinh chỉnh (như Qwen 2.5 3B gốc) để đánh giá CV, tỷ lệ bịa đặt kỹ năng hoặc gán ghép sai ngữ cảnh lên tới **56,19%**, khiến nhà tuyển dụng không thể tin tưởng điểm số AI.
3. **Lọc từ khóa máy móc dễ bị "nhồi nhét" (Keyword Stuffing):** Các hệ thống ATS truyền thống chỉ đếm từ khóa tĩnh, không phân biệt được ứng viên *thực sự làm dự án* với ứng viên chỉ *liệt kê tên công nghệ*.
4. **Khoảng trống luyện phỏng vấn kỹ thuật Việt–Anh (Code-switching):** Sinh viên CNTT Việt Nam khi phỏng vấn thường nói tiếng Việt xen lẫn thuật ngữ tiếng Anh (*ASP.NET Core, Docker, CI/CD, SQL Server*), khiến các bộ nhận dạng giọng nói thông thường sai lệch nặng (~48,66% WER) và thiếu phản hồi định lượng về cấu trúc trả lời STAR, tốc độ nói (WPM) hay từ ngập ngừng.

---

## 3. Giải Pháp Công Nghệ & Tính Sáng Tạo (Điểm Khác Biệt Cốt Lõi)

**SmartCV AI** không phải là website CRUD gọi API ChatGPT sẵn có, mà là **Khung AI Đa Mô Hình Chạy Cục Bộ 100% (`Local Multi-Model AI · Zero-Data-Egress`)** kết hợp chặt chẽ giữa độ sâu thuật toán và độ hoàn thiện phần mềm sẵn sàng vận hành thực tế:

### 3.1. Kiến trúc So Khớp Lai 3 Vòng Có Kiểm Chứng Chống Ảo Giác (3-Stage Explainable ATS)
- **Tiền xử lý Ẩn danh PII v2:** Tự động bóc tách PDF bố cục 1–2 cột thích ứng và thay thế toàn bộ thông tin định danh (`[ANONYMIZED_NAME]`, `[EMAIL]`, `[PHONE_NUMBER]`, `[ANONYMIZED_ADDRESS]`) trước khi đưa vào mọi mô hình AI.
- **Vòng 1 — Phễu lọc Vector Ngữ Nghĩa (`paraphrase-multilingual-MiniLM-L12-v2`, 384d):** Sử dụng ma trận vector chuẩn hóa L2 nạp sẵn trên RAM, quét `3.320` hồ sơ chỉ trong **`39,79 ms` (P50)**.
- **Vòng 2 — Chấm điểm ATS Thực Chiến (`ats_scorer.py`):** Phân biệt rõ *Proven Skills* (có bằng chứng trong dự án/kinh nghiệm) với *Unverified Skills* (chỉ liệt kê chay), kết hợp Knockout Rule và đánh giá số năm kinh nghiệm.
- **Vòng 3 — Thẩm định sâu bằng Mô hình QLoRA Tự Huấn Luyện (`smartcv-ats-3b`) + Hậu kiểm `AtsGroundingService`:**
  - Tự chưng cất tri thức (*Teacher Distillation*) tạo tập `400` mẫu ChatML sạch đã kiểm định Grounding (`100% pass`, `0` rò rỉ `cv_id` với tập Test) và tinh chỉnh **QLoRA 4-bit (NF4, Unsloth)** từ `Qwen2.5-3B`, lượng tử hóa sang GGUF `Q4_K_M` chạy cục bộ trên Ollama với **chi phí API = \$0**.
  - Mọi kỹ năng khớp do `smartcv-ats-3b` đưa ra bắt buộc kèm trích dẫn nguyên văn (`evidence_quote`) từ CV và được **hậu kiểm độc lập bởi `AtsGroundingService` (C#)** (khớp chuỗi con NFKC + cửa sổ trượt token overlap ≥ 0,85), hiển thị trực tiếp huy hiệu **`Verified Grounding ✓`** cho nhà tuyển dụng.

### 3.2. Phòng Phỏng Vấn Ảo Đa Phương Thức (STAR + Voice Code-switching + On-Device Webcam)
- **Voice AI Hybrid Cục Bộ:** Kết hợp `Faster-Whisper base (int8 CPU)` tích hợp **`TECH_INITIAL_PROMPT` (`V2`)** tối ưu tiếng Việt pha thuật ngữ IT và `Edge-TTS` kèm bộ nhớ đệm đĩa **SHA-256 Cache**.
- **Voice Analytics Thời Gian Thực:** Đo tốc độ nói thực tế (**WPM Pace Gauge** loại khoảng dừng dài ≥ 1,5s bằng VAD âm học) và phát hiện từ ngập ngừng song ngữ Việt–Anh có nhận thức ngữ cảnh kỹ thuật.
- **Chấm điểm STAR 4 Trụ Cột & English Polishing (`HMIR = 0%`):** Đánh giá định lượng 4 trục *Situation (20) – Task (20) – Action (40) – Result (20)*, kiểm tra sự hiện diện số liệu thực tế và viết lại câu trả lời sang tiếng Anh chuyên ngành mà **không tự bịa số liệu**.
- **Webcam Mock Interview Ưu Tiên Quyền Riêng Tư:** Mặc định tắt, yêu cầu Consent tường minh, phân tích tín hiệu hiện diện & hướng nhìn **100% cục bộ trên trình duyệt** (`FaceDetector` / Canvas 2D), không lưu và không gửi video về máy chủ.

---

## 4. Kết Quả Thực Nghiệm & Kiểm Chứng Định Lượng (Có Thể Kiểm Chứng Trực Tiếp Khi Demo)

Toàn bộ kết quả đều được thực nghiệm độc lập, khóa mã băm `SHA-256` và tích hợp trực tiếp trên trang kiểm chứng **`/SmartMatch/AiShowcase`**:

1. **Xếp hạng Lai (`RQ1` — `600` cặp CV–JD, chấm mù 2 chuyên gia đạt `QWK = 0,8661`):**
   - `Proposed_Hybrid_v2_1` dẫn đầu toàn bảng về **`MAP = 0,8316`** và **`Recall@5 = 0,5995`**, cải thiện có ý nghĩa thống kê so với Keyword/BM25 (`NDCG@3: 0,5257 → 0,6339`, $p < 0,05$).
2. **Mô hình QLoRA `smartcv-ats-3b` (`RQ2` — `60` cặp chuẩn vàng, độ đồng thuận giữa 2 chuyên gia `r = 0,9884`):**
   - Đạt **`Pearson r = 0,8495`**, **`Spearman ρ = 0,8461`**, **`MAE = 13,45`** — vượt trội có ý nghĩa thống kê ($p < 0,011$ ở cả Paired $t$-test & Wilcoxon) so với Rule-based (`r = 0,5376`), Qwen 3B gốc (`r = 0,3918`) và cả Llama 3.1 8B (`r = 0,5535`).
   - Giảm tỷ lệ ảo giác kỹ năng hơn **10 lần**: từ **`56,19%`** (Qwen 3B gốc) xuống còn **`5,13%`** tại chi phí vận hành **`$0 / 10.000 CV`** (so với `$12,09` giá niêm yết không cache / `~$5,34` thực đo có Context Caching trên `deepseek-flash`). Toàn bộ chi phí R&D chưng cất dữ liệu Teacher + chạy benchmark thực tế trên hóa đơn chỉ tốn đúng **`$0,32` cho `599` requests**.
3. **Voice AI & STAR Interview (`RQ3` — `15` mẫu âm thanh 3 nhóm + `30` kịch bản STAR):**
   - Bổ sung `TECH_INITIAL_PROMPT` (`V2`) giúp giảm WER nhóm **Việt–Anh Code-switching tới `16,46` điểm %** (`48,66% → 32,20%`) và nâng tỷ lệ nhận diện từ khóa kỹ thuật từ **`43,75% → 62,50%`** với **`RTF = 0,1338`** trên CPU thuần (nhanh hơn 7× thời gian thực).
   - **Edge-TTS SHA-256 Disk Cache** giảm độ trễ từ `6.295,95 ms` xuống `7,60 ms` (**tăng tốc `828,4×`**).
   - Chấm STAR Local đạt **Schema `100%`** và tỷ lệ bịa số liệu trong English Polishing **`HMIR = 0,0%`** (trong khi Cloud LLM bị `15,0%`).
4. **Hiệu năng & Vận hành Thực Tế (`RQ4` & 22/22 Production Readiness):**
   - Fast-filter `3.320` CV đạt **`39,79 ms` (P50)**; Warm LRU Cache tăng tốc **`5,07×`**; chịu tải đồng thời `N = 1..20` đạt **`0,0%` lỗi** với tổng RAM chỉ ~`3,03 GB` thuần CPU (không bắt buộc GPU đắt tiền).
   - Hệ thống hoàn tất 22/22 hạng mục kiểm toán bảo mật & vận hành (xác thực PayOS API/Webhook, chống IDOR/CSRF, `X-Internal-Api-Key`, mã hóa `AES-256-CBC`, quản lý hạn mức AI theo ngày, đóng gói Docker Compose).

---

## 5. Khả Năng Ứng Dụng Thực Tiễn & Thương Mại Hóa

- **Đối tượng sử dụng rõ ràng:**
  - *B2C (Sinh viên năm 3–4, Fresher/Junior IT):* Tạo CV kéo thả Vue 3 (30+ mẫu), chấm ATS có bằng chứng, theo dõi đơn Kanban & lịch phỏng vấn `.ics`/Google Calendar, luyện phỏng vấn giọng nói STAR — triển khai sẵn mô hình **Freemium / Gói Pro qua PayOS**.
  - *B2B (Doanh nghiệp SME & Trung tâm hướng nghiệp Đại học):* Triển khai nội bộ (On-premise / Docker) sàng lọc hàng nghìn CV với **chi phí biên AI bằng \$0** và đảm bảo tuyệt đối dữ liệu ứng viên không rời khỏi hạ tầng doanh nghiệp.
- **Sẵn sàng trình diễn & triển khai ngay:** Ứng dụng đầy đủ 3 vai trò (`Ứng viên`, `Nhà tuyển dụng`, `Quản trị viên`), có sẵn dữ liệu kiểm thử sạch và chế độ vận hành **100% cục bộ không phụ thuộc Internet**.
