# Kế hoạch cải thiện tab Danh sách Công ty (Companies)

**Mục tiêu:** Làm trang `/Companies` đáng tin cậy và hữu ích hơn khi tìm doanh nghiệp; giữ phong cách giao diện hiện tại, hỗ trợ Light/Dark mode và không thay đổi schema nếu chưa có lý do cần thiết.

**Phạm vi:** Danh sách công ty và liên kết sang trang chi tiết công ty.  
**File chính đã xác minh:** `Controllers/CompaniesController.cs`, `Views/Companies/Index.cshtml`, `Views/Companies/Details.cshtml`.  
**Ưu tiên:** Chất lượng nội dung → tìm kiếm/lọc → sắp xếp/phân trang → tinh chỉnh thẻ và trang chi tiết.

---

## 1. Hiện trạng

- `CompaniesController.Index()` lấy toàn bộ Companies, `Include(c => c.Jobs)`, sắp theo tên rồi đưa toàn bộ danh sách sang view.
- `Views/Companies/Index.cshtml` hiển thị tổng số công ty, tổng việc làm đang hoạt động và card công ty dạng lưới 3 cột.
- Thẻ công ty hiện có logo, tên, địa điểm, mô tả rút gọn, số việc làm đang hoạt động và nút “Xem chi tiết”.
- Danh sách hiện chưa có ô tìm kiếm, bộ lọc, sắp xếp hay phân trang.
- Dữ liệu hiển thị trực tiếp mô tả công ty. Ảnh hiện tại có mô tả thử nghiệm không có ý nghĩa, gây giảm độ tin cậy.
- Controller trang chi tiết đã truy vấn việc làm đang hoạt động theo công ty và truyền qua `ViewBag.Jobs`.

## 2. Kết quả mong muốn

Người dùng có thể nhanh chóng tìm doanh nghiệp theo tên/địa điểm, giới hạn kết quả theo trạng thái tuyển dụng, sắp thứ tự danh sách và mở trang chi tiết. Nội dung thiếu hoặc không đáng tin cậy phải được xử lý có kiểm soát thay vì trình bày như thông tin chính thức.

## 3. Phạm vi triển khai

### P0 — Chất lượng dữ liệu và nội dung (làm trước)

1. Rà soát dữ liệu công ty hiện có: tên, mô tả, địa điểm, website, logo.
2. Không tự ý sửa hoặc xóa dữ liệu gốc hàng loạt. Liệt kê bản ghi nghi ngờ để chủ dự án xác minh; nếu cần seed data demo thì sửa theo quy trình được cho phép.
3. Trong view, xử lý mô tả null/rỗng bằng nội dung thay thế như “Thông tin giới thiệu đang được cập nhật”.
4. Không cố tự phát hiện mọi câu chữ “rác” bằng heuristic quá rộng. Nếu muốn ẩn mô tả bất thường, định nghĩa tiêu chí cụ thể và kiểm tra dữ liệu mẫu trước.
5. Thêm `alt` phù hợp cho logo; nếu ảnh thiếu/lỗi thì hiển thị chữ cái đầu tên công ty. Tránh gọi `Substring(0, 1)` khi tên null/rỗng.
6. Kiểm tra số việc làm chỉ tính tin đang hoạt động (`Status == 1`) và không hiển thị badge “0 việc làm” nếu thiết kế hiện tại muốn ưu tiên công ty đang tuyển.

**Nghiệm thu P0:** không có lỗi view với tên/logo/mô tả rỗng; thông tin thiếu hiện placeholder rõ ràng; không âm thầm biến dữ liệu demo thành thông tin công ty thật.

### P1 — Tìm kiếm và lọc

1. Bổ sung form GET ở đầu danh sách:
   - Từ khóa tên công ty.
   - Địa điểm (nên bắt đầu bằng tìm chuỗi địa chỉ, không cần thêm bảng địa lý).
   - Tùy chọn “Chỉ công ty đang có việc làm”.
2. Cho phép kết hợp các điều kiện; submit bằng GET để URL có thể chia sẻ/bookmark.
3. Giữ nguyên từ khóa và lựa chọn lọc sau khi submit.
4. Thêm nút “Xóa bộ lọc”.
5. Hiển thị số kết quả sau khi áp dụng lọc; khi không có kết quả, ghi rõ không tìm thấy và có nút xóa lọc.
6. Nếu tên/địa chỉ so sánh không phân biệt hoa thường phụ thuộc collation hiện tại, kiểm chứng trên SQL Server; không gọi `ToLower()` trên cột trong query nếu làm mất khả năng dùng index.

**Nghiệm thu P1:** tìm theo tên một phần, địa điểm một phần, chỉ công ty đang tuyển; kết hợp lọc; state được giữ trong URL và sau refresh.

### P2 — Sắp xếp và phân trang

1. Thêm lựa chọn sắp xếp:
   - Tên A–Z (mặc định có thể giữ như hiện nay).
   - Số việc đang tuyển nhiều nhất.
   - Cập nhật gần đây nếu model có trường ngày cập nhật đáng tin cậy; nếu không có, không tự suy đoán.
2. Dùng phân trang server-side, ví dụ 9 hoặc 12 công ty/trang để khớp lưới 3 cột.
3. Chuyển sang ViewModel có `Companies`, `TotalCount`, `ActiveJobCount`, `SearchTerm`, `Location`, `HasActiveJobs`, `SortBy`, `Page`, `PageSize` thay vì tính các tổng lặp lại trong Razor.
4. Tính tổng công ty và tổng việc làm phù hợp với phạm vi kết quả theo yêu cầu UX đã chốt:
   - Nếu là số liệu toàn hệ thống, query riêng để tránh hiểu nhầm là số kết quả lọc.
   - Nếu là số kết quả sau lọc, đặt nhãn rõ ràng.
5. Giữ điều kiện lọc/sắp xếp khi người dùng chuyển trang.
6. Truy vấn tổng số việc làm đang hoạt động theo nhóm/aggregate khi phù hợp; tránh eager-load toàn bộ collection Jobs chỉ để đếm nếu dữ liệu lớn. Chọn cách EF Core dịch được sang SQL và xác minh query.

**Nghiệm thu P2:** trang không tải mọi bản ghi khi dữ liệu lớn; số trang và tổng kết quả đúng; đổi trang giữ nguyên filter/sort.

### P3 — Tinh chỉnh card và trang chi tiết

1. Giữ kích thước card/logo thống nhất; fallback khi URL ảnh lỗi, không chỉ khi URL trống.
2. Thống nhất chiều cao card và dòng mô tả rút gọn; nội dung dài không đẩy nút lệch hàng.
3. Làm số việc đang tuyển dễ nhận biết và có thể bấm để tới trang chi tiết/việc làm của công ty.
4. Trong `Details.cshtml`, bảo đảm thông tin giới thiệu và các việc đang tuyển được trình bày rõ; nếu không có việc đang tuyển thì hiện empty state.
5. Không thêm ngành nghề/quy mô/đánh giá nếu các trường hoặc nguồn dữ liệu hiện có chưa đáng tin cậy.
6. Rà soát mobile, tablet, desktop; Light/Dark mode; focus/keyboard và độ tương phản.

**Nghiệm thu P3:** card nhất quán ở màn nhỏ/lớn; logo lỗi có fallback; nút và link có nhãn rõ; detail page có trạng thái không việc làm.

## 4. Thứ tự triển khai gợi ý

### Lượt 1 — Nhanh, ít rủi ro

- Rà soát và xác nhận dữ liệu bất thường.
- Sửa null/empty handling và fallback logo.
- Thêm tìm kiếm tên, lọc địa điểm và lọc công ty đang tuyển.
- Thêm trạng thái không có kết quả và clear filters.

### Lượt 2 — Khả năng mở rộng

- Tạo ViewModel riêng cho trang công ty.
- Thêm server-side sort và pagination.
- Tối ưu truy vấn đếm active jobs, bỏ tải toàn bộ collection nếu không cần.

### Lượt 3 — Hoàn thiện trải nghiệm

- Tinh chỉnh responsive/dark mode.
- Cải thiện liên kết từ số việc làm tới danh sách tuyển dụng của công ty.
- Rà soát trang chi tiết và empty state.

Nếu thời gian ngắn, hoàn thành Lượt 1 trước; không nhồi cả ba lượt vào một thay đổi nếu khó review.

## 5. Các file dự kiến

- `Controllers/CompaniesController.cs`: query/filter/sort/pagination và ViewModel mapping.
- `Views/Companies/Index.cshtml`: form lọc, clear state, kết quả, card và pager.
- `Views/Companies/Details.cshtml`: chỉ khi cần cải thiện job list/empty state/link từ card.
- `Models/ViewModels/CompaniesIndexViewModel.cs` hoặc vị trí ViewModel đúng cấu trúc repo: nếu triển khai P2.
- `AI_USAGE_LOG.md`: thêm dòng sử dụng AI theo quy định.
- `CHANGELOG.md`: cập nhật sau khi có thay đổi code; gộp vào heading ngày hiện có, không tạo heading trùng.

Không sửa `Models/Company.cs`, SQL scripts, `Program.cs` seeding hoặc schema trừ khi thật sự cần. Nếu phát hiện cần thay đổi schema, dừng phần đó, viết plan database riêng và xin xác nhận trước.

## 6. Kiểm thử bắt buộc theo quy định dự án

### Build

- Chạy `dotnet build` nếu không có tiến trình `dotnet run` đang giữ file thực thi; nếu app đang chạy, dừng app trước theo workflow dự án.
- Nếu không thể build do môi trường/tiến trình, ghi rõ nguyên nhân và kết quả thay thế; không báo build thành công khi chưa chạy.

### Kịch bản chức năng

1. Mở `/Companies` không filter: thống kê, card và pager đúng.
2. Tìm tên công ty tồn tại và tên không tồn tại.
3. Lọc địa điểm; kiểm tra không phân biệt hoa thường nếu collation cho phép.
4. Lọc “đang có việc làm”; công ty không có job active không xuất hiện.
5. Kết hợp tên + địa điểm + active jobs.
6. Refresh, clear filters, chuyển trang: query params và kết quả đúng.
7. Company thiếu Name/Address/Description/LogoUrl: trang không lỗi và placeholder có nghĩa.
8. URL logo lỗi: fallback được kích hoạt.
9. Mở chi tiết công ty có/không có job active.
10. Xem ở mobile và dark mode.

### Kiểm tra dữ liệu và truy vấn

- Đối chiếu số công ty/việc làm với DB bằng truy vấn read-only.
- Xác minh query SQL không vô tình tải mọi job/company trước khi lọc/phân trang.
- Không dùng dữ liệu giả để khẳng định thông tin công ty có thật.

## 7. Lưu ý về thay đổi dữ liệu

Ảnh cho thấy có mô tả công ty không có ý nghĩa. Đây có thể là dữ liệu demo/test. Trước khi sửa dữ liệu, xác định nguồn seed/script và tác động; không tự xóa hoặc cập nhật dữ liệu hiện hữu hàng loạt. Nếu chỉ cần cải thiện giao diện, dùng placeholder và để người quản lý dữ liệu xác nhận nội dung chuẩn.

## 8. Tiêu chí hoàn thành tổng thể

- Bộ lọc hoạt động qua URL, kết hợp được và không mất state.
- Search/filter/sort/pagination chạy server-side.
- Tổng kết quả và số job active chính xác.
- Thiếu dữ liệu hoặc ảnh hỏng không làm vỡ card.
- Responsive và dark mode không che nội dung/nút.
- `dotnet build` đạt; các kịch bản kiểm thử nêu trên được thực hiện và ghi lại.
- Changelog và AI usage log được cập nhật theo quy tắc dự án.

## 9. Prompt giao việc cho Gemini

> Hãy triển khai theo file `PLAN_COMPANIES_TAB_2026-10-24.md`. Trước tiên kiểm tra working tree và đọc `AGENTS.md` cùng `.agents/rules/project_rules.md`. Chỉ sửa phạm vi Companies; bảo toàn các thay đổi đang có. Không commit. Không xóa/đổi tên file. Không đổi schema hoặc sửa dữ liệu seed hàng loạt; nếu thấy bắt buộc phải đổi schema thì dừng và trình bày plan riêng để xin xác nhận. Làm theo thứ tự P0 → P1 trước; chỉ tiếp tục P2/P3 nếu thay đổi vẫn nhỏ, có thể review an toàn trong cùng lượt. Tự chạy build và các kịch bản kiểm thử trong plan, ghi trung thực kết quả, cập nhật CHANGELOG.md và AI_USAGE_LOG.md. Trước khi kết thúc, tóm tắt file đã sửa, hành vi mới, kiểm thử đã chạy và giới hạn còn lại.
