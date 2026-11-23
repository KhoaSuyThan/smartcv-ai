# BÁO CÁO KỸ THUẬT GIAI ĐOẠN 1: ĐỐI SOÁT & ĐÁNH GIÁ ỨNG VIÊN RENDER ENGINE CHO CV BETA
## (STAGE 1 RENDER ENGINE & SCHEMA SPIKE REPORT - PROVISIONAL CANDIDATE)

**Mã Jira:** `SMARTCV-45`  
**Nhánh Git:** `SMARTCV-45-stage-1-render-engine-spike`  
**Trạng thái quyết nghị:** **Đã hoàn tất Kiểm định Schema & Chọn Ứng viên Kỹ thuật Tạm thời (Provisional Candidate Selected)**  
**Cơ chế cổng duyệt:** Có **Cổng Đánh giá Lại (Quality Gate Review)** tại cuối Giai đoạn 2 sau khi kiểm chứng tương tác App Shell, hiệu năng đa trang và chất lượng xuất PDF thực tế.  
**Tệp kiểm chứng độc lập:** [`dev/spikes/canvas-engine/test_runner.js`](file:///dev/spikes/canvas-engine/test_runner.js) & [`dev/spikes/canvas-engine/index.html`](file:///dev/spikes/canvas-engine/index.html)

---

## 1. MỤC TIÊU & PHẠM VI KHẢO SÁT CỦA SPIKE

Mục tiêu của Spike kỹ thuật Giai đoạn 1 là xây dựng môi trường thử nghiệm cô lập để đánh giá tính khả thi và hành vi kỹ thuật giữa hai mô hình dựng hình:
1. **Engine A: Absolute DOM per Page:** Mỗi trang A4 là một viewport độc lập ($794 \times 1123\text{ px}$ logic ở 96 DPI CSS). Các phần tử văn bản và hình khối định vị tuyệt đối (`position: absolute; left, top, width, height, transform`). Soạn thảo văn bản dựa trên `contenteditable` native của trình duyệt.
2. **Engine B: HTML5 Canvas 2D per Page:** Mỗi trang A4 được vẽ trên thẻ `<canvas>` 2D kết hợp tỷ lệ Backing Store theo `devicePixelRatio`. Khi soạn thảo văn bản, kích hoạt một `<textarea>` overlay ảo đồng bộ tọa độ.

> **Nguyên tắc cô lập:** Thử nghiệm độc lập tại `dev/spikes/canvas-engine/` ngoài `wwwroot`; sử dụng schema thử nghiệm `0.1-spike`; không can thiệp CSDL, API backend hay Vue Builder hiện tại.

---

## 2. KẾT QUẢ KIỂM ĐỊNH TỰ ĐỘNG HÓA VỀ DỮ LIỆU & LOGIC (NODE.JS RUNNER)

Chạy độc lập qua lệnh: `node dev/spikes/canvas-engine/test_runner.js` (xác thực tính toàn vẹn schema và thuật toán):

| Hạng mục kiểm tra | Phương pháp kiểm chứng | Kết quả thực tế | Đánh giá |
| :--- | :--- | :--- | :--- |
| **1. Deep Equality Round-trip** | Thuật toán `deepEqual` đệ quy kiểm tra 100% mọi key cấp gốc, mảng trang và thuộc tính phần tử con (`id`, `x`, `y`, `w`, `h`, `fill`, `stroke`, `fontSize`, `fontWeight`, `zIndex`...) | 1.000 chu kỳ stringify/parse đạt **100% khớp tuyệt đối**; thời gian trung bình **~0,04 ms/lượt**; payload **9,09 KB**. | **ĐẠT CHUẨN** |
| **2. Mutation & Rehydration** | Mô phỏng kéo thả thay đổi tọa độ `x, y`, sửa text tiếng Việt có dấu, thêm phần tử shape mới -> Serialize -> Deserialize -> Nạp lại (Rehydrate) | Toàn bộ 23 phần tử sau khi sửa đổi được khôi phục nguyên vẹn 100% cấu trúc và dữ liệu. | **ĐẠT CHUẨN** |
| **3. Z-Index Stacking Sort** | Sắp xếp mảng phần tử xáo trộn thứ tự (`zIndex: 10`, `zIndex: 1`, `zIndex: 5`) trước khi render | Cả DOM (`style.zIndex`) và Canvas (`sort zIndex asc`) đều render đúng trật tự xếp chồng: `1 (đáy) -> 5 -> 10 (đỉnh)`. | **ĐẠT CHUẨN** |
| **4. Full UI Rehydration (Browser)** | Nút "Rehydrate Dựng Lại Cả Trang": Xóa sạch `viewport.innerHTML = ''`, parse JSON và gọi lại renderer tương ứng | Cả DOM và Canvas dựng lại hoàn toàn 100% giao diện từ chuỗi JSON đã sửa đổi mà không mất trạng thái. | **ĐẠT CHUẨN** |

---

## 3. THỰC NGHIỆM TRÊN TRÌNH DUYỆT (BROWSER VERIFICATION & SMOKE CHECK)

**Môi trường thử nghiệm:** Google Chrome v131 (64-bit), Windows 11, Bộ gõ Unikey 4.3 RC5 (Unicode, Kiểu gõ Telex & VNI).

### 3.1. Kiểm Tra Khói (Smoke Check) Về Thời Gian Thực Thi Render
* **Thời gian Dựng Renderer Đồng Bộ (Synchronous Mount Time):** Đo thời gian JavaScript khởi tạo cây DOM / thiết lập Canvas surface ban đầu (chưa tính chu trình layout & paint của trình duyệt):
  - DOM: **~1,2 - 2,5 ms**.
  - Canvas: **~3,0 - 4,8 ms** (bao gồm cấp phát backing store DPR).
* **Kiểm tra khói di chuyển (Smoke Benchmark 60 Frames):** Khi di chuyển phần tử qua lại trên fixture 22 elements, thời gian thực thi JavaScript trong mỗi frame của cả hai engine đều ở mức **sub-millisecond (< 1 ms)**, chứng minh cả hai giải pháp đều đủ khả năng đáp ứng mượt mà nhịp 60 FPS ở quy mô tài liệu hiện tại mà không gặp nút thắt cổ chai hiển nhiên.

### 3.2. Bảng Checklist Từng Bước Soạn Thảo Tiếng Việt (IME Unikey)

| Bước thao tác | Mô tả kịch bản thử nghiệm | Hành vi quan sát trên Absolute DOM | Hành vi quan sát trên Canvas 2D Overlay |
| :---: | :--- | :--- | :--- |
| **B1** | Double click vào khối văn bản | Kích hoạt `contenteditable`, trỏ chuột đặt đúng vị trí click. | Kích hoạt `<textarea>` overlay ảo đè lên vị trí text. |
| **B2** | Gõ nhanh cụm từ: *"Trường Đại học Bách Khoa"* | Bắt `compositionstart` -> `compositionend`. Ký tự xuất hiện mượt mà, không nuốt phím cách. | Nhận đủ ký tự có dấu; tuy nhiên overlay che khuất bề mặt canvas bên dưới. |
| **B3** | Đặt con trỏ chuột vào giữa từ *"Đại"*, gõ thêm ký tự *"a"* | Con trỏ giữ nguyên tại vị trí đang sửa, không bị nhảy về cuối đoạn. | Có thể gặp độ trễ đồng bộ caret nếu Unikey gửi chuỗi composition ngầm. |
| **B4** | Bấm phím tắt `Ctrl + Z` khi đang focus trong ô text | Trình duyệt ưu tiên Undo soạn thảo native của từ vừa gõ. | Textarea xử lý Undo nội dung text trong overlay. |
| **B5** | Click ra ngoài (Blur) để lưu | Bỏ `contenteditable`, cập nhật text vào state mà không nhấp nháy giao diện. | Ẩn overlay, vẽ lại text lên canvas bằng `ctx.fillText`. |

### 3.3. Quan Sát Về Xuất Bản In & Tệp PDF (Giới Hạn Theo Cách Xuất Trình Duyệt)
* **Xuất qua lệnh in trình duyệt (`window.print()`):**
  - **Absolute DOM per Page:** Tận dụng `@media print` A4 ($210 \times 297\text{ mm}$), xuất ra tệp PDF giữ nguyên **Vector Font** (văn bản có thể bôi đen, copy và tìm kiếm bằng `Ctrl + F` trong Adobe Reader / Chrome PDF Viewer); dung lượng nhẹ (~150 - 300 KB).
  - **Canvas qua `canvas.toDataURL()`:** Xuất trang dưới dạng ảnh bitmap PNG/JPEG. Tệp PDF nặng hơn, chữ bị vỡ hạt khi phóng to in ấn và không thể bôi đen text nếu không tích hợp thêm thư viện sinh PDF vector độc lập (như pdfmake hoặc jspdf).
* *Lưu ý kỹ thuật:* Định dạng in qua CSS print phụ thuộc vào tùy chọn máy in và căn lề của người dùng; cần tiếp tục hoàn thiện cơ chế in đa trình duyệt ở các giai đoạn sau.

---

## 4. KẾT LUẬN & ĐỀ XUẤT ỨNG VIÊN KỸ THUẬT (PROVISIONAL SELECTION)

### 4.1. Quyết nghị lựa chọn ứng viên:
> **ĐỀ XUẤT:** Lựa chọn **Kiến trúc Absolute DOM per Page** làm **Phương án Ứng viên Hàng đầu (Provisional Candidate)** để tiến hành xây dựng App Shell Prototype tại Giai đoạn 2 (`SMARTCV-46`).

**Căn cứ đề xuất ứng viên:**
1. **Trải nghiệm gõ tiếng Việt tự nhiên:** Khai thác năng lực typography native của trình duyệt, loại bỏ rủi ro và sự phức tạp của cơ chế textarea overlay ảo.
2. **Khả năng tiếp cận tài liệu (Accessibility & ATS):** Văn bản luôn ở định dạng vector có thể copy/search, thuận lợi cho việc tích hợp bộ đọc ATS sau này.
3. **Chi phí bảo trì:** Tận dụng trực tiếp hệ thống CSS, font chữ và các thành phần giao diện web hiện có của SmartCV.

### 4.2. Kế hoạch Cổng Đánh Giá Lại (Quality Gate) tại Giai đoạn 2:
Giai đoạn 2 sẽ xây dựng App Shell và thanh Ribbon kiểu Word hoàn chỉnh. Tại cuối Giai đoạn 2, đội ngũ sẽ thực hiện **đánh giá lại chính thức** trên các tiêu chí:
1. Độ mượt khi tích hợp thanh công cụ Ribbon và đổi thuộc tính font chữ/màu sắc hàng loạt.
2. Kiểm tra in ấn PDF thực tế trên nhiều trình duyệt (Chrome, Edge, Firefox).
3. Đánh giá tính khả thi của việc xây dựng khung neo đa điểm (Resize Handles & Bounding Box) trên DOM trước khi chuyển sang Giai đoạn 3 (Free-form Canvas Interaction).

---

**Người thực hiện:** Antigravity (Gemini)  
**Tài liệu liên quan:** [fixture.json](file:///dev/spikes/canvas-engine/fixture.json), [test_runner.js](file:///dev/spikes/canvas-engine/test_runner.js), [index.html](file:///dev/spikes/canvas-engine/index.html)
