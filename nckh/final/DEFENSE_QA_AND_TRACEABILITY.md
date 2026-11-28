# BỘ 10 CÂU HỎI PHẢN BIỆN HỘI ĐỒNG & ĐÁP ÁN ĐỊNH LƯỢNG (NCKH SMARTCV)

Tài liệu này chuẩn bị sẵn câu trả lời ngắn gọn, sắc bén dựa 100% trên số liệu thực nghiệm đã khóa (`RQ1–RQ4`) để bảo vệ trước Hội đồng NCKH Khoa CNTT — HUTECH.

---

### Câu 1: *"Tại sao không gọi thẳng Cloud API (DeepSeek / GPT) cho toàn bộ hệ thống mà phải thiết kế kiến trúc đa mô hình cục bộ phức tạp?"*
- **Trả lời định lượng (`RQ2`, `RQ4` & `PII Audit`):**
  1. **Bảo vệ PII tuyệt đối:** Khi chưa lọc kỹ, `94.82%` CV gốc còn sót dữ liệu cá nhân (`RQ4` / PII Audit). Chạy cục bộ đảm bảo `0` dữ liệu rời khỏi máy chủ doanh nghiệp (`Zero-Data-Egress`).
  2. **Tốc độ lọc hàng loạt:** Phễu `fast-filter` quét `3.320` CV chỉ mất **`39.79 ms` (`P50`)** và so khớp Warm `10` JD mất **`90.22 ms`**, không thể đạt được nếu gọi LLM Cloud cho từng cặp.
  3. **Kinh tế:** `C4` (`smartcv-ats-3b`) chạy với chi phí API **`$0.00`** (so với `$12.09/10k` CV giá niêm yết của `C6`) mà vẫn đạt đồng thuận chuyên gia **`r = 0.8495`**.

---

### Câu 2: *"Tập dữ liệu 600 cặp CV–JD và 60 cặp ATS lấy từ đâu, có rò rỉ dữ liệu (data leakage) khi train QLoRA không?"*
- **Trả lời:**
  - Nguồn gốc là `3.320` CV thật đã qua **PII Sanitizer v2** và `325` JD chuẩn hóa V4.
  - Áp dụng **Group Split theo khóa `cv_id`**: `400` mẫu Train QLoRA (`360 Train / 40 Val`) có **`0` trùng lặp `cv_id`** với `60` cặp Test ATS và tập Ranking `600` cặp.
  - Cả hai tập chuẩn vàng đều khóa bằng `SHA-256` (`9788bc64...` cho `RQ1` và `62e8ccc8...` cho `RQ2`) sau khi chấm mù độc lập 2 thành viên ($\kappa_w = 0.8661$ cho `RQ1`, $r = 0.9884$ cho `RQ2`).

---

### Câu 3: *"Cải thiện xếp hạng của Hybrid v2.1 ở RQ1 có thực sự có ý nghĩa thống kê không, hay thua RRF?"*
- **Trả lời trung thực:**
  - `Proposed_Hybrid_v2_1` dẫn đầu toàn bảng 8 phương pháp về **`MAP = 0.8316`** và **`R@5 = 0.5995`**, vượt **có ý nghĩa thống kê ($p < 0.05$)** cả `BL1` ($p=0.0035$), `BL2` ($p=0.0038$), `BL3_BM25` ($p=0.0057$) và `BL7_Hybrid_v2_0` (`NDCG@3: 0.5781 → 0.6339`, $p = 0.0463$).
  - Trên tập Hard-Negative, `BL6_RRF_BM25_MiniLM` đạt `NDCG@3 = 0.6855` (chênh lệch với `v2.1` **không có ý nghĩa thống kê**, $p = 0.1627$). Kết quả Ablation chỉ ra nguyên nhân là luật phạt `Project_Evidence` hơi chặt đối với CV sinh viên viết gọn — nhóm báo cáo trung thực phát hiện này để hiệu chỉnh trọng số mềm.

---

### Câu 4: *"Đóng góp cụ thể của việc nâng cấp Matcher từ v2.0 lên v2.1 là gì?"*
- **Trả lời:** Qua **Ablation Study (`Fig. 2`)**, khi tắt **Longest-Match N-gram Tokenizer** (quay về `v2.0`), `NDCG@3` giảm có ý nghĩa thống kê **`-0.0558`** ($p = 0.0463$), `NDCG@5` giảm **`-0.0519`** ($p = 0.0328$) và `MAP` giảm **`-0.0346`** ($p = 0.0169$), chứng minh tokenizer mới sửa triệt để lỗi tách cụm kỹ năng ghép (`REST API`, `ASP.NET Core`, `C#`).

---

### Câu 5: *"Các em dùng DeepSeek sinh 400 mẫu train QLoRA rồi đối chiếu với DeepSeek ở RQ2 thì có tự thiên vị (distillation bias) không?"*
- **Trả lời:** Không, vì tập Test `60` cặp của `RQ2` được **2 người thật chấm mù 100%** theo Rubric cố định (`ats_test_60_gold.json`, Human Ceiling `r = 0.9884`), hoàn toàn độc lập với điểm của DeepSeek. Bảng đối chiếu trực tiếp với Chuẩn vàng Con người (`Fig. 5`) khẳng định `C4` đạt **`Pearson r = 0.8495`** và **`MAE = 13.45`**, đánh bại `C1/C2/C3/C5` với $p < 0.011$ (Wilcoxon).

---

### Câu 6: *"Tại sao chỉ cần model 3B QLoRA mà không dùng luôn Llama 3.1 8B hay ép JSON Schema (GBNF)?"*
- **Trả lời (`Fig. 4–6`):**
  - Ép GBNF Schema trên Base 3B (`C3`) chỉ tăng `Guard Schema` lên `95%` nhưng **vẫn bịa `41.89%`** kỹ năng (`r = 0.2849`).
  - Dùng `Llama 3.1 8B` (`C5`, nặng gấp `2.6×`) chạy chậm hơn **`3.45×`** trên CPU (`37.37s` vs `10.83s`), bịa nhiều gấp **`2.3×`** (`11.67%` vs `5.13%`) và tương quan chuẩn vàng chỉ đạt `r = 0.5535` (kém xa `C4` `r = 0.8495`).
  - Ngoài ra, nhóm phát hiện lỗi GBNF của Ollama sắp xếp thuộc tính A→Z làm đảo `match_score` lên trước `sub_scores`; chuyển sang `format="json"` + Post-Guardrails giúp `C4` đạt `Guard Schema = 98.33%`.

---

### Câu 7: *"Tại sao chọn `MiniLM-L12-v2` (384 chiều) thay vì các model lớn như `BGE-M3`?"*
- **Trả lời:** Để chạy mượt trên phần cứng CPU phổ thông (`0 MB VRAM`), `MiniLM-L12-v2` chỉ chiếm **`~896 MB` RAM** (toàn tiến trình FastAPI) và encode `50` CV + `325` JD trong `8.73s` (nhanh gấp `3.3×` so với `multilingual-e5-small` `28.75s`), giúp phễu `fast-filter` `3.320` CV đạt **`39.79 ms`**.

---

### Câu 8: *"Hệ thống có thực sự chạy 100% cục bộ không, còn `edge-tts` và DeepSeek thì sao?"*
- **Trả lời minh bạch:** Ba lõi AI cốt lõi — Xếp hạng Hybrid (`MiniLM`), Đánh giá ATS/STAR (`smartcv-ats-3b` / `qwen2.5:3b` qua Ollama) và Nhận dạng giọng nói (`faster-whisper base int8`) — chạy **100% offline trên CPU**, không cần Internet. `edge-tts` là dịch vụ tổng hợp giọng nói (có `SHA-256` Cache giúp Hit đạt `7.60 ms`), còn `DeepSeek` đóng vai trò cấu hình đối chứng Cloud (mọi dữ liệu gửi đi đều phải qua lớp `PiiRedactionGuard`).

---

### Câu 9: *"Trong thực nghiệm STAR (`RQ3`), mô hình cục bộ và Cloud có nhược điểm gì?"*
- **Trả lời trung thực (`Fig. 7`):** `S2_Qwen3B_JSON` (đang chạy trên web) an toàn (`HMIR = 0.0%`, `Schema = 100%`, `P50 = 6.32s`) nhưng bị **neo trần `70` điểm** ở Nhóm A và B. Ngược lại, Cloud `S4_DeepSeek` phân tầng điểm rất tốt (`A=90.5 / B=70.0`) nhưng lại tự bịa thêm số liệu định lượng trong **`15.0%` (`3/20`)** câu viết lại tiếng Anh (`HMIR`), chứng minh cần bước hậu kiểm/cảnh báo người dùng.

---

### Câu 10: *"Toàn bộ hệ thống chạy trên máy sinh viên phổ thông tốn bao nhiêu tài nguyên và có tái lập được kết quả không?"*
- **Trả lời (`Fig. 9` & Phụ lục A):** Trên máy CPU `16` luồng / `15.42 GB` RAM (`0 MB VRAM`), tổng cụm `FastAPI + Ollama` chỉ chiếm **`~3.03 GB` RAM**, chịu tải `N=20` đồng thời với `0%` lỗi (`~10.74 RPS`). Mọi bảng số liệu và 9 hình 300 DPI đều tái lập tự động qua các script trong `tests/` và `nckh/scripts/generate_nckh_charts.py` với `seed = 2026` và `SHA-256` cố định.
