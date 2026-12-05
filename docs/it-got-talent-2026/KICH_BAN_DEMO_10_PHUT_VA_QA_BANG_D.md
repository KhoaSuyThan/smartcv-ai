# KỊCH BẢN DEMO 10 PHÚT (GOLDEN PATH) & BỘ PHẢN BIỆN BẢNG D — IT GOT TALENT 2026

> **Thời lượng quy định Vòng Chung kết (Điều 8):** Tổng **10–15 phút/đội** (nên chốt **10 phút trình bày + demo sống**, dành **5 phút vấn đáp** với Hội đồng BGK Doanh nghiệp & Giảng viên).

---

## 1. Phân Bổ Thời Gian & Phân Công 4 Thành Viên (Đúng 10 Phút)

| Mốc giờ | Thời lượng | Nội dung trình bày / thao tác | Người phụ trách gợi ý | Trọng số Rubric nhắm tới |
| :---: | :---: | :--- | :--- | :--- |
| `00:00 – 01:30` | `1.5 phút` | **Bài toán & Điểm mới (Hook):** 3 nỗi đau (lộ PII, AI ảo giác `56%`, phí Cloud API) → Định vị SmartCV là **Local Multi-Model AI Framework (`$0` API cost, Zero-Data-Egress)**. | Thành viên 1 (Trưởng nhóm) | Sáng tạo (20đ) + Thực tiễn (25đ) |
| `01:30 – 03:30` | `2.0 phút` | **Demo 1 — SmartMatch 3 Vòng Lai + QLoRA `smartcv-ats-3b`:** Mở `/SmartMatch` → bấm **Phân tích AI** trên kho 3.320 CV (hiện badge `~40ms` Vòng 1 + Proven/Unverified Skills Vòng 2) → bấm nút **`QLoRA ATS`** trên Top 1 → hiển thị 4 thanh Rubric (`40/30/20/10`) + trích dẫn nguyên văn từ CV có huy hiệu **`Verified Grounding ✓`** + `Chi phí $0`. | Thành viên 2 | Công nghệ (25đ) + Hoàn thiện (20đ) |
| `03:30 – 06:00` | `2.5 phút` | **Demo 2 — Phòng Phỏng Vấn STAR Đa Phương Thức:** Mở `/Interview/Practice` → bấm mic nói 1 câu tiếng Việt pha thuật ngữ IT (*"Em tối ưu ASP.NET Core với SQL Server và Docker giúp giảm 40% latency"*) → cho BGK thấy **Faster-Whisper V2** bắt đúng thuật ngữ, đo **WPM Pace Gauge** + bắt từ đệm, bật tùy chọn **Webcam On-Device** (nhấn mạnh Consent & không gửi video về server) → gửi câu trả lời xem điểm 4 trụ cột STAR + **English Polishing (`HMIR = 0%`)**. | Thành viên 3 | Sáng tạo (20đ) + Công nghệ (25đ) |
| `06:00 – 08:00` | `2.0 phút` | **Demo 3 — Kiểm Chứng Khoa Học Trực Tiếp (`/SmartMatch/AiShowcase`):** Mở trang **AI Showcase** → bấm **"Kiểm tra trực tiếp động cơ AI"** (4 đèn xanh FastAPI + Ollama `smartcv-ats-3b` + `qwen2.5:3b` + Voice V2) → chỉ thẳng 4 con số benchmark (`39,79ms`, `r = 0,85`, Hallucination `56,2% → 5,1%`, Edge-TTS Cache `828×`) và bảng so sánh 6 cấu hình RQ2. | Thành viên 1 | Công nghệ (25đ) + Thực tiễn (25đ) |
| `08:00 – 10:00` | `2.0 phút` | **Hoàn thiện sản phẩm, Thương mại hóa & Kết:** Lướt nhanh hệ sinh thái (Vue 3 CV Builder, Kanban + Lịch `.ics`, Thanh toán **PayOS Pro**, 22/22 Production Hardening) → trình bày **Unit Economics** (B2C Pro + B2B On-Premise cho SME với chi phí AI cố định) & chốt bài. | Thành viên 4 | Hoàn thiện (20đ) + Thực tiễn (25đ) + Trình bày (10đ) |

---

## 2. Checklist Kỹ Thuật Trước Giờ Thi (Chống Sự Cố 100%)

Thực hiện trước khi bước vào phòng hội đồng **30 phút**:

1. **Nạp sẵn mô hình vào RAM/VRAM (Warm-up) để phản hồi tức thì:**
   ```powershell
   # Xác nhận smartcv-ats-3b và qwen2.5:3b đã có trong Ollama
   ollama list

   # Nếu chưa nạp GGUF, chạy 1 lần duy nhất:
   ollama create smartcv-ats-3b -f Modelfile.smartcv-ats-3b

   # Khởi chạy FastAPI (cổng 8000) và ASP.NET Core (cổng 5168)
   run_ai_server.bat
   dotnet run
   ```
2. **Pre-warm toàn bộ 3 luồng demo trên máy:**
   - Mở trước `/SmartMatch/AiShowcase` và kiểm tra cả 4 badge chuyển xanh (`ONLINE`, `QLoRA SẴN SÀNG`).
   - Chạy thử 1 lần `Phân tích AI` và 1 lần bấm `QLoRA ATS` để nạp sẵn `smartcv-ats-3b` vào bộ nhớ (`keep_alive: 30m` sẽ giữ nóng suốt buổi thi).
   - Chạy thử 1 câu Voice trong `/Interview/Practice` để `faster-whisper base` được lazy-load sẵn vào RAM (tránh mất 2,3s khởi tạo lần đầu trước mặt BGK) và tạo sẵn MP3 Edge-TTS Cache (chạy offline hoàn toàn nếu Wi-Fi hội trường yếu!).
3. **Chuẩn bị Phương án B (Bắt buộc):**
   - Quay sẵn **1 video demo 1080p không tiếng** (độ dài ~4 phút) lưu trên máy đề phòng sự cố thiết bị/micro hội trường, để thành viên có thể thuyết minh trực tiếp đè lên video mà không bị lúng túng.
   - Đem sẵn cáp HDMI + chuột rời + micro tai nghe (hoặc test micro laptop ở môi trường ồn vì hội trường có thể có tạp âm nền).

---

## 3. Bộ 12 Câu Hỏi Phản Biện Chuyên Sâu Bảng D & Gợi Ý Trả Lời Chuẩn

### Nhóm A — Kiến Trúc AI & Mô Hình QLoRA (`smartcv-ats-3b`)

**Câu 1: Tại sao các bạn lại fine-tune QLoRA trên mô hình nhỏ 3B (`Qwen2.5-3B`) thay vì dùng RAG hoặc gọi thẳng GPT-4o / Gemini / DeepSeek API (trong khi DeepSeek khá rẻ)?**
> **Trả lời gọn:** Có 3 lý do thực tế đã được đo kiểm ở RQ2 (và nhóm rất minh bạch: hóa đơn thực tế chạy `deepseek-flash` có Context Caching của nhóm chỉ tốn `$0,32` cho 599 requests, tức `~$5,34/10k CV`, còn giá niêm yết không cache là `$12,09`): (1) **Rào cản pháp lý & Bảo mật dữ liệu (Zero-Data-Egress / Nghị định 13/2023/NĐ-CP):** Doanh nghiệp ngân hàng, công nghệ lớn hoặc tổ chức nhà nước không được phép đẩy dữ liệu CV ứng viên và JD nội bộ ra máy chủ AI đặt ở nước ngoài; (2) **Chủ động On-Premise & R&D siêu rẻ:** Nhóm chỉ tốn đúng **`$0,32`** để chưng cất 400 mẫu sạch + chạy benchmark và train QLoRA miễn phí trên Colab T4, tạo ra mô hình cục bộ chạy độc lập không lệ thuộc Cloud outage/đổi giá; (3) **Chống ảo giác có kiểm chứng:** Model 3B gốc dù ép JSON Schema vẫn bị ảo giác kỹ năng `41,89%` (`r = 0,28`), nhưng sau khi fine-tune QLoRA kết hợp Grounding, ảo giác giảm còn **`5,13%`** và độ đồng thuận chuyên gia nhảy vọt lên **`r = 0,8495`**, vượt cả `Llama 3.1 8B` (`r = 0,5535`).

**Câu 2: Tập huấn luyện QLoRA chỉ có 400 mẫu có bị ít quá hoặc overfit không?**
> **Trả lời gọn:** Với tác vụ chấm điểm có cấu trúc (Structured Rubric Scoring + Extractive Evidence) trên nền mô hình tiền huấn luyện mạnh (`Qwen2.5-3B`), chất lượng dữ liệu quan trọng hơn số lượng thô. Nhóm đã kiểm soát chặt chống rò rỉ dữ liệu bằng **Group Split theo `cv_id`** (đảm bảo `0` CV nào trong 60 cặp Test xuất hiện ở 400 mẫu Train), kiểm tra hậu kiểm tự động `400/400` mẫu đạt 100% Grounding, kèm spot-check thủ công 20% (`80` mẫu). Kết quả trên 60 cặp Test độc lập do 2 chuyên gia chấm mù (`r = 0,9884` giữa 2 người) đạt `Pearson r = 0,8495`, chứng minh mô hình tổng quát hóa tốt chứ không học vẹt.

**Câu 3: Cơ chế chống ảo giác (`AtsGroundingService`) hoạt động cụ thể như thế nào?**
> **Trả lời gọn:** Áp dụng phòng thủ 2 lớp:
> - *Lớp 1 (Trong mô hình):* Huấn luyện `smartcv-ats-3b` bắt buộc trả về cặp `{skill, evidence_quote}` sao chép nguyên văn từ CV.
> - *Lớp 2 (Hậu kiểm tất định bằng C#):* Chuẩn hóa Unicode NFKC + loại ký tự bullet, sau đó đối chiếu từng `evidence_quote` trực tiếp trên văn bản CV nguồn bằng **exact substring match** hoặc **cửa sổ trượt token overlap ≥ 0,85** (cho trích dẫn ≥ 4 từ bị lệch dấu câu nhỏ), đồng thời kiểm tra tổng 4 tiêu chí Rubric khớp `match_score`. Mọi mục không xác minh được đều gắn cờ cảnh báo rõ cho nhà tuyển dụng thay vì che giấu.

**Câu 4: Tại sao Vòng 1 dùng `paraphrase-multilingual-MiniLM-L12-v2` mà không dùng `multilingual-e5-small` hay model lớn hơn?**
> **Trả lời gọn:** Trong thực nghiệm RQ1 trên 600 cặp, nhóm đã đối chứng trực tiếp cả 2 model: `MiniLM-L12-v2` có tốc độ mã hóa nhanh hơn **3,3 lần** (`8,7s` vs `28,8s`) với kích thước vector nhỏ gọn 384 chiều, giúp lọc 3.320 CV chỉ trong **`39,79 ms`** trên CPU thuần mà vẫn đạt `MAP = 0,8316` khi kết hợp bộ tái xếp hạng Lai `v2.1`.

---

### Nhóm B — Voice AI, STAR Interview & Bảo Mật Dữ Liệu

**Câu 5: Faster-Whisper thường nhận sai rất nặng khi sinh viên Việt Nam nói xen lẫn tiếng Anh CNTT, nhóm giải quyết thế nào?**
> **Trả lời gọn:** Nhóm đã đo định lượng bài toán **Việt–Anh Code-switching** ở RQ3: cấu hình mặc định (`V1`) bị WER tới `48,66%` và chỉ bắt đúng `43,75%` từ khóa kỹ thuật. Khi nhóm tích hợp **`TECH_INITIAL_PROMPT` (`V2`)** định hướng không gian decoder bằng bộ thuật ngữ IT vào `AiMatchService/main.py`, WER nhóm Code-switching giảm ngay **`16,46` điểm %** (còn `32,20%`) và Technical Term Recall tăng lên **`62,50%`** với **0 tốn thêm RAM và độ trễ** (`RTF = 0,1338`). Ngoài ra UI cho phép ứng viên chỉnh sửa nhanh transcript trước khi gửi để loại trừ sai số STT.

**Câu 6: Làm sao chứng minh tính năng Webcam Mock Interview không xâm phạm quyền riêng tư sinh viên?**
> **Trả lời gọn:** Thiết kế theo nguyên tắc **Privacy-by-Design**: Camera **mặc định tắt**, chỉ bật sau khi người dùng đọc Modal Consent và đồng ý rõ ràng; toàn bộ phân tích hiện diện/hướng nhìn chạy **100% cục bộ trong trình duyệt** (`FaceDetector` API / Canvas 2D ở ~2,5 FPS), **không ghi video, không gửi bất kỳ frame ảnh nào về máy chủ**, và hiển thị minh bạch chỉ số chỉ mang tính *gợi ý luyện tập gần đúng* (không suy đoán tính cách hay gian lận).

**Câu 7: Khi dùng chế độ Cloud Fallback hoặc lưu trữ, dữ liệu cá nhân ứng viên (PII) được bảo vệ ra sao?**
> **Trả lời gọn:** Trước khi văn bản CV đi qua bất kỳ mô hình LLM nào (kể cả Local), hệ thống chạy qua **PII Sanitizer v2** để che Email, SĐT, link mạng xã hội, ngày sinh, địa chỉ, họ tên và người tham chiếu. Ngoài ra toàn bộ cổng FastAPI nội bộ được khóa bằng `X-Internal-Api-Key` (so sánh `hmac.compare_digest`), API key được mã hóa `AES-256-CBC` ngẫu nhiên IV (`ENC2:`), và toàn bộ endpoint có kiểm soát IDOR theo `CompanyID`.

---

### Nhóm C — Hiệu Năng, Mở Rộng & Thương Mại Hóa (BGK Doanh Nghiệp)

**Câu 8: Nếu 100 người dùng cùng bấm `QLoRA ATS` hoặc `Phỏng vấn STAR` một lúc trên 1 máy thì hệ thống có sập không?**
> **Trả lời gọn:** Nhóm đã tách rõ tải theo kiến trúc 3 vòng và kiểm soát tài nguyên:
> - Vòng 1–2 (`FastAPI Vector + ATS Scorer`) chịu tải đồng thời `N = 1..20` đạt **`0%` lỗi** (`~11 RPS` thuần CPU) nhờ chuyển các hàm CPU-bound sang Threadpool và bảo vệ nạp tài nguyên bằng `threading.Lock`.
> - Vòng 3 (`Ollama QLoRA`) chỉ chạy **on-demand** cho các ứng viên lọt Top mà nhà tuyển dụng bấm thẩm định sâu (không chạy tràn lan trên 3.320 CV), kèm Rate Limit `AiApiPolicy` + hạn mức ngày `IAiQuotaService`. Khi mở rộng thực tế cho doanh nghiệp lớn, chỉ cần chạy nhiều replica Ollama/vLLM phía sau load balancer mà không cần đổi mã nguồn ASP.NET Core.

**Câu 9: Mô hình kinh doanh của SmartCV có gì khác để cạnh tranh với TopCV / LinkedIn?**
> **Trả lời gọn:** SmartCV không đối đầu trực tiếp ở mảng sàn việc làm đại trà, mà đánh vào **ngách AI cục bộ tiết kiệm chi phí & bảo mật**:
> - **B2C (Freemium + PayOS Pro):** Sinh viên tạo CV miễn phí, nâng cấp gói Pro để dùng SmartMatch, Thẩm định sâu QLoRA ATS và luyện phỏng vấn STAR nâng cao (đã tích hợp hoàn chỉnh luồng thanh toán PayOS + Webhook).
> - **B2B (On-Premise / SaaS cho SME & Trường Đại học):** Doanh nghiệp SME và Trung tâm Quan hệ Doanh nghiệp của các trường Đại học có thể triển khai bằng Docker nội bộ để sàng lọc CV & hỗ trợ sinh viên luyện phỏng vấn với chi phí AI cố định, không lo phí token theo tháng.

**Câu 10: Hạn chế lớn nhất hiện tại của hệ thống là gì và hướng phát triển tiếp theo?**
> **Trả lời gọn (trung thực để ghi điểm khoa học):** Có 3 giới hạn nhóm đã nhận diện rõ qua thực nghiệm: (1) Thời gian suy luận Vòng 3 QLoRA trên CPU thuần mất ~`10,8s/CV` (cần GPU phổ thông VRAM ≥ 4GB để giảm xuống ~`1–2s`); (2) Tập dữ liệu huấn luyện hiện mạnh nhất ở nhóm ngành CNTT/Kinh tế — cần mở rộng thêm nhóm ngành Y tế/Kỹ thuật cơ khí; (3) `Faster-Whisper base` vẫn còn sai số ở môi trường nhiễu nặng, hướng nâng cấp là hỗ trợ tùy chọn model `small/medium` khi triển khai trên máy chủ có GPU.

**Câu 11: Trong nhóm 4 người, mỗi thành viên đóng góp cụ thể phần nào?**
> **Trả lời gọn:** Chuẩn bị bảng phân công khớp với lịch sử commit Git (kiểm tra trước khi thi bằng `git shortlog -sn`), mỗi thành viên tự trình bày đúng phần mình phụ trách trong 10 phút demo và trả lời câu hỏi thuộc mảng của mình.

**Câu 12: Nếu mất mạng Internet tại hội trường ngay lúc này, sản phẩm có chạy được không?**
> **Trả lời gọn:** **Chạy được 100% các lõi AI chính**: ASP.NET Core + SQL Server cục bộ, FastAPI Vector 384d + ATS Scorer, Ollama (`smartcv-ats-3b` + `qwen2.5:3b`), Faster-Whisper STT, Edge-TTS cho các câu đã cache và Webcam On-Device đều vận hành hoàn toàn trên localhost không cần Internet!
