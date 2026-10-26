# KẾ HOẠCH HIỆU CHỈNH TOÀN DIỆN V3 (CHỐT ĐỢT RÀ SOÁT 333 BÀI JD)
**Ngày lập:** 26/10/2026  
**Mục tiêu:** Xử lý dứt điểm 5 phản biện của người dùng trên tập 136 candidate Backlog:
1. Đồng bộ số liệu báo cáo: 105 `BACKLOG_SECTIONED_EXTRACTION` + 31 `BACKLOG_SINGLE_EXTRACTION` = 136 candidate (từ 54 bài cha).
2. Xóa bỏ triệt để 5 dòng chứa mã số bài viết CMS (`14601662`, `14600691`, `14600610`, `14600559`, `14600457`) lọt vào requirements/benefits.
3. Sửa ánh xạ kỹ năng: Loại bỏ kỹ năng hạ tầng `Networking` bị bắt nhầm từ ngữ cảnh kinh doanh ("mạng lưới khách hàng", "mạng lưới đại lý").
4. Chuẩn hóa chức danh gọn, chuẩn: Bóc tách triệt để tiền tố "Thông tin tuyển dụng", "Tuyển dụng :" (ví dụ: `IoT Sales Executive`, `IoT Deployment Engineer`, `Mobile Developer`, `Sales Executive`).
5. Phân định file staging: Giữ `backlog_105_normalized_v1.json` (105 bản ghi lịch sử V1), lưu bản sạch chuẩn hóa 136 JD tại `Data/normalized/backlog_candidates_normalized_v2.json`.

---

## CÁC BƯỚC THỰC HIỆN

### Bước 1: Khắc phục 5 mã CMS sót lại
- Trong bộ lọc dòng của `responsibilities`, `requirements`, `benefits`:
  - Thêm điều kiện: `if re.match(r'^\s*\d{7,10}\s*$', text): continue`.

### Bước 2: Tinh chỉnh Regex Kỹ năng Networking & Ngữ cảnh
- Tinh chỉnh regex cho `Networking`:
  - Chỉ match với: `mạng máy tính`, `mạng lan`, `mạng wan`, `mạng nội bộ`, `quản trị mạng`, `hạ tầng mạng`, `networking`, `cisco`, `ccna`, `vlan`.
  - Chặn triệt để `mạng lưới`, `mạng xã hội`, `mạng lưới khách hàng`, `mạng lưới đại lý`.

### Bước 3: Chuẩn hóa Chức danh (Role Title Sanitization)
- Loại bỏ các tiền tố thông báo: `THÔNG TIN TUYỂN DỤNG ...`, `TUYỂN DỤNG : ...` khỏi `role_title_original`.
- Bổ sung taxonomy ánh xạ các chức danh chuyên biệt:
  - `Nhân viên Sales IoT` -> `IoT Sales Executive`
  - `Kỹ sư IoT (Nhân viên Triển khai Giải pháp)` -> `IoT Deployment Engineer`
  - `Lập Trình Viên Mobile (Android + iOS + Windows Phone)` -> `Mobile Developer`
  - `Nhân viên Kinh doanh` -> `Sales Executive`
  - `Web Developer` -> `Web Developer`

### Bước 4: Tái cấu trúc & Đồng bộ File Dữ liệu
- Xuất file staging chuẩn: `Data/normalized/backlog_candidates_normalized_v2.json` (136 JD sạch).
- Khôi phục `Data/normalized/backlog_105_normalized_v1.json` về đúng 105 bản ghi V1 lịch sử.
- Chạy validator kiểm tra độc lập 8 tiêu chí.

### Bước 5: Cập nhật Báo cáo Kiểm toán V2 & Nhật ký
- Cập nhật số liệu trong `Data/normalized/backlog_333_audit_and_harvest_report_v2.md`:
  - 105 candidate sectioned + 31 candidate single = 136 candidate.
  - Xác nhận 0 mã CMS, 0 semantic false positive, 100% role title chuẩn.
- Cập nhật `CHANGELOG.md` và `AI_USAGE_LOG.md`.
