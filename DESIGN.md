# SMARTCV DESIGN SYSTEM (`DESIGN.md`)

> Tài liệu chuẩn hóa giao diện **mục tiêu (Target Design System)** cho toàn bộ dự án SmartCV. Mọi lần sửa hoặc làm mới UI phải tuân theo hệ thống này để giao diện đồng bộ, sắc nét và tự nhiên như sản phẩm SaaS thực tế.

---

## 1. Phong cách mục tiêu: SaaS Tối giản & Sắc nét (Linear / Vercel / Notion)
* **Nền phẳng, viền mảnh rõ khối:** Phân tách khu vực bằng nền chênh nhẹ và đường viền `1px solid`, hạn chế tối đa bóng đổ dày (`shadow-lg`) hay nền kính mờ phức tạp.
* **1 màu nhấn duy nhất:** Xanh dương kỹ thuật (Blue) cho hành động chính; các màu ngữ nghĩa (Xanh lá / Vàng / Đỏ) chỉ dùng cho trạng thái thật, không tô màu sặc sỡ dàn trải.
* **Thông tin gọn, không lặp:** Mỗi dữ liệu chỉ hiển thị tại **1 chỗ hợp lý nhất**. Nội dung chi tiết/nâng cao ẩn sau nút mở rộng hoặc modal, không tự bung đè lên khu vực thao tác chính.
* **Khoảng trắng có chủ đích:** Ưu tiên căn lề trái rõ ràng, dễ quét mắt (scannable), hạn chế căn giữa toàn bộ trang trừ trang lỗi hoặc trạng thái rỗng (empty state).

---

## 2. Quy tắc CẤM ("Anti-AI Slop")
Tuyệt đối **KHÔNG** dùng các mô-típ giao diện AI rập khuôn sau khi sửa/thiết kế UI:
1. **Cấm lạm dụng gradient tím/xanh-tím lòe loẹt** (`linear-gradient(135deg, #6366f1, #a855f7)`) cho nền trang, header, nút bấm hoặc thẻ thường.
2. **Cấm bóng đổ phát sáng giả** (`box-shadow` phát quang màu tím/xanh lớn) và bo tròn quá mức (`rounded-4`/`rounded-pill` cho mọi khung hộp lớn).
3. **Cấm "rừng badge" và cảnh báo vàng tràn lan:** Không nhồi 5–7 pill badge sặc sỡ trên cùng một thẻ; ghi chú phụ/disclaimer ngắn gọn đưa vào tooltip hoặc chữ phụ mờ `0.75rem`, không vẽ nguyên thanh alert vàng chói trừ lỗi thật.
4. **Cấm lặp nội dung 2 lần:** Không hiển thị lại đoạn text/preview trùng nguyên văn với ô nhập hoặc tiêu đề ngay bên cạnh.
5. **Cấm bịa class Tailwind trong dự án Bootstrap 5.3:** Tuyệt đối không viết `gap-1.5`, `px-2.5`, `py-0.5`, `mt-1.5`, `shadow-2xs`, `fw-extrabold` (Bootstrap 5.3 không có các class này → gây dính nút, mất padding). Chỉ dùng utility hợp lệ của Bootstrap 5.3 (`gap-1`, `gap-2`, `gap-3`, `px-2`, `px-3`, `py-1`, `py-2`, `fw-semibold`, `fw-bold`) hoặc CSS riêng rõ ràng.

---

## 3. Hệ màu chuẩn (Light Mode & Dark Mode `[data-bs-theme="dark"]`)

| Vai trò | Light Mode | Dark Mode (`[data-bs-theme="dark"]`) | Ghi chú sử dụng |
| :--- | :--- | :--- | :--- |
| **Nền trang (Canvas)** | `#F8FAFC` | `#0B1120` | Nền tổng thể phẳng, sạch |
| **Nền bề mặt (Surface / Card)** | `#FFFFFF` | `#111827` | Thẻ nội dung, bảng, modal |
| **Nền phụ (Muted Surface)** | `#F1F5F9` | `#1E293B` | Thanh công cụ, ô nhập, hover nhẹ |
| **Viền chuẩn (Border)** | `#E2E8F0` | `#263248` | Luôn dùng `1px solid`, rõ nhưng không gắt |
| **Chữ chính (Primary Text)** | `#0F172A` | `#F8FAFC` | Tiêu đề, nội dung chính |
| **Chữ phụ (Secondary / Muted)** | `#475569` / `#64748B` | `#94A3B8` | Nhãn phụ, metadata, mô tả ngắn |
| **Màu nhấn chính (Accent)** | `#2563EB` (hover `#1D4ED8`) | `#3B82F6` (hover `#60A5FA`) | Chỉ 1 nút CTA chính trong mỗi vùng |
| **Thành công (Success)** | `#15803D` / nền `#F0FDF4` | `#4ADE80` / nền `rgba(34,197,94,0.12)` | Trạng thái đạt, xác thực |
| **Cảnh báo (Warning)** | `#B45309` / nền `#FFFBEB` | `#FBBF24` / nền `rgba(245,158,11,0.12)` | Cảnh báo nhẹ, cần chú ý |
| **Lỗi / Nguy hiểm (Danger)** | `#B91C1C` / nền `#FEF2F2` | `#F87171` / nền `rgba(239,68,68,0.12)` | Xóa, lỗi nghiêm trọng |

---

## 4. Typography, Bo góc & Bóng đổ
* **Font chữ:** Hệ sans-serif sạch, sắc nét cho tiếng Việt (`Inter`, `Plus Jakarta Sans`, fallback `system-ui, -apple-system, sans-serif`); chữ số/chỉ số dùng `font-variant-numeric: tabular-nums` để không bị giật số.
* **Thang kích thước:**
  * Tiêu đề trang (`h1`/`h2`): `1.35rem – 1.65rem`, `font-weight: 700`, `letter-spacing: -0.02em`.
  * Tiêu đề khối/thẻ (`h5`/`h6`): `0.95rem – 1.05rem`, `font-weight: 600`.
  * Nội dung chính: `0.875rem – 0.9375rem` (`14–15px`), `line-height: 1.55`.
  * Metadata / nhãn nhỏ: `0.75rem – 0.8125rem` (`12–13px`).
* **Bo góc (Border Radius):**
  * Khung/Card lớn & Modal: `10px – 12px` (`rounded-3`).
  * Nút bấm & ô nhập: `8px` (`rounded-2`), dùng `rounded-pill` **chỉ** cho tag/chip nhỏ hoặc nút bật/tắt gọn.
* **Bóng đổ (Elevation):**
  * Thẻ tĩnh: **không shadow** hoặc siêu nhẹ `0 1px 2px rgba(15, 23, 42, 0.04)`.
  * Dropdown / Popover / Modal: `0 8px 24px rgba(15, 23, 42, 0.12)` (Dark: `0 12px 28px rgba(0, 0, 0, 0.45)`).

---

## 5. Quy chuẩn Component & Bố cục (Bootstrap 5.3)
* **Thứ bậc nút bấm:** Mỗi khu vực/header chỉ có **tối đa 1 nút đặc (`btn-primary`)**; các nút phụ dùng viền mảnh (`btn-outline-secondary`) hoặc nút chữ phẳng không viền.
* **Thanh công cụ (Toolbar):** 1 hàng ngang duy nhất, căn 2 đầu (`d-flex align-items-center justify-content-between flex-wrap gap-2 w-100`). Luôn kiểm tra đóng đủ thẻ `<div>` để không làm co lệch khối bên dưới.
* **Icon:** Thống nhất 1 bộ icon trong cùng 1 màn hình (ưu tiên **Bootstrap Icons `bi-*`** hoặc **FontAwesome `fas`** nhất quán, không trộn 3 bộ icon trên cùng 1 thanh).
* **Responsive & Dark Mode bắt buộc:** Mọi thay đổi UI phải kiểm tra đủ 3 trạng thái: **Desktop Light**, **Desktop Dark (`[data-bs-theme="dark"]`)**, và **Mobile (`390px`)** — không tràn ngang (`overflow-x`), không mất tương phản chữ.

---

## 6. Quy trình Fix / Tân trang UI chuẩn
1. **Tham khảo pattern thực tế (Mobbin):** Tra cứu bố cục tương ứng từ các app SaaS/tuyển dụng thật (không sao chép màu sắc, chỉ lấy cấu trúc & mật độ thông tin).
2. **Áp hệ thống `DESIGN.md`:** Quy đổi bố cục sang token màu, viền `1px`, typography và utility chuẩn Bootstrap 5.3 của SmartCV.
3. **Nghiệm thu trực quan (Chrome DevTools):** Mở trang thật trên `localhost`, chụp ảnh và kiểm tra Light Mode, Dark Mode, Mobile, console không có lỗi JS và tương tác nút bấm hoạt động trọn vẹn.
