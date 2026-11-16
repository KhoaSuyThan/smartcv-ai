BỘ DANH SÁCH ISSUE JIRA: DỰ ÁN CV BUILDER BETA (CANVA-FIRST)
(Định dạng Text thuần túy 100% - Không dùng ký hiệu Markdown để copy vào Jira không bị lỗi)

==================================================
THÔNG TIN EPIC
==================================================
Issue Type: Epic
Epic Name: CV-CANVA-BETA
Summary: Trình thiết kế CV Beta dạng Canvas (Canva-style & Word-like Ribbon)
Mã Epic: SMARTCV-43

Description Epic (Copy đoạn dưới):
1. Mục tiêu Epic:
Xây dựng một trình thiết kế CV mới độc lập trên nền hệ thống SmartCV, ưu tiên trải nghiệm canvas kéo thả tự do trực tiếp trên các trang A4 vật lý kiểu Canva, kết hợp thanh công cụ Ribbon kiểu Microsoft Word và khay quản lý trang trực quan.

2. Nguyên tắc kiến trúc cốt lõi:
+ Giữ nguyên 100% hệ thống CV Builder Vue 3 hiện tại làm luồng sản xuất ổn định.
+ Tách dữ liệu nghiệp vụ cấp gốc (`general`, `sections`) và `designDocument`; xác lập projection/adapter riêng theo field mapping thực tế của từng consumer SmartCV.
+ Bảo toàn toàn vẹn cơ sở dữ liệu hiện hữu; không sửa schema khi chưa có migration plan riêng.


==================================================
DANH SÁCH 11 GIAI ĐOẠN (ISSUES)
==================================================

--------------------------------------------------
GIAI ĐOẠN 0
--------------------------------------------------
Issue Type: Task
Summary: GĐ0: Khảo sát hệ thống & Lập hợp đồng tích hợp CV Beta
Story Points: 3
Mã Jira: SMARTCV-44
Nhánh Git: SMARTCV-44-stage-0-integration-contract

Description (Copy đoạn dưới):
Mục tiêu:
Rà soát hiện trạng route/API/consumer đọc ghi Resume.JsonContent, xác định các khác biệt schema và lập hợp đồng Beta dạng draft; chốt ranh giới quyền truy cập, lưu trữ và quyết định sản phẩm còn mở trước khi triển khai tích hợp.

Danh sách công việc:
+ Lập route map luồng tạo/sửa/lưu/list/public/export và bảng kiểm định các consumer `JsonContent`, gồm CVBuilderApiController, ResumeController, ResumeSections, ResumeDataExtractor, SmartMatch, Portfolio, Interview, HomeController, AI Translate và Razor views.
+ Đặc tả JSON canonical ở cấp gốc (`general`, `sections`) cùng projection/adapter cho khác biệt có thật: `root.skills`, `root.work`, `section.type`, `period/description` và các alias legacy.
+ Xác định nguồn dữ liệu chuẩn cho bound elements; không lưu các bản sao có thể chỉnh sửa độc lập; định nghĩa transaction đồng bộ Resume columns, ResumeSections và cache embeddings.
+ Dùng JSON discriminator `editor` để phân biệt Beta/Vue; title prefix chỉ là fallback cho CV lịch sử, không dùng làm nguồn chính.
+ Đặc tả cơ chế phân định quyền: Chỉ chủ sở hữu (UserID) mới được mở editor Beta, không cho phép khách vãng lai mở editor qua quyền xem CV công khai.
+ Ghi nhận và thiết kế giải pháp khắc phục lỗi ngầm của autosave cũ (kiểm tra response.ok, cơ chế retry và trạng thái Dirty rõ ràng).
+ Quy định lưu trữ mã mẫu trong metadata.templateKey, không thay đổi ý nghĩa cột Resume.TemplateID.
+ Cập nhật tài liệu `STAGE_0_INTEGRATION_CONTRACT.md` gồm UX theo ảnh Canva, panel nội dung bên phải theo yêu cầu SmartCV, quyết định đã chốt và giả định cần PO xác nhận.

Tiêu chuẩn nghiệm thu:
+ Có ma trận route/consumer trỏ tới file và field đang đọc; các khác biệt được ghi thành mapping có kiểm thử, không tuyên bố zero-adapter/100% tương thích nếu chưa chứng minh.
+ Hợp đồng JSON canonical, projection, discriminator, authorization, asset và đồng bộ ResumeSections được review.
+ Các quyết định sản phẩm còn mở có owner/trạng thái; Giai đoạn 0 chỉ được đóng sau khi PO duyệt phạm vi spike và tích hợp.
+ Không làm ảnh hưởng runtime hoặc schema CSDL trong Giai đoạn 0.


--------------------------------------------------
GIAI ĐOẠN 1
--------------------------------------------------
Issue Type: Task
Summary: GĐ1: Thử nghiệm Spike Render Engine & Document Schema Canvas A4
Story Points: 5
Nhánh Git: SMARTCV-45-stage-1-render-engine-spike

Description (Copy đoạn dưới):
Mục tiêu:
Thực hiện Spike kỹ thuật nhằm lựa chọn giải pháp dựng hình (Render Engine) tối ưu nhất giữa Absolute DOM và Canvas 2D/Konva; chứng minh khả năng quản lý trang A4 vật lý độc lập và hỗ trợ bộ gõ tiếng Việt (IME).

Danh sách công việc:
+ Xây dựng sandbox thử nghiệm kích thước trang A4 vật lý (794 x 1123 px).
+ So sánh thực nghiệm giữa 2 giải pháp:
  1. Absolute DOM per Page (kết hợp Contenteditable overlay).
  2. HTML5 Canvas / Konva.js.
+ Kiểm thử tương tác gõ tiếng Việt có dấu (Telex, VNI qua Unikey) trên các khối văn bản inline; vô hiệu hóa hotkey khi đang nhập text.
+ Thử nghiệm thao tác cơ bản: thêm text, hình khối (rectangle, line), đổi màu và zoom vùng nhìn.
+ Kiểm tra khả năng serialize sang JSON và deserialize nạp lại nguyên vẹn vị trí.

Tiêu chuẩn nghiệm thu:
+ Có bản đánh giá so sánh hiệu năng, độ mượt và chi phí bảo trì.
+ Chứng minh gõ tiếng Việt 100% không bị nuốt chữ hay nhảy con trỏ.
+ Chọn được Render Engine chính thức cho các giai đoạn tiếp theo.


--------------------------------------------------
GIAI ĐOẠN 2
--------------------------------------------------
Issue Type: Story
Summary: GĐ2: Xây dựng Shell ứng dụng Beta & Ribbon kiểu Word
Story Points: 5
Nhánh Git: SMARTCV-46-stage-2-app-shell-ribbon

Description (Copy đoạn dưới):
Mục tiêu:
Tạo khung ứng dụng (App Shell) độc lập cho Beta Designer với định tuyến riêng biệt, thanh điều hướng Ribbon kiểu Word và các trạng thái lưu tài liệu.

Danh sách công việc:
+ Thiết lập route riêng biệt: /Resume/BetaDesigner/{id} và cơ chế Feature Flag.
+ Xây dựng thanh Ribbon phía trên chia theo các Tab: Trang chủ, Chèn, Thiết kế, Sắp xếp, Xem.
+ Xây dựng khung Canvas trung tâm có nền xám trung tính (#f1f5f9) và bóng đổ cho tờ A4.
+ Xây dựng Khay quản lý trang dưới chân màn hình kèm thanh trượt Zoom (50% - 200%).
+ Quản lý các trạng thái tài liệu: Đang tải, Đã lưu, Chưa lưu, Đang lưu, Lỗi mạng.

Tiêu chuẩn nghiệm thu:
+ Truy cập được vào editor Beta qua URL riêng mà không ảnh hưởng tới Vue Builder chính thức.
+ Bố cục hiển thị chuẩn trên màn hình desktop từ 1366px trở lên.


--------------------------------------------------
GIAI ĐOẠN 3
--------------------------------------------------
Issue Type: Story
Summary: GĐ3: Bộ công cụ tương tác Canvas cốt lõi (Drag, Resize, Snap, Undo/Redo)
Story Points: 8
Nhánh Git: SMARTCV-47-stage-3-canvas-interaction-core

Description (Copy đoạn dưới):
Mục tiêu:
Triển khai bộ công cụ thao tác chuột và phím trực quan trên từng phần tử của Canvas: chọn, kéo thả, co giãn kích thước, căn dóng và lịch sử thao tác (Undo/Redo).

Danh sách công việc:
+ Tương tác chuột: Click chọn đối tượng, hiển thị khung bao kèm 8 điểm điều khiển (Handles).
+ Di chuyển đối tượng mượt mà với đường căn dóng tự động (Smart Guides & Snapping) theo mép và tâm trang A4.
+ Thay đổi kích thước giữ tỉ lệ (Shift-drag) hoặc tự do.
+ Xoay đối tượng và khóa đối tượng (Lock/Unlock).
+ Inline Rich Text Editor: Cỡ chữ, phông chữ Google Fonts, màu sắc, căn lề, in đậm, nghiêng, gạch chân.
+ Hệ thống Undo/Redo (Ctrl+Z, Ctrl+Shift+Z) theo mô hình Command Pattern, nhóm các lần gõ phím liên tiếp thành một snapshot hợp lý.

Tiêu chuẩn nghiệm thu:
+ Thao tác kéo thả đạt 60 FPS, không có độ trễ giật lag.
+ Undo/Redo khôi phục chính xác 100% tọa độ và nội dung văn bản.


--------------------------------------------------
GIAI ĐOẠN 4
--------------------------------------------------
Issue Type: Story
Summary: GĐ4: Bảng công cụ bên phải & Thư viện khối CV kéo thả nhanh
Story Points: 5
Nhánh Git: SMARTCV-48-stage-4-right-panel-cv-blocks

Description (Copy đoạn dưới):
Mục tiêu:
Xây dựng bảng công cụ bên phải (Right Sidebar) đóng vai trò là kho tài nguyên và thanh điều khiển thuộc tính chính của người dùng.

Danh sách công việc:
+ Xây dựng hệ thống Tab bên phải: Mẫu CV, Khối CV, Văn bản, Thành phần, Quản lý lớp, Thuộc tính.
+ Tab Khối CV: Danh mục các khối định hình sẵn (Thông tin cá nhân, Tóm tắt, Kinh nghiệm, Học vấn, Kỹ năng, Dự án, Chứng chỉ).
+ Cho phép kéo một khối từ panel bên phải và thả vào vị trí bất kỳ trên trang A4.
+ Tab Thành phần: Đường kẻ, hình khối cơ bản, biểu tượng liên hệ (Phone, Email, Location icons).
+ Tab Quản lý lớp: Cây phân cấp đối tượng theo trang, hỗ trợ kéo đổi thứ tự z-index, ẩn/hiện hoặc khóa lớp.
+ Tab Thuộc tính: Hiển thị và chỉnh sửa thông số X, Y, W, H, Opacity, Border, Shadow của đối tượng đang chọn.

Tiêu chuẩn nghiệm thu:
+ Kéo thả khối CV vào trang diễn ra trực quan, mượt mà.
+ Đổi thứ tự lớp trong panel phản ánh tức thì lên canvas.


--------------------------------------------------
GIAI ĐOẠN 5
--------------------------------------------------
Issue Type: Story
Summary: GĐ5: Quản lý đa trang A4 & Thao tác cấu trúc tài liệu
Story Points: 5
Nhánh Git: SMARTCV-49-stage-5-multi-page-management

Description (Copy đoạn dưới):
Mục tiêu:
Hỗ trợ tạo và quản lý CV nhiều trang A4 độc lập, bảo đảm cấu trúc tài liệu toàn vẹn khi thêm, xóa, nhân bản và sắp xếp lại các trang.

Danh sách công việc:
+ Thêm trang mới, nhân bản trang hiện tại, xóa trang kèm xác nhận nếu có nội dung.
+ Thay đổi thứ tự các trang (Move Up / Move Down hoặc kéo thả trên khay trang).
+ Hiển thị danh sách thumbnail trang trực quan trên khay trang dưới chân màn hình.
+ Sao chép và dán phần tử (Copy/Paste) từ trang này sang trang khác, tự động sinh ID mới và tính toán tọa độ tương đối.
+ Phát hiện và cảnh báo phần tử bị kéo ra ngoài mép giấy A4.

Tiêu chuẩn nghiệm thu:
+ Thao tác thêm/xóa/đổi thứ tự trang hoạt động ổn định và hỗ trợ hoàn tác.
+ Vị trí các đối tượng không bị lệch khi chuyển đổi giữa các trang.


--------------------------------------------------
GIAI ĐOẠN 6
--------------------------------------------------
Issue Type: Task
Summary: GĐ6: Xây dựng API lưu trữ riêng & Bảo toàn tương thích dữ liệu
Story Points: 5
Nhánh Git: SMARTCV-50-stage-6-persistence-api-compat

Description (Copy đoạn dưới):
Mục tiêu:
Xây dựng bộ API lưu và nạp dữ liệu riêng biệt cho Beta Designer, thực thi kiểm soát quyền sở hữu (IDOR protection), lọc mã độc XSS và bảo toàn 100% dữ liệu cũ.

Danh sách công việc:
+ Tạo Controller mới: Controllers/CVBuilderBetaApiController.cs.
+ Viết endpoint GET /api/cvbuilder-beta/data/{id}: Trả về canonical `general`/`sections`, `designDocument` và metadata có version.
+ Viết endpoint POST /api/cvbuilder-beta/save/{id}:
  - Kiểm tra quyền sở hữu (resume.UserID == currentUserId).
  - Lọc XSS cho toàn bộ text và style trong JSON.
  - Lưu toàn bộ cấu trúc vào Resume.JsonContent.
  - Cập nhật các cột Resume từ `general` và reconcile ResumeSections từ `sections` trong transaction.
  - Sinh projections cần cho consumer legacy theo contract đã kiểm thử; xóa cache vector khi nội dung semantic thay đổi.
+ Viết cơ chế Auto-save phía client với debounce 2000ms và retry khi rớt mạng.
+ Viết endpoint POST /api/cvbuilder-beta/upload-asset lưu ảnh lên đĩa, trả về URL an toàn (chống nhúng base64 lớn).

Tiêu chuẩn nghiệm thu:
+ CV lưu xong nạp lại giữ nguyên 100% hình học và dữ liệu.
+ Dữ liệu Resume.FullName, JobTitle vẫn được cập nhật để tìm kiếm hoạt động bình thường.


--------------------------------------------------
GIAI ĐOẠN 7
--------------------------------------------------
Issue Type: Story
Summary: GĐ7: Xây dựng bộ mẫu Canvas ban đầu & Thử nghiệm Adapter mẫu
Story Points: 5
Nhánh Git: SMARTCV-51-stage-7-canvas-templates-adapter

Description (Copy đoạn dưới):
Mục tiêu:
Thiết kế bộ mẫu CV Canvas chuẩn ban đầu (3–5 mẫu) đa dạng cấu trúc, và thử nghiệm xây dựng bộ chuyển đổi (Adapter) cho 1 mẫu Vue Builder phổ biến sang Canvas.

Danh sách công việc:
+ Thiết kế 3 mẫu CV Canvas chuẩn:
  1. Modern Minimalist (Đơn cột, phong cách tối giản thanh lịch).
  2. Professional Two-Column (Hai cột, phân chia thông tin và kinh nghiệm rõ ràng).
  3. Creative Timeline (Phong cách sáng tạo cho khối ngành Tech/Design).
+ Tạo Thumbnail và metadata bản xem trước cho từng mẫu.
+ Thử nghiệm bộ chuyển đổi (Adapter) cho 1 mẫu Vue hiện tại (ví dụ: ModernBlueSidebar) để tự động mapping sang Canvas elements.
+ Đổi mẫu an toàn: Hộp thoại xác nhận khi đổi mẫu, tùy chọn "Giữ lại nội dung văn bản hiện tại" hoặc "Thay thế bằng nội dung mẫu".

Tiêu chuẩn nghiệm thu:
+ Người dùng có thể chọn mẫu và bắt đầu thiết kế ngay với nội dung có sẵn.
+ Đổi mẫu không làm mất văn bản do người dùng đã nhập.


--------------------------------------------------
GIAI ĐOẠN 8
--------------------------------------------------
Issue Type: Story
Summary: GĐ8: Đồng bộ Resume Data với AI Matching, ATS & Portfolio
Story Points: 8
Nhánh Git: SMARTCV-52-stage-8-ai-ats-portfolio-sync

Description (Copy đoạn dưới):
Mục tiêu:
Kết nối sâu trình thiết kế Canvas Beta với hệ sinh thái thông minh của SmartCV: AI đánh giá ATS, viết lại bullet point, dịch CV đa ngôn ngữ và tạo Career Timeline cho Portfolio.

Danh sách công việc:
+ Hoàn thiện liên kết giữa bound element với nguồn chuẩn `general`/`sections`; AI và form cập nhật nguồn chuẩn, renderer hiển thị giá trị qua binding.
+ Dịch Beta qua DTO trường văn bản, merge kết quả và giữ nguyên toàn bộ `designDocument`/metadata.
+ Tích hợp tính năng AI Viết lại Bullet Point ngay trên khối kinh nghiệm của Canvas (mở popup xem trước bản cũ/mới và bấm Chấp nhận).
+ Kiểm thử đối soát Services/ResumeDataExtractor.cs: Bảo đảm thuật toán AI Matching đọc được thông tin CV tạo bằng Beta và tính điểm tương đồng JD chính xác.
+ Kiểm thử Controllers/PortfolioController.cs: Bảo đảm dòng thời gian sự nghiệp (Career Timeline) trên Portfolio tự động trích xuất đúng từ CV Beta.
+ Tích hợp dịch CV đa ngôn ngữ (/api/AI/TranslateCV) áp dụng lên các khối văn bản trên Canvas.

Tiêu chuẩn nghiệm thu:
+ CV tạo bằng Beta được AI Matching chấm điểm và đề xuất việc làm chuẩn xác.
+ Thao tác AI viết lại nội dung diễn ra trực tiếp trên Canvas kèm tính năng Undo.


--------------------------------------------------
GIAI ĐOẠN 9
--------------------------------------------------
Issue Type: Story
Summary: GĐ9: Pipeline xuất bản in & Download PDF chuẩn A4 vector
Story Points: 5
Nhánh Git: SMARTCV-53-stage-9-pdf-print-pipeline

Description (Copy đoạn dưới):
Mục tiêu:
Xây dựng pipeline xuất PDF chuẩn in ấn khổ ISO A4, đảm bảo độ nét cao, chữ cho phép bôi đen copy (chuẩn ATS parser) và màu sắc đồng nhất với màn hình.

Danh sách công việc:
+ Cấu hình CSS @media print chuẩn hóa trang A4 vật lý (210mm x 297mm, margin: 0).
+ Tự động ẩn toàn bộ công cụ: Ribbon trên, panel phải, handles chọn đối tượng, đường lưới, đường guides khi in hoặc xuất file.
+ Xây dựng giải pháp xuất PDF vector:
  - Giải pháp 1 (In trực tiếp): Sử dụng hộp thoại in của trình duyệt (window.print()).
  - Giải pháp 2 (Tải file trực tiếp): Tích hợp thư viện jsPDF / html2pdf với scale x2/x3 hoặc Puppeteer server-side.
+ Kiểm tra font chữ tiếng Việt không bị lỗi hiển thị hoặc mất chữ khi mở trên Adobe Acrobat / Foxit Reader.
+ Xử lý ngắt trang chuẩn xác, không bị dư trang trắng ở cuối tài liệu.

Tiêu chuẩn nghiệm thu:
+ PDF xuất ra đúng chuẩn kích thước A4, nét căng khi zoom 200%.
+ Văn bản trong PDF copy được bình thường, sẵn sàng cho các bộ đọc ATS.


--------------------------------------------------
GIAI ĐOẠN 10
--------------------------------------------------
Issue Type: Task
Summary: GĐ10: Phát hành Beta nội bộ, Telemetry & Đánh giá Rollout
Story Points: 3
Nhánh Git: SMARTCV-54-stage-10-pilot-telemetry-rollout

Description (Copy đoạn dưới):
Mục tiêu:
Triển khai thử nghiệm có kiểm soát phiên bản Beta cho nhóm người dùng thí điểm (Pilot), theo dõi nhật ký lỗi kỹ thuật và đánh giá dữ liệu để ra quyết định sản phẩm.

Danh sách công việc:
+ Bật cờ tính năng (Feature Flag) cho phép bật/tắt quyền truy cập Beta từ Admin Dashboard.
+ Bổ sung nút "Thử nghiệm Trình thiết kế Beta" trên giao diện /Resume/VueTemplates và /Resume/MyResumes.
+ Thiết lập hệ thống ghi nhận lỗi (Telemetry): Ghi nhận số lần lưu thất bại, lỗi render font, tỷ lệ xuất PDF thành công (tuyệt đối không log thông tin PII cá nhân).
+ Bổ sung widget "Góp ý bản Beta" ngay trong editor để người dùng gửi phản hồi nhanh.
+ Lập báo cáo đánh giá KPI sau 2 tuần chạy pilot và đề xuất phương án mở rộng.

Tiêu chuẩn nghiệm thu:
+ Có thể kích hoạt hoặc tắt bỏ Beta tức thì thông qua Feature Flag mà không cần build lại code.
+ Đo tỷ lệ lưu thành công trên pilot theo mẫu số và cấu hình đã thống nhất ở Giai đoạn 0; không log PII, không phát sinh sự cố mất dữ liệu nghiêm trọng.
