# BÁO CÁO THỰC NGHIỆM BENCHMARK HTTP END-TO-END (NCKH RQ4 — FASTAPI + OLLAMA)

> **Mã hạng mục:** NCKH Trụ cột 4 (`RQ4 — System Performance, Latency & Resource Trade-off`)  
> **Ngày đo thực tế:** 24/11/2026  
> **Chế độ thực thi:** **Live HTTP Subprocess (`uvicorn main:app` trên `127.0.0.1:8019`) + Ollama cục bộ (`127.0.0.1:11434`)** — khắc phục triệt để hạn chế đo in-process của `SMARTCV-18`.  
> **Script tái lập:** [tests/benchmark_http_e2e_rq4.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/benchmark_http_e2e_rq4.py) | **Unit Test:** [tests/test_benchmark_http_e2e_rq4.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/test_benchmark_http_e2e_rq4.py)  
> **Dữ liệu đo thô:** [tests/results_rq4_e2e.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/results_rq4_e2e.json)

---

## 1. MÔI TRƯỜNG PHẦN CỨNG & PHƯƠNG PHÁP ĐO

* **Thiết bị đo:** Windows (`AMD64`, **16 luồng CPU logic**, **15.42 GB RAM vật lý**), Python `3.11.9`, **không sử dụng GPU rời (`VRAM = 0.0 MB`)**.
* **Đo tài nguyên tách biệt theo cây tiến trình (`Process Tree RSS`):** Sử dụng Win32 API `CreateToolhelp32Snapshot` + `GetProcessMemoryInfo` để cộng chính xác toàn bộ RAM (`WorkingSetSize`) của tiến trình cha + con cho riêng **FastAPI** và riêng **Ollama**, đối chiếu thêm với API nội bộ `/api/ps` của Ollama; CPU% hệ thống đo bằng độ chênh `GetSystemTimes` trong đúng cửa sổ tải.
* **Dữ liệu thử nghiệm:** CV sạch từ `Clean_CVs_PII_v2.json` (`pii_v2`), Vector Cache `3.320 × 384` (`CV_Vector_Cache_384d_v2.npy`) và 30 JD thật từ `jd_normalized_approved_v4.json`.
* **Thời gian khởi động lạnh FastAPI (`Cold Startup`):** **`21.80 giây`** (bao gồm nạp model `paraphrase-multilingual-MiniLM-L12-v2` và ma trận Vector Cache `pii_v2` `(3320, 384)` vào RAM; cổng `8019` tự động giải phóng sau khi kết thúc).

---

## 2. KẾT QUẢ THỰC NGHIỆM ĐỊNH LƯỢNG

### 2.1. Kịch bản 1 — Phễu lọc Vector Cache 3.320 CV (`/api/match/fast-filter`, `pii_v2`)

| Chỉ số (15 lượt HTTP liên tiếp trên 3.320 CV `pii_v2`) | HTTP End-to-End (ms) | Thời gian xử lý trong Server (ms) | Chênh lệch HTTP/JSON Overhead |
| :--- | :---: | :---: | :---: |
| Min | 22.95 | 18.00 | +4.95 ms |
| **Median (P50)** | **39.79** | **34.53** | **+5.26 ms** |
| P90 | 42.34 | 37.25 | +5.09 ms |
| **P95** | **44.40** | **39.26** | **+5.14 ms** |
| Mean | 37.35 | 32.59 | +4.76 ms |

* **Tài nguyên:** FastAPI Tree RSS = **`838.23 MB`** (Peak `1,125.38 MB`), CPU = `56.08%`.

---

### 2.2. Kịch bản 2 — So khớp Hybrid `v2.1`: Cold Cache vs Warm Cache (`/api/match/candidate-jobs`)

| Kích thước lô (Batch) | Cold Cache — 100% JD mới (Mean / P50 / P95) | Warm Cache — 100% LRU Hit (Mean / P50 / P95) | Hệ số tăng tốc (`Cold / Warm`) |
| :--- | :---: | :---: | :---: |
| **10 JD / request** (`v2.1`) | `454.74` / `417.49` / `551.38` ms | **`89.64`** / `90.22` / `95.08` ms | **5.07×** |
| **20 JD / request** (`v2.1`) | `751.33` / `763.95` / `768.44` ms | **`160.41`** / `157.02` / `179.40` ms | **4.68×** |

> Cơ chế **JD Vector In-Memory LRU Cache** rút ngắn độ trễ trung bình HTTP End-to-End xuống còn **~90 ms** cho 10 JD và **~160 ms** cho 20 JD (nhanh gấp **4.68× – 5.07×** so với trạng thái chưa có cache).

---

### 2.3. Kịch bản 3 — Kiểm thử Chịu tải Đồng thời HTTP (`Concurrency Stress Test`)

| Chế độ & Số người dùng đồng thời ($N$) | Tổng Request | Lỗi (%) | Thông lượng (RPS) | P50 (ms) | P95 (ms) | FastAPI Tree RSS (MB) | CPU hệ thống (%) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| Warm Cache 10 JD — **$N = 1$** | 2 | **0.0%** | 9.07 | 110.08 | 114.24 | 901.21 | 70.09% |
| Warm Cache 10 JD — **$N = 5$** | 10 | **0.0%** | 10.69 | 419.43 | 463.72 | 900.43 | 59.19% |
| Warm Cache 10 JD — **$N = 10$** | 20 | **0.0%** | **10.96** | 853.01 | 900.66 | 900.45 | 57.62% |
| Warm Cache 10 JD — **$N = 20$** | 40 | **0.0%** | 10.74 | 1,103.04 | 1,826.24 | 900.14 | 59.41% |
| **Cold Cache 10 JD mới — $N = 5$** *(worst-case)* | 5 | **0.0%** | 2.69 | 1,850.37 | 1,851.41 | 902.00 | 58.54% |

* **Nhận xét kỹ thuật:** Với 1 worker `uvicorn` trên CPU, thông lượng đạt trạng thái bão hòa ổn định quanh **`~10.7 – 11.0 RPS`** (0% lỗi kể cả ở $N=20$ đồng thời). Bộ nhớ RSS của FastAPI **đứng yên tuyệt đối ở `~900 MB`** xuyên suốt các mức tải (không có dấu hiệu rò rỉ bộ nhớ). Độ trễ tăng tuyến tính theo $N$ do các request xếp hàng chờ PyTorch CPU encode vector của CV; có thể mở rộng ngang tuyến tính bằng multi-worker `uvicorn` khi triển khai production.

---

### 2.4. Kịch bản 4 — Ollama Local Streaming (`qwen2.5:3b`, Thuần CPU — `0 MB VRAM`)

| Kích thước tác vụ (`qwen2.5:3b` Warm) | TTFT (ms) | Tổng độ trễ (ms) | Số token sinh | Tốc độ (TPS) | Ollama Process RSS (MB) | Model Footprint `/api/ps` (MB) | GPU VRAM (MB) | CPU (%) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Short** *(viết lại 1 bullet CV)* | **97.51** | 1,265.00 | 17 | **14.58 tok/s** | 2,132.14 | 2,067.92 | **0.0** | 60.80% |
| **Medium** *(đánh giá 3 điểm mạnh)* | **86.59** | 4,077.67 | 55 | **13.79 tok/s** | 2,131.04 | 2,067.92 | **0.0** | 64.56% |

---

## 3. TỔNG HỢP DẤU CHÂN TÀI NGUYÊN (SYSTEM FOOTPRINT) CHO PHẢN BIỆN HỘI ĐỒNG

* **Tổng RAM vận hành đồng thời toàn bộ kiến trúc Local Multi-Model (FastAPI + Ollama `qwen2.5:3b`):**
  $$\text{FastAPI (}\approx 0.90\text{ GB)} + \text{Ollama } \text{Qwen2.5-3B (}\approx 2.13\text{ GB)} \approx \mathbf{3.03\text{ GB RAM}}$$
* **Yêu cầu GPU rời:** **`0 MB VRAM`** (chạy thuần CPU trên máy tính phổ thông 8–16 GB RAM).
* **Đánh đổi trung thực cần nêu rõ:**
  * Khâu lọc ngữ nghĩa `fast-filter` (3.320 CV trong `~40 ms`) và `candidate-jobs` Warm (`~90 ms`) đạt thời gian thực tức thì.
  * Khâu sinh văn bản LLM cục bộ (`qwen2.5:3b`) cho phản hồi ký tự đầu tiên rất nhanh khi warm (**TTFT `< 100 ms`**) và đạt **`~13.8–14.6 tok/s`**, phù hợp hoàn toàn cho trải nghiệm streaming tương tác từng người dùng (nhưng khi có đồng thời nhiều người gọi LLM nặng nên sử dụng hàng đợi hoặc chuyển tuyến sang Cloud API đã qua lớp `PiiRedactionGuard`).
