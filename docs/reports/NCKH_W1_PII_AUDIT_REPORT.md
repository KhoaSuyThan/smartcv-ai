# BÁO CÁO KIỂM TOÁN ẨN DANH HÓA DỮ LIỆU CÁ NHÂN — PII SANITIZER v2 (NCKH TUẦN 1 / RQ4)

> **Mã hạng mục:** NCKH Tuần 1 — Cổng bảo mật dữ liệu (`Privacy Audit — RQ4`)  
> **Ngày thực hiện:** 24/11/2026  
> **Chế độ thực thi:** **100% cục bộ (Offline / Zero Cloud Egress)** — không gửi bất kỳ hồ sơ nào ra API đám mây.  
> **Script tái lập:** [tests/run_pii_sanitizer_v2_audit.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/run_pii_sanitizer_v2_audit.py) & [AiMatchService/pii_extractor.py](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/pii_extractor.py)  
> **Dữ liệu kiểm toán thô:** [tests/pii_audit_results_v2.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/pii_audit_results_v2.json)  
> **Mã băm toàn vẹn tập sạch (`Data/nckh/Clean_CVs_PII_v2.json`):** `48b2933bc3b1f17c19f386ea98c98cffdc3e07856b7330829fddfaba98e392ee` *(lưu cục bộ, loại khỏi Git qua `.gitignore` để bảo vệ quyền riêng tư)*  
> **Tập 100 CV mẫu để rà soát thủ công (`Human Spot-Check`):** `Data/nckh/pii_audit_sample_100_for_human_review.json` *(gitignored, `seed = 42`)*

---

## 1. BỐI CẢNH & MỤC TIÊU KIỂM TOÁN

Trước khi sử dụng kho **3.320 CV thật** (`Data/Clean_Anonymized_CVs.json`: 1.660 tiếng Anh, 1.344 tiếng Việt, 190 song ngữ, 126 chưa xác định) cho các thực nghiệm xếp hạng (Tuần 2–3) và đối chứng Cloud SOTA API (Tuần 4–6), nhóm tiến hành rà soát mức độ rò rỉ thông tin định danh cá nhân (PII) còn sót lại sau bộ lọc cơ bản v1 (chỉ dùng 3 biểu thức regex cho Email, SĐT cơ bản và URL chuẩn).

Nghiên cứu đặt mục tiêu kiểm chứng:
1. Định lượng tỷ lệ rò rỉ PII tồn dư của bộ lọc **v1** so với **PII Sanitizer v2** (7 lớp lọc cục bộ kết hợp từ điển ~115 họ Việt Nam + ngữ cảnh bố cục CV PDF + lớp bảo vệ từ khóa công nghệ).
2. Định lượng tỷ lệ **bảo toàn từ khóa kỹ thuật IT (`Tech Keyword Preservation`)** trên danh mục 97 từ khóa chuẩn ([tech_keywords.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/AiMatchService/tech_keywords.json)) nhằm đảm bảo ẩn danh PII không làm suy giảm tín hiệu chuyên môn của hồ sơ.

---

## 2. KẾT QUẢ ĐỐI CHỨNG PII SANITIZER v1 vs v2

### 2.1. Trên toàn bộ kho 3.320 CV (`full_corpus_3320_audit`)

| Loại thực thể PII | Số CV còn lọt ở v1 | Tỷ lệ rò rỉ v1 (%) | Số CV còn lọt ở v2 | Tỷ lệ rò rỉ v2 (%) | Mức giảm tương đối (%) | Tổng thực thể v2 đã ẩn danh thêm |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **Email** *(ngắt dòng PDF)* | 20 | 0.60% | **0** | **0.00%** | 100.00% | 20 |
| **Số điện thoại** *(ngoặc/dị dạng)* | 517 | 15.57% | **2** | **0.06%** | 99.61% | 548 |
| **Ngày tháng năm sinh (DOB)** | 1.412 | 42.53% | **0** | **0.00%** | 100.00% | 1.419 |
| **URL & MXH dị dạng** *(vd: `www.facebook/...`)* | 413 | 12.44% | **0** | **0.00%** | 100.00% | 2.236 |
| **Địa chỉ cá nhân** *(Quận/Phường/Chung cư/TP)* | 2.933 | 88.34% | **0** | **0.00%** | 100.00% | 3.965 |
| **Họ tên thật ứng viên (VN)** | 2.080 | 62.65% | **0** | **0.00%** | 100.00% | 2.245 |
| **Người tham chiếu (`References`)** | 66 | 1.99% | **0** | **0.00%** | 100.00% | 108 |
| **Tổng hợp: Có ít nhất 1 PII (`any_pii`)** | **3.148** | **94.82%** | **2** | **0.06%** | **99.94%** | **10.541 thực thể** |

> **Ghi chú về 2 bản ghi tồn dư (`0.06%`):** Kết quả truy vết chi tiết trong `residual_v2_cases_full_corpus` cho thấy cả 2 trường hợp còn cờ `phone` (`index 1725` và `index 1726`) thực chất là **2 bản ghi trùng lặp của cùng 1 hồ sơ (`cv_id = "2305"`)** trong tập dữ liệu gốc.

### 2.2. Trên tập mẫu phân tầng 100 CV (`seed = 42`: 50 EN, 40 VI, 6 Mixed, 4 Unknown)

> Tập 100 CV phân tầng theo đúng tỷ lệ ngôn ngữ của toàn bộ kho 3.320 CV được chọn làm **tập đánh giá độc lập phục vụ rà soát thủ công bởi con người (`Human Spot-Check`)**, đã xuất sẵn đối chiếu `v1_excerpt` vs `v2_excerpt` kèm trường `human_audit_status: "PENDING"` tại `Data/nckh/pii_audit_sample_100_for_human_review.json`.

| Loại thực thể PII | v1 (Số CV / %) | v2 (Số CV / %) | Mức giảm tương đối |
| :--- | :---: | :---: | :---: |
| Email | 0 (0.0%) | **0 (0.0%)** | — |
| Số điện thoại | 22 (22.0%) | **0 (0.0%)** | 100.0% |
| Ngày sinh (DOB) | 37 (37.0%) | **0 (0.0%)** | 100.0% |
| URL & MXH dị dạng | 16 (16.0%) | **0 (0.0%)** | 100.0% |
| Địa chỉ cá nhân | 91 (91.0%) | **0 (0.0%)** | 100.0% |
| Họ tên thật ứng viên | 60 (60.0%) | **0 (0.0%)** | 100.0% |
| Người tham chiếu | 1 (1.0%) | **0 (0.0%)** | 100.0% |
| **Tổng hợp (`any_pii`)** | **93 (93.0%)** | **0 (0.0%)** | **100.0%** |

---

## 3. PHÂN TÍCH KỸ THUẬT & BÀI HỌC BẢO TOÀN TỪ KHÓA CÔNG NGHỆ

Một phát hiện thực nghiệm đáng giá trong quá trình kiểm thử vòng lặp đầu tiên của v2:
* **Vòng lặp 1 (trước khi bổ sung Tech Whitelist):** Bộ lọc `GENERIC_URL_PATTERN` với hậu tố `.net`/`.io` đã **xóa nhầm 75 / 1.432 từ khóa kỹ thuật** trên tập 100 CV (tỷ lệ bảo toàn chỉ đạt `94.763%`), chủ yếu là **`ASP.NET`**, **`ASP.NET Core`**, **`.NET`** (do đuôi `.net` trùng TLD tên miền) và một số dòng mô tả đồ án chứa chữ *"học đường"* bị khớp nhầm với mẫu *"đường ..."* của địa chỉ nhà.
* **Vòng lặp 2 (sau khi bổ sung `TECH_DOMAIN_WHITELIST` và `TECH_LINE_GUARD`):**
  * **Trên toàn bộ 3.320 CV (`tech_keyword_preservation_full_3320`):** Tổng số từ khóa kỹ thuật trước khi lọc là **46.037 từ khóa**, số từ khóa khác biệt sau v2 là **220** $\Rightarrow$ **Tỷ lệ bảo toàn toàn kho đạt `99.522%`**.
  * **Trên tập mẫu phân tầng 100 CV (`tech_keyword_preservation_100_sample`):** Tổng số từ khóa trước khi lọc là **1.432**, số khác biệt là **7** $\Rightarrow$ **Tỷ lệ bảo toàn đạt `99.511%`** (độ sai lệch giữa mẫu 100 CV và toàn kho 3.320 CV chỉ là `0.011%`, xác nhận tính đại diện thống kê của mẫu phân tầng).
  * **Phân rã nguyên nhân 220 khác biệt trên toàn bộ 3.320 CV (`top_diff_keywords`):**
    * Nhóm liên kết cá nhân chủ đích ẩn danh (`GitHub`: 55, `GitLab`: 35, `Git`: 15): Bắt nguồn từ các đường dẫn hồ sơ cá nhân chứa tên thật/username (ví dụ `github.com/nguyenvana`) được che sang `[ANONYMIZED_LINK]` là hành vi **đúng mục tiêu bảo mật**.
    * Nhóm từ đồng âm nằm trong địa chỉ hoặc tên riêng (`Go`: 57 — chủ yếu từ cụm địa danh *"Go Vap"* ở TP.HCM; `AI`: 17; `REST`: 1; `Express`: 1): Xảy ra do địa chỉ thật bị che toàn dòng, không làm mất kỹ năng lập trình cốt lõi.
    * Nhóm cạnh biên còn lại (`.NET`: 20, `SQL Server`: 13, `AWS`: 3): Chiếm chưa tới `0.08%` tổng số 46.037 từ khóa trên toàn kho 3.320 CV.

---

## 4. LỚP LÁ CHẮN THỜI GIAN THỰC TRÊN BACKEND C#

Bên cạnh bộ lọc Python xử lý kho dữ liệu nghiên cứu, hệ thống đã tích hợp lớp [PiiRedactionGuard.cs](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Services/PiiRedactionGuard.cs) trực tiếp vào luồng gọi Cloud API trong [GeminiService.cs](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/Services/GeminiService.cs):
* **Tuyến Local Ollama:** Dữ liệu không rời khỏi máy cục bộ nên giữ nguyên toàn vẹn ngữ cảnh.
* **Tuyến Cloud API (Gemini / Groq / DeepSeek / Grok / Claude):** Mọi `prompt` tự động đi qua `PiiRedactionGuard.SanitizeForCloud(prompt)` để che Email, SĐT, Ngày sinh, CCCD và URL MXH trước khi truyền qua mạng.

---

## 5. GIỚI HẠN HỌC THUẬT CẦN GHI NHẬN TRUNG THỰC

1. **Đánh giá tự động dùng cùng họ quy tắc (Self-Consistent Audit):** Con số `0.0%` trên mẫu 100 CV và `0.06%` trên 3.320 CV phản ánh độ triệt để của bộ quy tắc theo các mẫu PII đã định nghĩa (Email, SĐT, DOB, URL, Địa chỉ VN, Họ tên VN trong từ điển ~115 họ).
2. **Trường hợp ngoại lệ tiềm ẩn:** Các tên nước ngoài không có trong từ điển họ Việt Nam, biệt danh viết thường hoặc địa chỉ viết tắt không chuẩn vẫn có thể tồn tại với tỷ lệ nhỏ. Do đó, trước khi công bố bất kỳ đoạn trích CV nào trong phụ lục báo cáo NCKH, nhóm vẫn áp dụng bước **rà soát thủ công (Human Spot-Check)** để đảm bảo tuân thủ tuyệt đối Nghị định 13/2023/NĐ-CP.
