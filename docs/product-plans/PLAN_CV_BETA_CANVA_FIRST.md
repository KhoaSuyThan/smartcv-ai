# Kế hoạch dài hạn: CV Builder Beta theo trải nghiệm Canva

**Trạng thái:** Tài liệu định hướng và kế hoạch triển khai; chưa triển khai mã nguồn.  
**Phạm vi:** Xây dựng một trình thiết kế CV mới trên nền hệ thống SmartCV, ưu tiên trải nghiệm canvas kiểu Canva trước, sau đó tích hợp sâu dữ liệu và nghiệp vụ CV hiện có.  
**Nguyên tắc:** Giữ nguyên CV Builder Vue chính thức làm hệ thống ổn định; Beta là luồng riêng, có thể thử nghiệm, đánh giá và quay lui.

---

## 1. Mục tiêu sản phẩm

Tạo một trình thiết kế CV nơi người dùng thao tác trực tiếp trên các trang giấy A4: thêm khối, kéo thả, đổi kích thước, định dạng, sắp xếp lớp, chuyển mẫu và quản lý nhiều trang. Trải nghiệm ưu tiên thao tác trực quan như Canva và thanh công cụ phía trên có cách tổ chức quen thuộc như Word.

Sau khi nền tảng thiết kế ổn định, Beta sẽ kết nối từng bước với các giá trị của SmartCV: dữ liệu CV có cấu trúc, gợi ý/AI, phân tích hồ sơ, chia sẻ, lưu nháp và các mẫu Vue đang có. Beta không phải bản sao Canva và không đặt mục tiêu tái tạo kho ảnh, video, cộng tác hay toàn bộ hệ sinh thái Canva.

### Kết quả người dùng cần đạt được

1. Chọn một thiết kế CV hoặc bắt đầu từ trang trống.
2. Nhìn và chỉnh từng trang A4 riêng biệt, có thêm, nhân bản, đổi thứ tự và xóa trang.
3. Thêm nhanh các khối CV từ bảng bên phải; kéo khối vào trang và chỉnh ngay trên canvas.
4. Dùng thanh công cụ trên để đổi phông, cỡ chữ, màu, căn lề, khoảng cách, nền và thao tác chỉnh sửa phổ biến.
5. Chọn một khối để thấy công cụ phù hợp; mở bảng thuộc tính/lớp khi cần tinh chỉnh.
6. Lưu, tải lại và xuất PDF mà không mất nội dung hoặc bố cục.
7. Ở các giai đoạn tiếp theo, liên kết khối thiết kế với hồ sơ CV hiện hữu để AI và các tính năng SmartCV sử dụng được nội dung.

---

## 2. Tham khảo Canva: đối chiếu ảnh editor người dùng gửi

Ảnh người dùng cung cấp là màn hình **Canva editor đang chỉnh sửa CV nhiều trang**, không phải trang chủ hay trang chọn mẫu độc lập. Những chi tiết nhìn thấy trực tiếp trong ảnh:

- **Thanh trên cùng:** nút về trang chủ, Tệp, Đổi cỡ, Sửa, trạng thái lưu cloud, tên thiết kế, tài khoản, phân tích/nhận xét, In cùng Canva và Chia sẻ.
- **Thanh điều hướng dọc bên trái:** Mẫu, Thành phần, Văn bản, Thương hiệu, Tải lên, Công cụ, Dự án, Ứng dụng.
- **Panel Mẫu đang mở bên trái canvas:** ô tìm kiếm “mẫu A4”, bộ lọc, mẫu gần đây, gợi ý; các thumbnail xếp dạng lưới. Đây là panel theo tab của thanh điều hướng, không phải danh sách cố định chiếm toàn bộ màn hình.
- **Vùng làm việc trung tâm:** nền xám, một trang CV A4 đang ở giữa, thanh thao tác của trang phía trên (đổi thứ tự/ẩn/khóa/nhân bản/xóa/thêm trang), có thể cuộn tài liệu nhiều trang.
- **Thanh dưới:** ghi chú, đếm giờ, zoom slider và phần trăm, điều khiển trang/grid/toàn màn hình/trợ giúp; ảnh cho thấy đang ở Trang 1/6.
- **Tài liệu đang mở:** CV thực tế với nhiều phần nội dung và bố cục nhiều cột. Vì vậy Beta phải kiểm chứng khối CV, văn bản nhiều dòng và việc phân trang trên dữ liệu thật, không chỉ demo shape trống.

Điểm cần phân biệt: trong ảnh Canva, rail và panel nội dung nằm **bên trái**. Yêu cầu SmartCV trước đó của người dùng là giữ **panel công cụ bên phải** để kéo khối nhanh và đổi mẫu. Kế hoạch ưu tiên yêu cầu SmartCV này, tức là học cách Canva tổ chức công cụ theo tab và ngữ cảnh nhưng đặt panel ở bên phải như một quyết định sản phẩm riêng; không mô tả nhầm đó là vị trí panel trong ảnh Canva. Nên giữ kiến trúc panel độc lập để có thể đổi bên hoặc thu gọn sau usability test.

Từ tài liệu hướng dẫn chính thức của Canva, các mẫu tương tác phù hợp để tham khảo là: thư viện mẫu có thể được mở từ đầu hoặc trong editor; canvas là vùng thao tác chính; thanh công cụ thay đổi theo phần tử đang chọn; phần tử có thể di chuyển, đổi kích thước, nhân bản, xóa, căn chỉnh và sắp xếp lớp; trang được quản lý bằng danh sách thumbnail hoặc dạng lưới; mẫu có thể áp dụng cho một trang hoặc nhiều trang tùy luồng.

Nguồn tham khảo:

- [Canva Design School — Using and customizing templates](https://www.canva.com/design-school/resources/using-and-customizing-templates/)
- [Canva Help — Manage pages](https://www.canva.com/help/manage-pages/)
- [Canva Help — Add elements](https://www.canva.com/help/add-elements/)
- [Canva Help — Finding and arranging layers](https://www.canva.com/en_in/help/finding-and-arranging-layers/)
- [Canva Help — Use templates](https://www.canva.com/help/use-templates/)

Đây là tham khảo về mô hình tương tác và tổ chức công cụ. Beta cần dùng nhận diện, nội dung, mẫu và tài nguyên do SmartCV sở hữu hoặc được cấp quyền; không sao chép giao diện, template hay tài sản độc quyền của Canva.

---

## 3. Đối soát với dự án SmartCV hiện tại

### Thành phần có thể tận dụng

- **Front-end:** `CVBuilderApp/` dùng Vue 3 + Vite; `src/App.vue` hiện quản lý form dữ liệu CV, chọn mẫu, preview, zoom, công cụ định dạng, AI, đổi ảnh và export. Có 34 component mẫu trong `src/templates/`.
- **Component dùng lại có chọn lọc:** `RichTextEditor.vue`, `CustomSectionItem.vue` và các tiện ích dữ liệu có thể được đánh giá để dùng lại; không đưa nguyên App.vue hiện tại vào editor mới vì cấu trúc hiện tại là form + template preview, không phải canvas editor.
- **Backend:** `CVBuilderApiController` cung cấp GET `/api/cvbuilder/data/{id}`, POST `/api/cvbuilder/save/{id}` và GET `/api/cvbuilder/templates`.
- **Dữ liệu:** `Resume.JsonContent` chứa JSON của Vue Builder; API lưu thêm các trường tìm kiếm được như họ tên, email, số điện thoại, tóm tắt và đồng bộ một phần `ResumeSections`.
- **Danh mục mẫu:** entity `VueTemplate` có `Id`, `TemplateName`, `ComponentName`, `ThumbnailUrl`, `IsPremium`, `IsActive`, `Category`.
- **Host:** `Views/Resume/Builder.cshtml` hiện mount bundle Vue đã build sang `wwwroot/cvbuilder/assets/`.
- **Thư viện:** hiện có Vue 3, `vuedraggable`, `html-to-image`, `html2canvas`, `jspdf`; chưa thấy thư viện canvas editor chuyên dụng trong `CVBuilderApp/package.json`.

### Các khác biệt kiến trúc quan trọng

1. 34 mẫu hiện tại là component Vue có bố cục, pagination và binding riêng; không thể mặc định coi chúng là các nhóm phần tử tự do có thể kéo trong canvas.
2. API hiện tại giả định `JsonContent` mang cấu trúc Vue Builder; cần thiết kế định dạng Beta có phiên bản và bảo đảm API, AI, Portfolio, parser và các màn hình khác không hiểu nhầm payload.
3. `Resume.TemplateID` có lịch sử quan hệ với bảng `Templates`, trong khi luồng Vue có tra `VueTemplates`. Không tự thay đổi quan hệ này trong dự án Beta.
4. Sanitizer hiện lọc HTML/XSS cho JSON. Trước khi lưu định dạng canvas mới phải kiểm tra giới hạn độ sâu, kích thước, URI ảnh, font, thuộc tính CSS và khả năng round-trip.
5. PDF hiện được tạo từ vùng preview bằng `html-to-image`/`jsPDF` và luồng in. Nhiều trang tự do cần pipeline xuất riêng, không giả định các cơ chế phân trang của 34 component hiện tại sẽ dùng lại được.
6. Tài liệu hiện tại không chứng minh luồng tự động lưu có trạng thái retry/dirty đồng nhất cho mọi lỗi mạng; phải kiểm tra trước khi đưa Beta vào sử dụng thường xuyên.

### Hệ quả

Beta nên là **một ứng dụng editor mới bên trong cùng sản phẩm và dùng lại dịch vụ/domain phù hợp**, không phải đổi 34 template hiện tại thành canvas trong một đợt. Dữ liệu nội dung và dữ liệu bố cục cần phân tách rõ ngay từ thiết kế.

---

## 4. Trải nghiệm giao diện mục tiêu

### Bố cục tổng thể

```text
┌────────────────────────────────────────────────────────────────────────────────┐
│ Thanh tài liệu: Trang chủ | Tệp | Đổi cỡ | Sửa | Lưu | Tên CV | Chia sẻ | Xuất│
├────────────────────────────┬──────────────────────────────┬────────────────────┤
│ Rail dọc:                  │                              │ Panel bên phải     │
│ Mẫu / Thành phần / Văn bản │       Canvas trung tâm       │ [Mẫu] [Khối CV]     │
│ Thương hiệu / Tải lên      │      ┌── Trang A4 ──────┐    │ [Văn bản] [Yếu tố]  │
│ Công cụ / Dự án / Ứng dụng │      │ CV nhiều cột      │    │ [Trang] [Lớp]       │
│ (panel flyout tùy chọn)    │      └──────────────────┘    │ [Thuộc tính]       │
│                            │      ┌── Trang A4 ──────┐    │ Tìm kiếm / lưới    │
│                            │      └──────────────────┘    │                    │
├────────────────────────────┴──────────────────────────────┴────────────────────┤
│ Ghi chú | trạng thái lưu | zoom | trang 1/6 | lưới trang | toàn màn hình       │
└────────────────────────────────────────────────────────────────────────────────┘
```

Ảnh tham chiếu Canva đặt cả rail và panel mở rộng ở trái; sơ đồ này giữ **rail dọc bên trái và panel nội dung bên phải** để đáp ứng yêu cầu SmartCV đã nêu. Panel bên phải có thể thu gọn; nếu nghiên cứu người dùng cho thấy panel trái tốt hơn thì đổi vị trí bằng cấu hình layout, không viết lại canvas.

Trên mỗi trang có thanh thao tác riêng (đổi thứ tự, ẩn/hiện nếu hỗ trợ, khóa, nhân bản, xóa, chèn trang). Thanh dưới giữ các thao tác trạng thái/zoom/chuyển trang như trong ảnh tham chiếu.


### Thanh công cụ phía trên kiểu Word

- **Tầng 1 — thanh tài liệu:** Trang chủ/thoát, Tệp, Đổi cỡ trang, Sửa, chỉ báo lưu, tên CV, Chia sẻ và Xuất PDF. Chỉ đưa phân tích/tài khoản vào nếu có nghiệp vụ thực sự.
- **Tầng 2 — ribbon/chỉnh sửa:** tab Trang chủ, Chèn, Thiết kế, Sắp xếp, Xem; Hoàn tác/Làm lại luôn dễ tìm. Không cần sao chép màu sắc/thương hiệu Canva hay Word.
- **Trang chủ:** phông, cỡ chữ, đậm/nghiêng/gạch chân, màu chữ, tô nền, căn lề, bullet và giãn dòng.
- **Chèn:** khối CV, văn bản, ảnh, đường kẻ, hình khối và biểu tượng được cấp quyền.
- **Thiết kế:** mẫu, màu chủ đề, bộ phông, nền trang, lề và kích thước trang. Đổi cỡ trang phải cảnh báo nếu bố cục có thể tràn.
- **Sắp xếp:** thứ tự lớp, căn theo trang/phần tử, phân phối khoảng cách, khóa/mở khóa, nhóm/bỏ nhóm.
- **Xem:** zoom slider, guides, lưới, thước đo, xem một trang hoặc grid.
- **Thanh ngữ cảnh:** khi chọn đối tượng, hiển thị công cụ phù hợp (ví dụ text toolbar cho text; crop/fit cho ảnh); không duy trì một ribbon phụ dày đặc nếu không có selection.

### Bảng công cụ bên phải (yêu cầu sản phẩm)

- **Mẫu CV:** tìm kiếm, lọc danh mục, thumbnail, xem trước; áp dụng cho trang hiện tại hoặc toàn tài liệu; hỏi cách xử lý nội dung/bố cục nếu có nguy cơ ghi đè.
- **Khối CV:** kéo nhanh các khối tiêu chuẩn như thông tin cá nhân, tóm tắt, kinh nghiệm, học vấn, kỹ năng, dự án, chứng chỉ, hoạt động, người tham khảo, liên hệ.
- **Văn bản:** tiêu đề, phụ đề, đoạn, nhãn nhỏ; kéo vào canvas rồi sửa trực tiếp.
- **Thành phần:** đường kẻ, shape cơ bản, biểu tượng liên hệ và khung ảnh; giới hạn tập tài nguyên Beta ban đầu.
- **Trang/Lớp:** thumbnail trang và cây lớp của trang được chọn; đổi thứ tự, ẩn/khóa, đổi tên, nhân bản/xóa.
- **Thuộc tính:** kích thước, vị trí, màu, opacity, viền, khoảng cách và tùy chọn phù hợp với phần tử đang chọn.
- Panel có thể thu gọn để mở rộng canvas; tab đang mở và trạng thái panel không được làm thay đổi tài liệu. Tab mẫu dùng tìm kiếm/lọc và thumbnail dạng lưới như ảnh tham chiếu.

### Tương tác canvas

- Mỗi tờ A4 là trang riêng trong mô hình dữ liệu và DOM; khe hở giữa các trang là khoảng cách layout thật.
- Chọn phần tử bằng click, kéo để di chuyển, handles để đổi kích thước; hỗ trợ snap theo mép/trung tâm/lưới và hiển thị guides.
- Phím tắt: Ctrl/Cmd+Z, Ctrl/Cmd+Shift+Z, Ctrl/Cmd+C/V/D, Delete/Backspace, phím mũi tên; có hành vi an toàn khi con trỏ đang nhập văn bản.
- Zoom độc lập với kích thước tài liệu; zoom không làm thay đổi tọa độ lưu trữ.
- Chọn trang/khối ở panel và canvas phải đồng bộ trạng thái; focus/keyboard navigation được thiết kế từ đầu.
- Tách toolbar của trang khỏi toolbar của element; xóa trang phải có undo hoặc xác nhận. Khóa/ẩn trang không được nhầm với khóa/ẩn element.
- Thanh dưới hiển thị ghi chú (nếu có), trạng thái lưu, zoom, số trang hiện tại/tổng trang, grid và toàn màn hình; thao tác quan trọng không được chỉ xuất hiện khi hover.

---

## 5. Kiến trúc dữ liệu và quyết định kỹ thuật cần chốt

### Mô hình tài liệu Beta (đề xuất)

Thiết kế một schema có version, ví dụ `editorDocument`:

```json
{
  "schemaVersion": 1,
  "editor": "canvas-beta",
  "document": { "width": 794, "height": 1123, "unit": "css-px", "pageSize": "A4" },
  "pages": [
    {
      "id": "page-uuid",
      "name": "Trang 1",
      "background": { "color": "#ffffff" },
      "elements": [
        {
          "id": "element-uuid",
          "type": "text",
          "x": 48,
          "y": 56,
          "width": 698,
          "height": 56,
          "rotation": 0,
          "zIndex": 1,
          "style": { "fontFamily": "...", "fontSize": 28 },
          "content": "Tên ứng viên",
          "binding": { "path": "general.fullName" }
        }
      ]
    }
  ],
  "assets": [],
  "metadata": { "templateKey": "...", "updatedAt": "..." }
}
```

Đây chỉ là phác thảo, không phải schema đã duyệt. Cần quyết định đơn vị lưu (CSS px logic hoặc mm), text overflow, auto-fit, font metrics, asset URL, version migration và giới hạn dữ liệu trước khi code.

### Hai lớp dữ liệu

1. **Resume content:** dữ liệu nghiệp vụ có cấu trúc, tương thích với `general`, `sections`, `theme`, AI và các consumer hiện có.
2. **Design document:** pages, elements, positions, styles, order, assets và liên kết tới Resume content.

Ràng buộc chủ đạo: sửa một bound element phải cập nhật Resume content; sửa Resume content phải cập nhật element đã liên kết. Cần định nghĩa một nguồn chính cho từng loại trường để tránh hai bản sao mâu thuẫn. Nội dung trang trí không được trộn vào các ResumeSection.

### Lựa chọn render/interaction engine

Không khóa vào thư viện trước khi thử nghiệm. Làm spike so sánh:

- **DOM tuyệt đối theo trang:** thuận lợi cho text, contenteditable, accessibility và print CSS; cần tự làm handles, transform và selection.
- **SVG:** dễ transform, selection và vector export; cần xử lý kỹ rich text, clipping và text measurement.
- **Canvas/WebGL engine:** tương tác nhiều phần tử tốt; phải xử lý riêng text editing, accessibility, export font, clipboard và đồng bộ dữ liệu.

Prototype đánh giá bằng cùng một bộ thao tác: text nhiều dòng, resize, kéo, snap, zoom, 2 trang, ảnh, undo/redo, lưu/tải lại và PDF. Chọn giải pháp có tổng chi phí vận hành thấp nhất cho Vue hiện hữu; không chọn chỉ vì giống công nghệ Canva.

### Lưu trữ và database

- Giai đoạn đầu ưu tiên adapter Beta lưu/tải theo API hiện tại nếu sau khi audit xác nhận payload tương thích và dung lượng hợp lý.
- Không nhét `designDocument` vào payload cũ mà chưa có `schemaVersion` và kiểm thử mọi nơi đọc `JsonContent`.
- Không sửa schema DB trong plan này. Nếu cần cột/bảng riêng, version history server-side hoặc bảng asset, phải trình kế hoạch migration riêng, đồng bộ SQL trong `DtbDoAnCS/`, logic seeding trong `Program.cs` và xin duyệt trước.
- Tuyệt đối không xóa bảng `Templates`, `VueTemplates`, CV cũ hay chuyển `TemplateID` sang ý nghĩa mới ở giai đoạn Beta.
- Bảo đảm chủ sở hữu CV được kiểm tra ở API đọc/ghi; không dựa vào việc ẩn nút trên giao diện.

---

## 6. Lộ trình dài hạn theo cổng nghiệm thu

Không gộp toàn bộ thành một đợt. Mỗi giai đoạn có thể chia thành nhiều ticket/tuần làm việc; chỉ mở giai đoạn tiếp theo khi cổng nghiệm thu đạt.

### Giai đoạn 0 — Khảo sát sản phẩm và hợp đồng tích hợp

**Mục tiêu:** chốt Beta là trải nghiệm thiết kế canvas độc lập, dữ liệu nào được dùng chung, luồng khởi tạo và quay lui.

**Việc làm:**

1. Lập bản đồ route, auth, create/edit/list, API, nơi đọc `JsonContent`, AI, portfolio, PDF, upload ảnh và TemplateID.
2. Phân loại tính năng hiện tại: dùng lại ngay, tích hợp sau, không thuộc Beta.
3. Chốt persona, use case chính, desktop-first và yêu cầu responsive tối thiểu.
4. Vẽ prototype giao diện với thanh trên, canvas, panel phải và khay trang.
5. Định nghĩa KPI: thời gian tạo CV đầu tiên, tỷ lệ lưu thành công, tỷ lệ xuất PDF đạt, lỗi mất dữ liệu, hoàn thành thao tác.

**Cổng nghiệm thu:** tài liệu luồng và wireframe được duyệt; có inventory consumer của JSON và danh sách rủi ro; chưa có thay đổi runtime/schema.

### Giai đoạn 1 — Kiến trúc tài liệu và thử nghiệm engine

**Mục tiêu:** chứng minh mô hình nhiều trang và tương tác không phụ thuộc template cũ.

**Việc làm:**

1. Viết schema draft `schemaVersion`, `pages`, `elements`, `assets`, `bindings`.
2. Spike DOM/SVG/canvas trên Vue với cùng tiêu chí so sánh.
3. Tạo prototype một trang A4 và hai trang A4 vật lý riêng; thêm text, hình khối, ảnh.
4. Thử zoom, kéo, resize, snap, selection, text editing, serialize/deserialize và PDF.
5. Kiểm tra tài nguyên có license, CORS, font loading và sanitize.

**Cổng nghiệm thu:** chọn engine có ghi nhận đánh đổi; round-trip dữ liệu ổn; PDF khổ A4; không sử dụng cây template Vue cũ để giả lập nhiều trang.

### Giai đoạn 2 — Khung ứng dụng Beta và điều hướng

**Mục tiêu:** dựng khung sản phẩm trước khi thêm nhiều công cụ.

**Việc làm:**

1. Tạo entry riêng, ví dụ route Beta có feature flag; tên/URL chốt ở giai đoạn 0.
2. Giữ Builder hiện tại và lối vào `/Resume/VueTemplates` làm đường ổn định.
3. Dựng thanh tiêu đề, ribbon trên kiểu Word, canvas trung tâm, panel phải và khay trang dưới.
4. Tạo trạng thái tài liệu: loading, dirty, saving, saved, offline/error, export.
5. Xây component boundaries: shell, canvas, page, element renderer, selection layer, right panel, page tray, command/history service.
6. Hỗ trợ focus, keyboard navigation, kích thước màn hình phổ biến và thông báo lỗi rõ ràng.

**Cổng nghiệm thu:** mở được Beta từ luồng kiểm soát; thao tác trong Beta không làm đổi giao diện Builder chính thức; feature flag tắt được.

### Giai đoạn 3 — Công cụ chỉnh sửa canvas cốt lõi

**Mục tiêu:** tạo được bản thiết kế từ phần tử cơ bản.

**Việc làm:**

1. Tạo, chọn, kéo, resize, xoay, nhân bản, xóa phần tử.
2. Nhập/chỉnh rich text; toolbar ngữ cảnh cho font, cỡ, màu, đậm/nghiêng, căn lề, list và link được cho phép.
3. Thêm shape, line, ảnh; crop/fit ảnh cơ bản và giới hạn URL an toàn.
4. Snap, alignment guides, lưới, căn chỉnh và phân phối khoảng cách.
5. Quản lý thứ tự lớp, khóa/mở khóa, ẩn/hiện; xử lý multi-select/group ở mức ưu tiên theo đánh giá.
6. Xây command model để undo/redo nhất quán, không ghi history cho mọi phím gõ thành từng thao tác riêng.

**Cổng nghiệm thu:** thao tác chuột và bàn phím nhất quán; undo/redo không làm mất rich text; tài liệu tải lại giữ nguyên hình học.

### Giai đoạn 4 — Panel phải, thư viện mẫu và khối kéo thả nhanh

**Mục tiêu:** đạt yêu cầu panel bên phải là điểm thao tác nhanh chính.

**Việc làm:**

1. Tab Mẫu: search, lọc, preview, phân trang/kho mẫu; chọn mẫu tạo tài liệu mới.
2. Tab Khối CV: kéo các block có cấu trúc vào trang; block tạo semantic binding khi có dữ liệu CV.
3. Tab Văn bản/Thành phần: nhóm title, paragraph, line, shape, contact icons và tài nguyên SmartCV được cấp quyền.
4. Tab Lớp/Thuộc tính: tree theo trang và inspector theo selection.
5. Định nghĩa đổi mẫu: áp dụng trang hiện tại hoặc toàn tài liệu; xác nhận trước thao tác thay bố cục; hỗ trợ hoàn tác.
6. Lưu metadata mẫu, quyền sử dụng, premium status và thumbnail rõ ràng.

**Cổng nghiệm thu:** người dùng tạo được CV từ trang trống hoặc mẫu và kéo block nhanh; đổi mẫu không âm thầm xóa nội dung; panel phải dùng được khi canvas dài/nhiều trang.

### Giai đoạn 5 — Nhiều trang và thao tác tài liệu

**Mục tiêu:** quản lý trang như các trang A4 độc lập.

**Việc làm:**

1. Thêm, nhân bản, đổi tên, đổi thứ tự, xóa trang; xử lý trang cuối và trang có nội dung.
2. Thumbnail preview hoặc grid view; chọn trang đồng bộ với canvas và panel lớp.
3. Copy/paste phần tử trong cùng trang và giữa trang; bảo toàn thứ tự lớp, IDs mới và binding.
4. Trang nền/màu, lề/guides, giới hạn tràn nội dung; cảnh báo nội dung nằm ngoài mép trang.
5. Định nghĩa hành vi block tràn trang: giữ nguyên, cảnh báo, hoặc chia theo loại block có hỗ trợ; không âm thầm cắt nội dung.

**Cổng nghiệm thu:** số trang, thứ tự và tọa độ ổn định sau save/reload/export; thao tác trang có undo; không clone DOM template để tạo bản xem.

### Giai đoạn 6 — Persistence, API và tương thích dữ liệu

**Mục tiêu:** lưu tài liệu Beta an toàn và không phá các consumer hiện có.

**Việc làm:**

1. Tạo serializer/parser có version và validation phía client/server.
2. Chọn API contract riêng hoặc mở rộng có tương thích; không để request Beta bị hiểu như payload Vue hiện hữu.
3. Kiểm tra authorization, ownership, CSRF nếu áp dụng, payload limit, autosave debounce, retry, conflict và trạng thái offline.
4. Thực hiện lưu nháp, tải lại, khôi phục nội dung chưa lưu trong browser khi phù hợp.
5. Kiểm kê toàn repo các consumer `JsonContent`; dùng fixture của cả định dạng cũ và mới để chứng minh chúng không lỗi.
6. Theo dõi kích thước ảnh và phương án asset storage; không nhúng ảnh base64 không giới hạn vào JSON.

**Cổng nghiệm thu:** CV cũ đọc/sửa/lưu như trước; Beta round-trip; dữ liệu không chủ CV bị từ chối; lỗi lưu hiển thị và có thể retry; chưa cần migration schema nếu mô hình hiện tại đáp ứng.

### Giai đoạn 7 — Bộ mẫu Beta và tích hợp 34 mẫu hiện tại

**Mục tiêu:** mở rộng từ engine canvas sang kho mẫu có giá trị thực tế.

**Việc làm:**

1. Làm một số mẫu Beta riêng theo nhiều cấu trúc (đơn cột, hai cột, timeline) để kiểm tra khả năng biểu đạt.
2. Xây quy chuẩn template Beta dựa trên element schema, tokens, assets, responsive thumbnail và version.
3. Phân loại đủ 34 mẫu hiện có theo khả năng chuyển đổi: bố cục tĩnh, dữ liệu semantic, thành phần đặc thù, pagination và độ phức tạp.
4. Không chuyển đổi hàng loạt tự động trước khi có adapter mẫu và kiểm tra sai lệch; chọn từng nhóm, tạo mapping và đối soát PDF.
5. Cho phép dùng template Vue hiện có làm tham khảo/điểm bắt đầu chỉ khi có adapter chuyển đổi được kiểm chứng; nếu không thì giữ luồng mở ở Builder chính thức.

**Cổng nghiệm thu:** mỗi mẫu Beta có test fixture, thumbnail và bản PDF chuẩn; công bố rõ mẫu nào hỗ trợ chỉnh sửa canvas; 34 mẫu được đánh giá chứ không mặc định phải hoàn tất trong MVP.

### Giai đoạn 8 — Kết nối Resume content, AI và tính năng SmartCV

**Mục tiêu:** biến editor thiết kế thành một phần của hệ sinh thái CV hiện có.

**Việc làm:**

1. Định nghĩa binding semantic cho general fields và section/item; hướng một chiều/hai chiều rõ ràng.
2. Kết nối form hiện có hoặc một CV data panel để cập nhật nội dung; không đưa mọi AI vào trước khi mô hình binding ổn định.
3. Tích hợp AI viết/tối ưu/translate theo trường; cho xem trước khác biệt, chấp nhận hoặc hoàn tác thay vì ghi đè im lặng.
4. Tích hợp job matching, ATS/keyword feedback và AI summary lên semantic content; không phân tích văn bản trang trí như nội dung nghề nghiệp.
5. Đồng bộ với hồ sơ, danh sách CV, public portfolio và các luồng xuất/chia sẻ sau kiểm tra tương thích.

**Cổng nghiệm thu:** nội dung CV nhất quán giữa canvas, data model và các tính năng AI; không tạo bản sao resume không kiểm soát; PII/quyền riêng tư vẫn đúng.

### Giai đoạn 9 — Xuất PDF/in và chất lượng sản phẩm

**Mục tiêu:** phát hành PDF đáng tin cậy từ mô hình trang Beta.

**Việc làm:**

1. Chọn pipeline DOM print, raster-per-page hoặc vector PDF sau benchmark thực tế; ghi nhận đánh đổi chất lượng/tệp/độ chính xác.
2. Chờ font và ảnh sẵn sàng; chuẩn hóa kích thước A4, lề, màu, scale và page break.
3. Loại bỏ handles, selection, guides, cursor và controls khỏi export.
4. Kiểm tra tiếng Việt, font fallback, ký tự đặc biệt, URL ảnh, trang dài, ảnh lớn và nội dung tràn.
5. So sánh output trực quan bằng fixture ảnh/PDF chuẩn và kiểm thử trên browser hỗ trợ.

**Cổng nghiệm thu:** PDF đúng số trang/kích thước; không mất ký tự hoặc che chữ; có cảnh báo lỗi tài nguyên; in browser và tải PDF được phân biệt rõ.

### Giai đoạn 10 — Beta nội bộ, pilot và mở rộng

**Mục tiêu:** phát hành dần và quyết định dựa trên dữ liệu sử dụng.

**Việc làm:**

1. Chạy pilot giới hạn qua feature flag, không thay đường mặc định.
2. Thu thập telemetry tối thiểu, không log CV text/PII: lỗi save/export, thời gian thao tác, undo count, tải trang.
3. Ghi nhận phản hồi: dễ tìm công cụ, độ chính xác kéo thả, đổi mẫu, export và hiệu năng.
4. Sửa lỗi theo mức độ; mở rộng nhóm người dùng/mẫu khi cổng chất lượng đạt.
5. Chỉ cân nhắc đưa Beta thành editor mặc định khi dữ liệu tương thích, chất lượng PDF và hỗ trợ CV cũ được xác nhận.

**Cổng nghiệm thu:** có rollback hoạt động, không có lỗi mất dữ liệu nghiêm trọng, đạt KPI đã chốt từ giai đoạn 0 và có quyết định tiếp tục/điều chỉnh/dừng.

---

## 7. Phạm vi phát hành theo phiên bản

### Alpha kỹ thuật

- Canvas nhiều trang A4, text/shape/ảnh tối thiểu.
- Chọn, kéo, resize, snap, zoom.
- Schema phiên bản và serialize/deserialize.
- Không chuyển mặc định người dùng; chưa hứa chuyển toàn bộ 34 mẫu.

### Beta nội bộ

- Ribbon trên, panel bên phải có Mẫu/Khối/Văn bản/Thành phần/Lớp/Thuộc tính.
- Undo/redo, quản lý trang, lưu nháp, export PDF.
- Một nhóm template Beta đại diện và fixture kiểm tra.
- Feature flag, telemetry không chứa PII, hướng dẫn quay lại Builder chính thức.

### Beta mở rộng

- Nhiều mẫu hơn, binding dữ liệu Resume, tích hợp AI theo trường, mẫu có phân loại.
- Adapter/di trú từng nhóm mẫu hiện tại chỉ sau đánh giá riêng.
- Tối ưu mobile/tablet theo nhu cầu thực tế; desktop vẫn là trải nghiệm authoring đầy đủ.

### Quyết định sản phẩm sau Beta

- Giữ song song hai editor; hoặc
- chuyển một số luồng sang Beta theo feature flag; hoặc
- lập dự án di chuyển riêng có đối soát dữ liệu và kế hoạch tương thích.

Không tự xóa editor Vue cũ hoặc dữ liệu cũ như một phần của các giai đoạn Beta.

---

## 8. Kiểm thử và tiêu chí chất lượng xuyên suốt

### Kiểm thử chức năng

- Tạo mới từ trang trắng/mẫu; thêm, xóa, di chuyển, đổi kích thước, copy/paste và reorder phần tử.
- Thêm/nhân bản/sắp xếp/xóa trang; mở panel trang/lớp đồng bộ với canvas.
- Rich text tiếng Việt, IME, paste, undo/redo và shortcut không phá input.
- Đổi mẫu hiện tại/toàn tài liệu với cảnh báo, preview và rollback.
- Save/reload, mất mạng, retry, xung đột phiên bản, mở CV không thuộc quyền.
- Binding với general/sections; AI apply/cancel/undo; dữ liệu cũ không bị sửa ngoài ý muốn.
- Export PDF A4, nhiều trang, font/ảnh lỗi và nội dung tràn.

### Chỉ số phi chức năng

- Tương tác kéo/resize mượt trên tài liệu kích thước mục tiêu đã chốt.
- Editor mở được CV nhiều trang mà không treo tab hoặc tăng bộ nhớ liên tục.
- Autosave không gửi request cho từng phím; trạng thái lưu luôn phản ánh server.
- Tài liệu có kích thước tối đa được kiểm soát; asset được cache/xử lý riêng.
- Các thành phần chính thao tác được bằng bàn phím; trạng thái chọn không chỉ biểu thị bằng màu.
- Nội dung nhạy cảm không xuất hiện trong log telemetry, console production hoặc error report.

### Quy trình quality gate dự kiến

1. Lint/type/static checks nếu đã cấu hình.
2. Unit test schema, migration serializer và command history.
3. Component/e2e test luồng tạo-sửa-lưu-tải-xuất.
4. Build Vite và .NET theo quy trình dự án; tránh build .NET khi server đang khóa output.
5. Visual regression PDF/screenshots ở fixture được quản lý.
6. Kiểm tra `git diff --check`, nhật ký và review tác động dữ liệu.

---

## 9. Rủi ro và cách kiểm soát

| Rủi ro | Tác động | Biện pháp |
|---|---|---|
| Dùng chung `JsonContent` không có phân biệt version | Consumer hiện tại parse nhầm payload hoặc bỏ trường | Schema version, adapter riêng, inventory mọi consumer, fixture cũ/mới; chỉ thay hợp đồng sau review |
| Dùng template Vue cũ như canvas element | Mất tương tác, kéo thả không nhất quán, pagination khó kiểm soát | Beta có renderer/document model riêng; template cũ là nguồn tham khảo hoặc adapter riêng |
| Đổi mẫu ghi đè dữ liệu | Mất nội dung/người dùng mất tin cậy | Preview, lựa chọn phạm vi áp dụng, snapshot/undo và cảnh báo rõ |
| Text khác nhau giữa canvas và PDF | Cắt chữ, xuống dòng khác, sai pagination | Font readiness, đơn vị chuẩn, test visual PDF và giới hạn text overflow |
| Ảnh/font nhúng làm phình JSON | Save chậm, lỗi request/database | Asset storage riêng hoặc URL an toàn, giới hạn dung lượng, resize/compress và quota |
| Tích hợp nhiều AI quá sớm | Khó phân biệt lỗi editor/dữ liệu/AI | Hoàn thiện binding và undo trước, tích hợp AI theo từng trường |
| Thay editor chính thức trước khi Beta ổn định | Gián đoạn người dùng hiện tại | Route/feature flag độc lập, rollout giới hạn, rollback; không xóa đường Vue |
| Vi phạm quyền dùng tài nguyên mẫu | Rủi ro bản quyền | Chỉ dùng tài nguyên tự tạo/được cấp phép, lưu metadata nguồn/license |
| Quy đổi dữ liệu template 34 mẫu không tương đương | CV đổi hình thức hoặc mất cấu trúc | Đánh giá từng mẫu, adapter có test, không tuyên bố hỗ trợ trước khi kiểm chứng |

---

## 10. Quyết định cần có trước khi bắt đầu triển khai

1. **Lối vào:** Beta là route riêng hay nút “Thử trình thiết kế Beta” từ danh sách CV/Builder?
2. **Tác động dữ liệu:** Beta tạo CV mới mặc định hay cho phép mở CV hiện tại bằng bản sao nháp riêng?
3. **Trải nghiệm panel phải:** mặc định mở tab nào (Mẫu hay Khối CV) và thứ tự tab?
4. **Đổi mẫu:** áp dụng lên trang hiện tại hay toàn tài liệu; xử lý nội dung hiện hữu theo lựa chọn nào?
5. **Định dạng nội dung:** giai đoạn đầu ưu tiên thiết kế tự do, hay bắt buộc các khối CV semantic ngay từ đầu? Đề xuất: cho thiết kế tự do ở Alpha, bổ sung block semantic trước Beta mở rộng.
6. **Phạm vi mẫu đầu tiên:** chọn mẫu tự tạo mới hay adapter từ mẫu Vue hiện tại? Đề xuất: dựng 2–3 mẫu Beta nhỏ có chủ đích, sau đó thử adapter một mẫu Vue.
7. **Xuất bản:** Beta chỉ cho người dùng đăng nhập/pilot hay mở cho toàn bộ người dùng qua feature flag?
8. **Database:** giữ schema hiện tại nếu kiểm chứng đủ; mọi thay đổi bảng/cột/quan hệ phải tách thành kế hoạch migration và chờ duyệt.

---

## 11. Thứ tự triển khai khuyến nghị

```text
Khảo sát & wireframe
        ↓
Schema + spike render engine
        ↓
Khung giao diện/ribbon/panel phải
        ↓
Canvas + thao tác phần tử + undo/redo
        ↓
Trang A4 + mẫu/khối kéo thả
        ↓
Lưu/tải và kiểm soát quyền
        ↓
PDF/print quality gate
        ↓
Binding Resume + AI + portfolio
        ↓
Mở rộng mẫu, pilot, quyết định sản phẩm
```

Đây là roadmap nhiều giai đoạn, không phải cam kết hoàn tất trong một ngày hoặc một lần sửa. Nên quản lý bằng các ticket nhỏ cho từng cổng nghiệm thu; giữ mỗi ticket có phạm vi review được.

## 12. Kết luận kiến trúc

Hướng phù hợp với mong muốn hiện tại là **Canva-first, SmartCV-later-but-designed-in**: trước tiên xây một editor canvas có ribbon trên kiểu Word, panel công cụ bên phải, các trang A4 thật và thao tác phần tử trực quan; đồng thời thiết kế schema/binding sao cho về sau dữ liệu có thể trở thành CV semantic dùng chung với AI và hệ thống SmartCV.

Không lấy 34 template Vue làm nền canvas bằng cách cắt/clone DOM. Không bỏ Builder Vue hiện tại. Không đổi schema CSDL hoặc di chuyển dữ liệu cho tới khi đã có hợp đồng dữ liệu, kiểm kê consumer và kế hoạch migration riêng được duyệt.
