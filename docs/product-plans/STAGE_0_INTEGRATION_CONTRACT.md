# ĐẶC TẢ GIAI ĐOẠN 0: KHẢO SÁT HỆ THỐNG & HỢP ĐỒNG TÍCH HỢP CV BUILDER BETA (CANVA-FIRST)

**Dự án:** SmartCV  
**Mã phân đoạn:** Giai đoạn 0 (Stage 0)  
**Tài liệu gốc tham chiếu:** [PLAN_CV_BETA_CANVA_FIRST.md](PLAN_CV_BETA_CANVA_FIRST.md)  
**Trạng thái tài liệu:** **Bản nháp kỹ thuật để duyệt (Technical Audit Draft)** — Tài liệu này mô tả hiện trạng và đề xuất hợp đồng; chưa được xem là quyết định sản phẩm hoặc bằng chứng tương thích runtime.

---

## 1. ROUTE VÀ LUỒNG TẠO/SỬA CV

### 1.1. Luồng hiện tại và điểm vào Beta đề xuất

| Luồng | Route/điểm cuối hiện tại | Hành vi hiện tại | Định hướng Beta |
|---|---|---|---|
| Chọn mẫu Vue | `GET /Resume/VueTemplates` | Liệt kê mẫu từ `VueTemplates` | Giữ nguyên; quyết định sau liệu có thêm tab/kho mẫu Canvas |
| Tạo CV Vue | `GET /Resume/CreateVue/{id}` | Tạo hoặc tìm CV Vue theo người dùng/mẫu, rồi chuyển đến Builder | Không đổi luồng Vue; quyết định Beta tạo CV mới hay tạo bản sao vẫn chờ PO |
| Mở Builder Vue | `GET /Resume/Builder/{id}` | Host Razor mount SPA `CVBuilderApp` | Giữ nguyên làm luồng ổn định; Beta cần route riêng, ví dụ `/Resume/BetaDesigner/{id}` |
| Đọc dữ liệu Vue | `GET /api/cvbuilder/data/{id}` | Trả `JsonContent` và metadata; GET có thể cho đọc CV công khai | Beta cần API editor riêng, chỉ cho chủ sở hữu/Admin đọc nội dung chỉnh sửa |
| Lưu dữ liệu Vue | `POST /api/cvbuilder/save/{id}` | Lưu JSON, cập nhật các cột Resume, upsert ResumeSections và xóa cache embedding | Beta dùng endpoint riêng có schema/version validation, kiểm tra ownership, transaction và trạng thái lưu rõ |
| Lấy mẫu Vue | `GET /api/cvbuilder/templates` | Trả mẫu Vue đang hoạt động | Kho mẫu Beta cần hợp đồng riêng hoặc DTO phân loại rõ loại renderer |
| Danh sách/hồ sơ | `/Resume/MyResumes`, `/Account/Profile` | Hiện nhận diện CV Vue bằng title hoặc có `JsonContent` | Phải phân luồng theo discriminator `editor`, giữ fallback riêng cho dữ liệu lịch sử |
| Public CV / Portfolio | `GET /cv/p/{slug}` (Resume viewer), `GET /p/{slug}` và `GET /portfolio/{id}` (Portfolio) | Đọc Resume, ResumeSections và/hoặc JsonContent để hiển thị | Chỉ hỗ trợ Beta public sau khi xác định adapter hiển thị và chính sách PII |
| Xuất CV | `window.print()` từ Vue Builder; ghi log qua `POST /Resume/LogExport` | In qua browser print stylesheet | Beta cần renderer/export riêng theo từng trang; giữ nguyên entitlement/watermark và authorization |
| Upload CV/ảnh | `/uploads/cvs/{filename}` hiện phục vụ tệp CV; chưa có endpoint asset Canvas | FileController kiểm tra CV liên kết và quyền xem | Asset endpoint Beta là hạng mục mới, chưa tồn tại; phải đặc tả ownership, upload validation, phục vụ và xóa asset |

`ResumeController` được bảo vệ ở cấp controller cho User/Admin. `CVBuilderApiController.GetCVData` có nhánh cho phép đọc CV công khai, còn `SaveCVData` yêu cầu User/Admin và kiểm tra chủ sở hữu. Editor Beta không được kế thừa quyền đọc public thành quyền chỉnh sửa.

### 1.2. Consumer đọc/ghi `Resume.JsonContent`

Các bảng dưới đây ghi lại các đường dẫn trường được truy vấn trong code hiện tại. Mọi claim tương thích của Beta phải được chứng minh bằng fixture/test cho từng consumer, không suy ra chỉ từ việc JSON hợp lệ.

| Consumer (Tệp & vùng mã) | Các trường thực tế được truy vấn | Hành vi nghiệp vụ | Yêu cầu tương thích Beta |
| :--- | :--- | :--- | :--- |
| **`Services/ResumeDataExtractor.cs`** (đọc khoảng dòng 102–300) | `general.jobTitle`, `general.summary`, `sections[].id`, `isVisible`; experience dùng `role/position`, `company/name`, `time`, `desc`; education dùng `school`, `major` | Tạo hồ sơ sạch và text cho embedding/matching | Giữ key tương thích hoặc có projector; fixture phải chứng minh mô tả/date đi vào output |
| **`SmartMatchController.ExtractCVText`** (khoảng dòng 584–670) | Không đọc `json.general`; tiêu đề lấy từ `Resume.JobTitle`. Đọc `sections[].type`, `title`, `items`; lọc theo `type`; item đọc `company/school/name`, `position/role`, `major/degree`, `period` hoặc `startDate/endDate`, `technologies`, `description`; sau đó đọc `root.skills` | Tạo văn bản CV đưa vào matching | Cần `type` để lọc; `time/desc` đơn thuần không đủ cho phần date/description của consumer này. Đồng bộ cột Resume khi lưu hoặc thay đổi consumer bằng adapter có test |
| **`InterviewController`** (các vùng khoảng dòng 100–160, 410–460, 1920+) | Một số luồng đọc `root.skills`; chat STAR đọc `root.work[]` với `position`, `summary` | Cấp kỹ năng và kinh nghiệm cho bài phỏng vấn | Sinh `skills` và `work` từ `sections` ở serialization/projector hoặc cập nhật toàn bộ luồng Interview để dùng `sections`; không cho sửa hai bản độc lập |
| **`HomeController.ExtractSkillsFromResume`** (khoảng dòng 761–830) | `general.jobTitle`; `sections[].id`; yêu cầu `isVisible == true`; kỹ năng từ `sections[].items[].name`; kinh nghiệm/dự án đọc `desc` và `role` | Gợi ý việc làm/kỹ năng | Giữ `id`, `isVisible` và đúng field `desc`/`role`; kiểm thử CV ẩn section |
| **`PortfolioController.BuildTimeline`** (khoảng dòng 350–450) | Ưu tiên `ResumeSections`; nếu chưa có timeline mới fallback `JsonContent.sections[].id`; item mapper nhận một số alias như `role/position`, `time/duration/year/date`, `desc/description` | Dựng timeline portfolio | Quy định đồng bộ/reconcile `ResumeSections` khi Beta lưu; tránh ResumeSections cũ che dữ liệu JsonContent mới |
| **`CVBuilderApiController.GetCVData/SaveCVData`** (khoảng dòng 27–180) | GET trả JsonContent; Save đọc root `general`, `sections`, `overrideTemplate` | Cập nhật JSON, cột Resume, ResumeSections và xóa cache embeddings | Endpoint Beta riêng; transaction, ownership, validation và quy tắc đồng bộ tương đương phải được đặc tả. Save cũ upsert sections nhưng không xóa các section cũ đã bị bỏ khỏi JSON |
| **`ResumeController.CreateVue/ConfirmImportCv`** (khoảng dòng 473–670) | Tạo CV và JSON Vue từ mẫu/import PDF | Khởi tạo CV Vue/import | Beta không được dùng nhầm flow tạo Vue; tạo mới/clone cần quyết định và route riêng |
| **`AIController.TranslateCV`** (khoảng dòng 158–270) | Nhận toàn bộ JSON, gửi LLM dịch chuỗi | Dịch nội dung CV | Tách DTO chỉ chứa trường văn bản; merge kết quả lại vào payload gốc, giữ nguyên designDocument và metadata |
| **Razor views** (`MyResumes`, `Profile`, `Talent/_DetailsPartial`) | Nhận diện CV bằng title hoặc `JsonContent` | Điều hướng, badge và hiển thị CV | Phân loại theo JSON discriminator; không dùng “có JsonContent” làm bằng chứng đây là Vue |

---

## 2. HỢP ĐỒNG DỮ LIỆU BETA V1 (ĐỀ XUẤT, CHƯA TRIỂN KHAI)

Dữ liệu CV nghiệp vụ giữ ở cấp gốc để các reader hiện tại có thể tiếp tục đọc các phần tương thích. `designDocument` nằm ngang hàng và chỉ chứa cấu trúc bố cục. Một số consumer hiện dùng tên trường khác nhau; vì vậy đây là **canonical model + compatibility projection**, không gọi là zero-adapter.

```json
{
  "schemaVersion": 1,
  "editor": "canvas-beta",
  "general": {
    "fullName": "Nguyễn Văn A",
    "jobTitle": "Lập trình viên Full-Stack",
    "email": "vana.nguyen@example.com",
    "phone": "0912345678",
    "address": "Hà Nội, Việt Nam",
    "summary": "Hơn 3 năm kinh nghiệm phát triển hệ thống web với .NET và Vue.js...",
    "avatarUrl": "/uploads/cv-assets/avatar-default.webp"
  },
  "skills": [
    { "name": "C# / .NET Core", "level": "Thành thạo" },
    { "name": "Vue 3 / TypeScript", "level": "Tốt" }
  ],
  "work": [
    {
      "position": "Senior Developer",
      "summary": "Phát triển kiến trúc backend microservices..."
    }
  ],
  "sections": [
    {
      "id": "experience",
      "type": "experience",
      "title": "Kinh nghiệm làm việc",
      "isVisible": true,
      "items": [
        {
          "id": "exp-1",
          "role": "Senior Developer",
          "company": "Công ty Công nghệ ABC",
          "time": "2023 - Hiện tại",
          "desc": "Phát triển kiến trúc backend microservices...",
          "period": "2023 - Hiện tại",
          "description": "Phát triển kiến trúc backend microservices..."
        }
      ]
    },
    {
      "id": "skills",
      "type": "skills",
      "title": "Kỹ năng chuyên môn",
      "isVisible": true,
      "items": [
        { "name": "C# / .NET Core", "level": "Thành thạo" },
        { "name": "Vue 3 / TypeScript", "level": "Tốt" }
      ]
    }
  ],
  "designDocument": {
    "pageSize": "A4",
    "width": 794,
    "height": 1123,
    "unit": "px",
    "pages": [
      {
        "id": "page-1",
        "pageNumber": 1,
        "background": { "color": "#ffffff" },
        "elements": [
          {
            "id": "el-fullname",
            "type": "text",
            "x": 48,
            "y": 40,
            "width": 500,
            "height": 45,
            "zIndex": 10,
            "style": { "fontFamily": "Inter", "fontSize": 28, "fontWeight": "bold", "color": "#1e293b" },
            "binding": { "target": "general.fullName", "mode": "two-way" }
          },
          {
            "id": "el-jobtitle",
            "type": "text",
            "x": 48,
            "y": 90,
            "width": 500,
            "height": 30,
            "zIndex": 10,
            "style": { "fontFamily": "Inter", "fontSize": 16, "color": "#64748b" },
            "binding": { "target": "general.jobTitle", "mode": "two-way" }
          }
        ]
      }
    ]
  },
  "metadata": {
    "templateKey": "canvas-modern-clean",
    "updatedAt": "2026-11-16T16:40:00Z"
  }
}
```

---

## 3. NGUỒN DỮ LIỆU CHUẨN VÀ CÁC PHÉP CHIẾU TƯƠNG THÍCH

Đặc tả nguồn dữ liệu để không tạo nhiều bản chỉnh sửa độc lập:

1. `general` là nguồn chuẩn cho thông tin cá nhân/tóm tắt; `sections` là nguồn chuẩn cho các nhóm và items CV. Không gọi riêng `sections` là nguồn duy nhất vì nó không chứa `general`.
2. Phần tử canvas có `binding` được render từ đường dẫn nguồn chuẩn. Khi sửa trên canvas, thay đổi được ghi về đường dẫn đó. `content` chỉ dùng cho phần tử văn bản không gắn binding; không lưu bản sao `content` cho phần tử đang bind để tránh lệch sau AI/save.
3. `skills` ở root và `work` ở root là projection chỉ đọc, sinh từ `sections` khi serialize/lưu để phục vụ InterviewController. Người dùng không chỉnh sửa trực tiếp các projection này.
4. `section.type` được chuẩn hóa từ `section.id`. Với mục kinh nghiệm, `time/desc` là cặp canonical phục vụ ResumeDataExtractor; `period/description` là alias tương thích được sinh từ cùng giá trị để SmartMatchController dùng. Alias không phải nguồn dữ liệu thứ hai.
5. Khi lưu Beta, backend cần đồng bộ `Resume.FullName`, `JobTitle`, `Email`, `Phone`, `Address`, `Summary`; cập nhật/reconcile `ResumeSections` trong cùng transaction; invalidates cache embeddings khi nội dung có thay đổi. Vì Portfolio hiện ưu tiên ResumeSections, không được để bản ghi cũ che nội dung Beta.
6. Chốt duy nhất một trong hai cách triển khai projection trước khi viết API: (a) projector/serializer dùng chung tạo legacy aliases; hoặc (b) cập nhật consumer qua một reader adapter chuẩn. Không coi dữ liệu tương thích chỉ vì key tồn tại; phải kiểm thử output từng consumer.

---

## 4. DISCRIMINATOR CV VÀ ĐIỀU HƯỚNG EDITOR

Các view hiện đang xem mọi CV có `JsonContent` là Vue và mở `/Resume/Builder/{id}`. Title prefix không đủ làm discriminator vì người dùng có thể sửa title.

**Quy tắc đề xuất:**

1. JSON Beta có `editor: "canvas-beta"`; JSON Vue mới có thể khai báo `editor: "vue"`.
2. Razor/API đọc discriminator từ JSON để định tuyến. Title `CV Canvas:` chỉ là fallback cho bản Beta thiếu marker; title `CV Vue:` chỉ là fallback cho dữ liệu Vue lịch sử.
3. Nếu JSON khai báo editor không nhận diện được, không tự động mở Vue Builder; hiển thị trạng thái “định dạng không được hỗ trợ” hoặc CTA tạo CV mới.
4. Áp dụng cùng quy tắc ở `MyResumes`, hai vị trí trong `Profile`, `Talent/_DetailsPartial`, public viewer và mọi nơi hiển thị nút edit/preview.
5. Khi Beta tạo Resume mới, dùng route/action riêng có authorization. Không dùng `CreateVue` hoặc `TemplateID` làm mã mẫu Canvas; lưu `metadata.templateKey`. Chính sách tạo CV mới hay clone CV cũ vẫn cần PO quyết định.

Ví dụ logic phân nhánh cần triển khai sau khi duyệt:

```csharp
var editorKind = ReadEditorDiscriminator(cv.JsonContent);
bool isCanvasCV = editorKind == "canvas-beta" ||
    (string.IsNullOrWhiteSpace(editorKind) && cv.Title?.StartsWith("CV Canvas:") == true);
bool isVueCV = editorKind == "vue" ||
    (string.IsNullOrWhiteSpace(editorKind) && !isCanvasCV &&
     (cv.Title?.StartsWith("CV Vue:") == true || !string.IsNullOrEmpty(cv.JsonContent)));
```

Đoạn trên là pseudo-logic để đặc tả fallback; helper phải parse JSON an toàn và xử lý `editor` không biết riêng, không coi nó là Vue.

---

## 5. CÔ LẬP PHẦN THIẾT KẾ KHI DÙNG AI DỊCH THUẬT

* **Hiện trạng:** `TranslateCV` nhận toàn bộ JSON và prompt yêu cầu dịch các giá trị chuỗi; payload Beta có `designDocument`, font, màu, tên mẫu và metadata.
* **Định hướng:** API dịch Beta dùng DTO riêng chỉ chứa trường được phép dịch; giữ `designDocument`, `metadata`, định danh, URL asset và giá trị kỹ thuật ngoài LLM. Sau khi dịch, validate DTO, merge các trường văn bản vào `general`/`sections`, rồi renderer lấy nội dung bound từ nguồn chuẩn. Không gửi/nhận toàn cây Beta và không để LLM sửa trực tiếp `designDocument`.
* **Phạm vi cần kiểm thử:** tiếng Việt/IME, văn bản rich text, tên riêng, URL, title section, dịch lại nhiều lần, hủy yêu cầu và lỗi JSON; bảo đảm layout không đổi.

---

## 6. LƯU NHÁP, PHÂN QUYỀN, DATABASE VÀ ASSET

1. **Khắc phục silent failure của Autosave cũ:**
   * Trong `App.vue` (dòng 2185 - 2192), việc gọi `fetch` mà không kiểm tra `response.ok` đã được ghi nhận là lỗi kỹ thuật hiện hữu cần sửa.
   * Beta bắt buộc phải kiểm tra `response.ok == true` và `data.success == true` mới cập nhật nhãn "Đã lưu lúc HH:mm". Nếu thất bại, phải giữ trạng thái `Save_Error` và cung cấp nút "Thử lại ngay".
2. **Bảo toàn `Resume.TemplateID`:** migration/model hiện liên kết cột với entity `Template`, trong khi một số flow Vue ghi ID từ `VueTemplates`. Beta không ghi ID mẫu Canvas vào cột này; dùng `metadata.templateKey`. CV Beta mới để `TemplateID` null nếu nghiệp vụ và DB cho phép. Nếu clone CV, giữ nguyên giá trị lịch sử của bản gốc và không gán ID Canvas vào đó.
3. **Phân quyền:** mọi endpoint edit/load/save Beta xác minh owner `resume.UserID == currentUserId` hoặc Admin; quyền xem public không cấp quyền editor. Asset upload gắn ResumeId, kiểm tra ownership, loại nội dung bằng MIME và signature, giới hạn byte/pixel, đổi tên ngẫu nhiên, chặn SVG tự do, có quy tắc xóa asset mồ côi và phục vụ asset cho CV public/private.
4. **Validation JSON:** không chỉ dựa vào `HtmlSanitizer` hiện có. Beta API cần validate `schemaVersion`, `editor`, danh sách type/style allowlist, tọa độ hữu hạn/giới hạn trang, URL asset an toàn, kích thước payload và độ sâu JSON; JSON hỏng phải trả lỗi thay vì lưu raw.
5. **Transaction và projection:** lưu JsonContent, cập nhật Resume columns, reconcile ResumeSections và invalidates cache embedding trong một transaction; định nghĩa xử lý xung đột tab/phiên bản và tránh retry ghi đè payload mới hơn.

### 6.1. Asset storage đang có và phần cần xây

`FileController` hiện có route `/uploads/cvs/{filename}` cho file CV đã gắn với Resume và `/uploads/{filename}` dành cho Admin. Chưa có `/api/cvbuilder-beta/upload-asset` hoặc route `/uploads/cv-assets/...`; đây là đề xuất mới, không phải hạ tầng đã tồn tại. Giới hạn 2 MB, WebP và path đề xuất chỉ là giả định kỹ thuật cho Spike, cần kiểm tra thư viện xử lý ảnh, nơi lưu trữ và quyền public trước khi chốt.

## 7. GIAO DIỆN VÀ LUỒNG SỬ DỤNG THEO THAM CHIẾU CANVA

Ảnh Canva người dùng cung cấp cho thấy editor đang sửa CV nhiều trang: thanh tài liệu trên cùng; rail công cụ dọc trái; panel mẫu mở cạnh rail; canvas A4 ở giữa; menu thao tác trên từng trang; thanh dưới có ghi chú, zoom, chỉ số trang, grid và toàn màn hình. SmartCV giữ yêu cầu đã nêu là panel nội dung bên phải; đây là khác biệt sản phẩm với ảnh Canva, còn rail dọc trái và thao tác theo tab có thể học theo mô hình tham khảo.

```text
┌───────────────────────────────────────────────────────────────────────────────┐
│ Thanh tài liệu: Trang chủ | Tệp | Đổi cỡ | Undo/Redo | Tên CV | Chia sẻ | PDF│
├───────────────────────┬──────────────────────────────┬────────────────────────┤
│ Rail dọc bên trái     │ Canvas trung tâm             │ Panel nội dung bên phải│
│ Mẫu / Thành phần      │ ┌────── Trang A4 ────────┐   │ Mẫu | Khối CV | Text   │
│ Văn bản / Tải lên     │ │ CV nhiều cột            │   │ Thành phần | Lớp      │
│ Công cụ / Dự án       │ └─────────────────────────┘   │ Thuộc tính / tìm kiếm  │
│ Ứng dụng              │ ┌────── Trang A4 ────────┐   │ thumbnail dạng lưới   │
│                       │ └─────────────────────────┘   │                        │
├───────────────────────┴──────────────────────────────┴────────────────────────┤
│ Ghi chú | trạng thái lưu | zoom | trang x/y | grid | toàn màn hình             │
└───────────────────────────────────────────────────────────────────────────────┘
```

Mỗi trang có toolbar riêng: đổi thứ tự, khóa, nhân bản, xóa, chèn trang. Ribbon trên kiểu Word chia thanh tài liệu và công cụ theo tab/ngữ cảnh; panel phải hỗ trợ tìm mẫu, kéo khối CV, văn bản, ảnh và xem Layers/Properties. Các thao tác page và element phải tách bạch.

### 7.1. Phạm vi dùng lại và ngoài phạm vi

- **Dùng lại có kiểm tra:** auth/ownership, dữ liệu `general`/`sections`, quyền Pro, bộ phông, crop avatar, API AI theo DTO, logging export.
- **Tích hợp sau khi canvas ổn:** ResumeSections/portfolio, AI viết/dịch, ATS/matching, template adapters từ 34 mẫu Vue.
- **Ngoài Alpha/Beta đầu:** cộng tác realtime, kho stock ảnh/video, marketplace, sao chép asset Canva, thiết kế animation.
- **Không giả định:** 34 Vue component chuyển trực tiếp thành element canvas; adapter/template phải đánh giá từng mẫu.

## 8. GIẢ ĐỊNH SẢN PHẨM VÀ QUYẾT ĐỊNH CÒN CHỜ

Các điểm sau không được coi là đã chốt chỉ vì xuất hiện trong tài liệu:

1. Beta mặc định tạo CV mới hay cho phép clone CV Vue cũ thành bản nháp riêng.
2. Kho mẫu Beta nằm chung trang VueTemplates hay có entry/tab riêng.
3. Đổi mẫu áp dụng cho trang hiện tại hay toàn tài liệu; nội dung/binding nào được giữ, thay hoặc yêu cầu xác nhận.
4. Hỗ trợ desktop-first đến mức nào trên tablet/mobile; persona/nhu cầu trong bản nháp cần kiểm chứng với người dùng.
5. Asset storage, giới hạn upload, định dạng đầu ra và cơ chế phục vụ private/public.
6. Mục tiêu 60 FPS, tỷ lệ save thành công và ngưỡng PDF là mục tiêu tạm; chỉ biến thành KPI sau khi chốt thiết bị, kích thước tài liệu, phép đo và baseline.

Panel công cụ bên phải là yêu cầu SmartCV hiện tại; nếu thay đổi vị trí sau usability test thì cần quyết định của Product Owner.

## 9. ĐIỀU KIỆN ĐÓNG GIAI ĐOẠN 0

Giai đoạn 0 chỉ được đánh dấu hoàn tất khi:

1. Route/consumer matrix có dẫn chứng file và hành vi, gồm cả API ghi, ResumeSections, list/profile, public viewer, AI và export.
2. Canonical JSON cùng projections đã được chọn; có fixture chứng minh từng consumer đọc đúng field và không lộ section bị ẩn/PII ngoài ý muốn.
3. Discriminator Beta được định nghĩa bằng JSON, kèm fallback dữ liệu lịch sử và route/auth rõ ràng.
4. Luồng save/reconcile Resume columns, ResumeSections, embeddings, assets và lỗi retry được đặc tả.
5. Quyết định sản phẩm còn mở được gắn owner/trạng thái; không tự gọi giả định là quyết định đã chốt.
6. PO duyệt wireframe và phạm vi spike. Spike render với mock JSON có thể chạy độc lập; chưa nối persistence cho tới khi data contract được duyệt.

---

## 10. TRẠNG THÁI HIỆN TẠI

Đặc tả hiện đã ghi nhận các sai khác chính giữa consumer và đề xuất Beta, nhưng **Giai đoạn 0 chưa nghiệm thu**. Còn cần xác minh bằng source-linked review và quyết định PO về luồng tạo/clone CV, vị trí panel sau thử nghiệm, hợp đồng projection cuối cùng và API/storage. Không tuyên bố “tương thích 100%” trước khi có fixture/test tích hợp.

Spike render engine bằng mock document có thể được xem xét riêng. Chưa nối save/load, AI, Portfolio hoặc 34 mẫu Vue cho tới khi hợp đồng dữ liệu và quyền truy cập được duyệt.
