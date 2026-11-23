# HƯỚNG DẪN KIỂM THỬ CHỨC NĂNG — SMARTCV-19
## Bảng Kanban Theo Dõi Ứng Tuyển Tự Động

Tài liệu này hướng dẫn kiểm thử đầy đủ cả **tự động (Unit Test / Build)** lẫn **thủ công (QA / Demo bảo vệ)** cho tính năng **Bảng Kanban theo dõi ứng tuyển tự động (`SMARTCV-19`)**.

---

## 1. Chuẩn bị Môi trường & Dữ liệu

1. **Cập nhật Cơ sở dữ liệu:**
   - Khởi chạy ứng dụng bằng `dotnet run`. Hệ thống tự động gọi `KanbanDatabaseInitializer.EnsureSchemaAndSeedAsync()` trong `Program.cs` để tạo 3 bảng (`ApplicationTrackers`, `ApplicationStatusHistories`, `UserKanbanConfigs`) và đồng bộ dữ liệu có sẵn.
   - Hoặc chạy file [SMARTCV_19_Application_Kanban_Schema.sql](file:///DtbDoAnCS/SMARTCV_19_Application_Kanban_Schema.sql) trên SSMS.
2. **Tài khoản mẫu (mật khẩu chung `Test@123`):**
   - `ungvienA@smartcv.test` (Ứng viên A — có sẵn thẻ trải đủ 5 cột)
   - `ungvienB@smartcv.test` (Ứng viên B — dùng test chống IDOR)
   - `recruiter@smartcv.test` (Nhà tuyển dụng — dùng để tạo các thay đổi tự động đẩy thẻ sang cột mới)

---

## 2. Kiểm thử Tự động (Automated Verification)

```powershell
# 1. Chạy Unit Test logic Kanban tự động (ánh xạ trạng thái, phát hiện chuyển cột realtime, bộ lọc, monogram, XSS)
node --test tests/application_kanban.test.mjs

# 2. Kiểm tra biên dịch Backend .NET Core
dotnet build
```

**Tiêu chuẩn đạt:**
- `tests/application_kanban.test.mjs`: `6/6` test cases PASS (`0` fail).
- `dotnet build`: `0 Error(s)`.

---

## 3. Bộ Kịch bản Kiểm thử Thủ công (Manual QA Checklist)

Truy cập đường dẫn `/Account/Applications` (hoặc `/ApplicationTracker`, hoặc **Ứng tuyển → Bảng Kanban ứng tuyển**).

| Mã TC | Tên kịch bản | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- |
| **TC-01** | **Lưu quan tâm tự động vào cột `Đang quan tâm`** | 1. Đăng nhập `ungvienA@smartcv.test`.<br>2. Vào `/Home/Jobs` (hoặc `/Home/Details/{id}` của 1 tin mới) và bấm **Lưu quan tâm vào Kanban**.<br>3. Mở `/Account/Applications`. | - Tin vừa lưu xuất hiện tự động ở cột **Đang quan tâm** với nút **Nộp CV** và **Bỏ lưu**. |
| **TC-02** | **Bỏ lưu trực tiếp trên thẻ `Đang quan tâm`** | 1. Bấm nút **Bỏ lưu** ngay trên 1 thẻ ở cột **Đang quan tâm**.<br>2. Bấm `F5` tải lại trang. | - Thẻ biến mất ngay lập tức không cần tải lại trang và không xuất hiện lại sau khi `F5`. |
| **TC-03** | **Tự động chuyển `Đang quan tâm` → `Đã nộp` khi ứng tuyển** | 1. Trên thẻ ở cột **Đang quan tâm**, bấm **Nộp CV** (hoặc mở trang `/Home/Details/{id}`).<br>2. Chọn CV và bấm **Ứng tuyển nhanh 1-Click**. | - Thẻ tự động chuyển từ **Đang quan tâm** sang **Đã nộp** (badge `Chờ phản hồi`) kèm ghi nhận vào lịch sử. |
| **TC-04** | **Tự động chuyển `Đã nộp` → `Phỏng vấn` (kèm Realtime SignalR)** | 1. Mở 2 tab/trình duyệt: Tab 1 đăng nhập `ungvienA@smartcv.test` mở sẵn `/Account/Applications`; Tab 2 đăng nhập `recruiter@smartcv.test` mở `/Jobs/Candidates/{jobId}`.<br>2. Ở Tab 2, Nhà tuyển dụng bấm **Duyệt → Đặt lịch phỏng vấn** cho đơn `Pending` của Ứng viên A. | - Ở Tab 1 (Ứng viên), không cần nhấn F5: thẻ tự động nhảy sang cột **Phỏng vấn**, phát sáng highlight viền xanh, hiện Toast thông báo và hộp tím hiển thị giờ phỏng vấn + nút **Xem lịch PV**. |
| **TC-05** | **Tự động chuyển `Phỏng vấn` → `Offer / Đã nhận`** | 1. Từ Tab Nhà tuyển dụng, bấm **Mời nhận việc** và gửi Offer cho đơn ở bước trên. | - Bảng Kanban của Ứng viên tự động chuyển thẻ sang cột **Offer / Đã nhận**, hiện hộp mức lương Offer + nút **Xem Offer**. |
| **TC-06** | **Tự động xử lý khi Ứng viên phản hồi Offer** | 1. Ở cột **Offer / Đã nhận**, bấm **Xem Offer**.<br>2. Thử **Đồng ý nhận việc** (trên 1 đơn) hoặc **Từ chối Offer** (trên 1 đơn khác). | - Đồng ý: thẻ giữ ở **Offer / Đã nhận** với nhãn `Bạn đã đồng ý nhận việc`.<br>- Từ chối: thẻ tự động chuyển sang cột **Từ chối / Đã đóng** (`Đã từ chối Offer`). |
| **TC-07** | **Tự động chuyển `Đã nộp` → `Từ chối / Đã đóng` khi NTD từ chối hoặc Ứng viên hủy đơn** | 1. Trên 1 thẻ `Đã nộp` (`Pending`/`Reviewing`), bấm nút **Hủy đơn**.<br>2. Hoặc bên Nhà tuyển dụng bấm **Từ chối** đơn của ứng viên. | - Thẻ tự động chuyển sang cột **Từ chối / Đã đóng** và lưu nguyên nhân vào timeline lịch sử. |
| **TC-08** | **Chặn tuyệt đối chuyển cột thủ công (Anti-Bypass)** | 1. Kiểm tra UI: không còn kéo thả hay menu chuyển cột thủ công.<br>2. Mở DevTools Console và gửi `POST /api/application-tracker/move` (kèm CSRF token hợp lệ). | - Server trả về `HTTP 403 Forbidden`: từ chối mọi thao tác đổi cột thủ công, bảo toàn dữ liệu đồng bộ thật. |
| **TC-09** | **Lọc theo CV, Job, từ khóa & nguồn trạng thái** | 1. Thử lọc bằng ô tìm kiếm, dropdown **Tất cả CV** (kể cả `Chưa gắn CV`), **Tất cả vị trí**, **Tất cả nguồn**.<br>2. Bấm **Đặt lại**. | - Số thẻ và bộ đếm cột cập nhật tức thì (dạng `x/tổng`), bấm **Đặt lại** khôi phục đầy đủ. |
| **TC-10** | **Chi tiết thẻ, Gán CV dự kiến, Ghi chú & Timeline tự động** | 1. Bấm nút **Chi tiết** (hoặc `Tab` + `Enter` trên thẻ).<br>2. Nhập **Ghi chú cá nhân** → **Lưu ghi chú**.<br>3. Đối với thẻ ở **Đang quan tâm**, chọn **CV liên kết**; đối với thẻ đã nộp, kiểm tra ô chọn CV bị khóa. | - Ghi chú lưu bền vững sau `F5` và hiện preview trên thẻ.<br>- Timeline hiển thị đầy đủ các mốc chuyển cột tự động kèm thời gian. |
| **TC-11** | **Chế độ Danh sách ↔ Kanban, Light/Dark Mode & Responsive** | 1. Chuyển qua lại giữa nút **Kanban** và **Danh sách**.<br>2. Chuyển chế độ Sáng/Tối trên navbar và thu nhỏ màn hình. | - Header pastel 5 cột, monogram, badge, timeline tương phản tốt ở cả Light & Dark Mode; cuộn ngang mượt trên màn hình nhỏ. |
| **TC-12** | **Bảo mật chống IDOR & CSRF** | 1. Đăng nhập `ungvienB@smartcv.test`.<br>2. Chạy script gửi request sang `trackerId` hoặc `resumeId` của Ứng viên A, hoặc bỏ header `RequestVerificationToken`. | - Truy cập chéo bị chặn `403`/`404`; thiếu CSRF token bị chặn `400`. |

---

## 4. Script Kiểm tra Nhanh Bảo mật trên DevTools Console

```javascript
// 1. Test chặn chuyển cột thủ công (kỳ vọng HTTP 403)
const token = document.querySelector('#kanbanAntiForgeryForm input[name="__RequestVerificationToken"]').value;
await fetch('/api/application-tracker/move', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token },
  body: JSON.stringify({ trackerId: 1, targetStatus: 'Offer' })
}).then(async r => console.log('Manual move blocked status:', r.status, await r.json()));

// 2. Test thiếu Anti-Forgery Token (kỳ vọng HTTP 400)
await fetch('/api/application-tracker/note', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ trackerId: 1, notes: 'test' })
}).then(r => console.log('No CSRF status:', r.status));
```
