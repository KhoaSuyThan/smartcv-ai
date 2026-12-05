# SmartCV AI — Hệ Thống AI Đa Mô Hình Cục Bộ Cho Tuyển Dụng & Mô Phỏng Phỏng Vấn

**SmartCV AI** là nền tảng HRTech/EdTech vận hành theo kiến trúc **Khung AI Đa Mô Hình Chạy Cục Bộ (Local Multi-Model AI Framework · Zero-Data-Egress)**, giải quyết trọn vẹn vòng đời tìm việc và sàng lọc hồ sơ: thiết kế CV chuẩn ATS, ẩn danh dữ liệu định danh (PII), so khớp tuyển dụng lai 3 vòng kèm bằng chứng chống ảo giác, và phòng phỏng vấn ảo đa phương thức (Giọng nói Việt–Anh + Webcam xử lý cục bộ trên trình duyệt).

Hệ thống kết hợp **ASP.NET Core (.NET 10)**, **Vue 3 (Vite)** cho trình biên tập CV tương tác, **Python FastAPI** cho dịch vụ Vector/PII/Voice AI và **Ollama Local LLM** cho mô hình tự huấn luyện QLoRA `smartcv-ats-3b` và `qwen2.5:3b` với **chi phí Cloud API = \$0**.

---

## ✨ Điểm Mới & Tính Năng Cốt Lõi

### 1. Động Cơ So Khớp Lai 3 Vòng & Chống Ảo Giác (3-Stage Explainable Local AI)
*   **Vòng 1 — Lọc Vector Ngữ Nghĩa Siêu Tốc (`MiniLM-L12-v2`, 384d):** Quét `3.320` hồ sơ CV đã ẩn danh PII trong **`39.79 ms` (P50)** / `44.40 ms` (P95) với bộ nhớ đệm vector trên RAM; hỗ trợ chế độ kép (**Ứng viên thực tế từ SQL Server** và **Kho mẫu 3.320 CV Demo/NCKH**).
*   **Vòng 2 — Chấm Điểm ATS Thực Chiến (`ats_scorer.py`):** Phân biệt kỹ năng đã chứng minh qua dự án (*Proven Skills*) với kỹ năng liệt kê chay (*Unverified Skills*), áp dụng Knockout Rule & đánh giá số năm kinh nghiệm.
*   **Vòng 3 — Thẩm Định Sâu Bằng QLoRA Tự Huấn Luyện (`smartcv-ats-3b`) + Hậu Kiểm Grounding (`AtsGroundingService`):**
    *   Chấm điểm theo Rubric 4 tiêu chí (`40/30/20/10`) và trích xuất `evidence_quote` nguyên văn từ CV.
    *   Bộ hậu kiểm `AtsGroundingService` (C#) kiểm chứng từng trích dẫn trực tiếp trên văn bản CV nguồn, gắn huy hiệu **`Verified Grounding ✓`** để ngăn chặn AI bịa kỹ năng.
*   **Trang Kiểm Chứng Trực Tiếp (`/SmartMatch/AiShowcase`):** Giám sát live health của 4 động cơ Local AI và đối chiếu số liệu thực nghiệm `RQ1–RQ4`.

### 2. Phòng Phỏng Vấn Ảo STAR & Phân Tích Giọng Nói Việt–Anh (Local Voice + On-Device Webcam)
*   **Phỏng vấn tình huống STAR & English Polishing:** Tự động phát hiện lỗ hổng kỹ năng từ CV/JD, chấm điểm 4 trụ cột STAR kèm thang neo phân hóa điểm rõ ràng và quy tắc chống bịa số liệu (`HMIR = 0%`).
*   **Voice AI Hybrid (`Faster-Whisper int8` + `Edge-TTS SHA-256 Cache`):**
    *   Tích hợp `TECH_INITIAL_PROMPT` (`V2`) tối ưu nhận diện tiếng Việt pha thuật ngữ IT (giảm `16.46` điểm % WER code-switching, tăng nhận diện thuật ngữ từ `43.75% → 62.50%`, `RTF ≈ 0.134` thuần CPU).
    *   **Voice Analytics:** Đo tốc độ nói thực tế (**WPM Pace Gauge** loại khoảng dừng dài), phát hiện và tô sáng **từ ngập ngừng song ngữ Việt–Anh** (cho phép chỉnh sửa transcript và tính lại tức thì).
*   **Webcam Mock Interview Ưu Tiên Quyền Riêng Tư:** Mặc định tắt, yêu cầu Consent rõ ràng, xử lý **100% trên trình duyệt** (`FaceDetector` / Canvas 2D), không lưu và không gửi video lên máy chủ.

### 3. Hệ Sinh Thái Sản Phẩm Hoàn Chỉnh & Sẵn Sàng Vận Hành (22/22 Production Readiness)
*   **Interactive CV Builder (Vue 3):** Kéo thả mục lục, hơn 30 mẫu CV chuẩn in ấn A4 PDF (Playwright), nhập PDF tự động bóc tách layout 2 cột, chia sẻ link Slug bảo mật và sinh **Thư xin việc Cover Letter AI cục bộ**.
*   **Theo dõi Ứng tuyển Kanban & Lịch Phỏng Vấn:** 5 cột tiến độ, đặt lịch đa múi giờ (`Asia/Ho_Chi_Minh`), xuất lịch `.ics` (RFC 5545), liên kết Google Calendar 1-click và dịch vụ nhắc hẹn nền có kiểm soát Consent.
*   **Thương mại hóa & Bảo mật:** Phân quyền 3 vai trò (`Candidate`, `Recruiter`, `Admin`), nâng cấp gói **Pro qua PayOS** (xác minh API/Webhook), kiểm soát hạn mức AI ngày (`IAiQuotaService`), bảo vệ FastAPI bằng `X-Internal-Api-Key`, chống IDOR/CSRF và mã hóa AES-256-CBC (`ENC2:`).

---

## 📊 Tóm Tắt Kết Quả Thực Nghiệm Khoa Học (RQ1–RQ4)

| Nghiên cứu | Tập đánh giá | Kết quả chính của SmartCV Local AI |
| :--- | :--- | :--- |
| **RQ1 — Xếp hạng Lai** | 600 cặp (50 CV × 12 JD, QWK = `0.8661`) | `Proposed_Hybrid_v2_1` dẫn đầu **MAP = `0.8316`**, **R@5 = `0.5995`**, vượt có ý nghĩa thống kê Keyword/BM25 (`p < 0.05`). |
| **RQ2 — QLoRA ATS (`smartcv-ats-3b`)** | 60 cặp chuẩn vàng (2 chuyên gia, `r = 0.9884`) | Đạt **Pearson `r = 0.8495`**, **Spearman `ρ = 0.8461`**, giảm **Hallucination `56.19% → 5.13%`** (hơn 10×), chi phí **`$0`**. |
| **RQ3 — Voice & STAR AI** | 30 kịch bản STAR + 15 mẫu âm thanh 3 nhóm | Faster-Whisper V2 giảm WER Code-switching **`48.66% → 32.20%`**, `RTF = 0.1338`; Edge-TTS Cache tăng tốc **`828.4×`** (`6.3s → 7.6ms`); STAR `HMIR = 0.0%`. |
| **RQ4 — Hiệu năng HTTP E2E** | 3.320 CV PII v2, tải đồng thời `N = 1..20` | Fast-filter **`39.79 ms` (P50)**, Warm LRU Cache tăng tốc **`5.07×`**, **`0.0%` lỗi** khi tải đồng thời, RAM peak `1,125 MB` thuần CPU. |

---

## 📂 Cấu Trúc Dự Án

*   `Controllers/`, `Models/`, `Services/`, `Views/`: Backend & UI ASP.NET Core (.NET 10), bao gồm `AtsGroundingService`, `AiBenchmarkSnapshotService`, `OllamaService`, `AiQuotaService`.
*   `CVBuilderApp/`: Trình biên tập CV tương tác Vue 3 + Vite (build ra `wwwroot/cvbuilder/`).
*   `AiMatchService/`: Microservice Python FastAPI (Sentence-Transformers, PII Sanitizer v2, ATS Scorer, Faster-Whisper V2, Edge-TTS Cache).
*   `Data/nckh/`: Bộ dữ liệu PII v2, Vector Cache 384d và mô hình lượng tử hóa `models/smartcv-ats-3b-q4_k_m.gguf`.
*   `nckh/`: Báo cáo tổng kết NCKH, bài báo IMRaD, 9 biểu đồ 300 DPI khóa SHA-256 và bộ phản biện.
*   `docs/it-got-talent-2026/`: Hồ sơ đăng ký và kịch bản Demo 10 phút cho Hội thi IT Got Talent 2026 (Bảng D).
*   `DtbDoAnCS/`: Các script SQL Server idempotent (tự động đồng bộ khi chạy `Program.cs`).

---

## 🚀 Hướng Dẫn Khởi Chạy Nhanh

### 1. Nạp Mô Hình Local AI Vào Ollama (Cổng `11434`)
Cài đặt [Ollama](https://ollama.com/), tải mô hình nền và nạp mô hình QLoRA ATS từ tệp GGUF sẵn có:
```powershell
# Mô hình tổng quát cho STAR Interview & Cover Letter
ollama pull qwen2.5:3b

# Nạp mô hình QLoRA ATS tự huấn luyện (từ Data/nckh/models/smartcv-ats-3b-q4_k_m.gguf)
ollama create smartcv-ats-3b -f Modelfile.smartcv-ats-3b
```

### 2. Khởi Chạy Dịch Vụ Python AI (Cổng `8000`)
```powershell
run_ai_server.bat
```

### 3. Build Frontend Vue 3 & Khởi Chạy ASP.NET Core
```powershell
npm --prefix CVBuilderApp run build
dotnet run
```
Truy cập trang kiểm chứng kiến trúc & benchmark AI trực tiếp tại: `http://localhost:5168/SmartMatch/AiShowcase`

### 4. Hoặc Chạy Bằng Docker Compose
```powershell
docker compose up -d --build
```
*(Ứng dụng lắng nghe tại `http://localhost:8080`, tự kết nối SQL Server, FastAPI nội bộ có xác thực `X-Internal-Api-Key` và Ollama trên máy host qua `host.docker.internal:11434`.)*

---

## 👥 Đội Ngũ Phát Triển (Authors)

Dự án được nghiên cứu và phát triển bởi:
*   **Nguyễn Võ Lê Khoa**
*   **Trần Thanh Hiệp**
*   **Nguyễn Thành Nhất Nam**
*   **Trần Đức Huy**

---

## ⚠️ Tuyên bố miễn trừ trách nhiệm (Disclaimer)
Mọi thông tin liên quan đến các doanh nghiệp, tin tuyển dụng, hình ảnh và logo thương hiệu được sử dụng trong dự án này hoàn toàn là dữ liệu mẫu (mock data) được thu thập và giả lập với mục đích kiểm thử và minh họa tính năng (demo). Dự án không đại diện hoặc có bất kỳ mối quan hệ chính thức nào với các thương hiệu hoặc doanh nghiệp nói trên trong thực tế.

---

## 📝 Bản Quyền & Giấy Phép (License)
Dự án được bảo vệ bởi **Giấy phép Sở hữu độc quyền phi thương mại (Proprietary Non-Commercial License)**. Nghiêm cấm mọi hành vi khai thác thương mại, sao chép, tự ý phân phối lại hoặc lưu trữ/host công khai mã nguồn này dưới mọi hình thức khi chưa có sự đồng ý bằng văn bản của đội ngũ tác giả. Chi tiết điều khoản có thể xem tại tệp [LICENSE](LICENSE).
