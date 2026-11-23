# KẾ HOẠCH TỔNG THỂ PHÁT TRIỂN SMARTCV CANVAS STUDIO (MASTER PLAN)

> **Mã tài liệu:** `PLAN_CANVAS_STUDIO_MASTER`  
> **Ngày lập:** 22/11/2026  
> **Trạng thái:** Đang chờ phê duyệt thực thi (Đặc biệt: Phê duyệt đổi tên tệp `Beta*` và cấu trúc Database tại Mục 2 & Mục 4)  
> **Phạm vi:** Chuẩn hóa kiến trúc trình thiết kế CV dạng Canvas theo trải nghiệm Canva thành sản phẩm chính thức (`Canvas Studio`), thiết kế CSDL riêng biệt, chuẩn hóa lưu trữ mẫu bằng JSON Blueprint cho 10–15 ngành nghề và bảo toàn 100% hệ sinh thái tính năng của CV gốc.

---

## 1. ĐỊNH HƯỚNG & NGUYÊN TẮC KIẾN TRÚC DÀI HẠN

1. **Đặt tên chuẩn sản phẩm vĩnh viễn (Loại bỏ tiền tố `Beta`):**
   * Toàn bộ URL, Controller, Service, View, bảng CSDL và tệp CSS/JS dùng tên định danh kiến trúc **`CanvasStudio`** / **`Canvas`** thay vì `BetaDesigner` / `BetaTemplates`.
   * Việc giới hạn thử nghiệm hay mở công khai cho toàn bộ người dùng được điều khiển hoàn toàn bằng cấu hình `CanvasStudio:AccessMode` (`"AdminOnly"` | `"ProOnly"` | `"Public"`). Khi phát hành chính thức chỉ cần đổi cấu hình sang `"Public"`, không phải đổi tên bất kỳ tệp tin, bảng DB hay đường dẫn URL nào.
2. **Song hành an toàn với hệ thống CV gốc (Vue Builder):**
   * Giữ nguyên 100% luồng `/Resume/Builder/{id}` và `/Resume/VueTemplates` cho các hồ sơ cũ đang hoạt động.
   * Mọi tính năng nghiệp vụ của hệ thống cũ (*Lưu/Auto-save, Xuất PDF, Phiên bản CV theo Job, Chuyển đổi mẫu, Public CV Link, Nộp đơn ứng tuyển, AI Matching/ATS/Rewrite/Translate/Cover Letter, Portfolio*) đều được kết nối đồng bộ sang `Canvas Studio`.
3. **Kho mẫu tinh gọn, thực chiến (10–15 mẫu đa ngành nghề):**
   * Không chạy theo số lượng mẫu sặc sỡ; tập trung **12 mẫu chuẩn mực, tối ưu ATS**, phân bổ rõ cho các nhóm ngành chính kèm dữ liệu mẫu sát thực tế.
4. **Kiến trúc mẫu hiện đại (Declarative JSON Blueprint + Loose Grouping):**
   * Lưu mẫu dưới dạng tệp JSON khai báo độc lập (`Data/CanvasTemplates/*.json`) đồng bộ tự động vào SQL Server, giúp AI và Admin tạo/cập nhật mẫu nhanh mà không sửa code core.
   * Gom nhóm mềm (`Loose Grouping` + `measureAndReflow`): Mặc định gọn gàng, tự đẩy dòng khi gõ dài, nhưng cho phép **Bỏ nhóm (`Ungroup`)** để người dùng tự do sáng tạo bố cục riêng.

---

## 2. QUY HOẠCH CHUẨN HÓA TÊN GỌI & TÁI CẤU TRÚC TỆP TIN (XÓA BỎ HẬU TỐ `BETA`)

### 2.1. Chuẩn hóa Đường dẫn (Routes), Cấu hình & Định danh JSON

| Hạng mục | Hiện tại (Mang tính tạm thời) | Chuẩn mới vĩnh viễn (Product-Grade) | Cơ chế tương thích ngược |
| :--- | :--- | :--- | :--- |
| **URL Trình thiết kế** | `/Resume/BetaDesigner/{id}` | `/Resume/Studio/{id}` | Giữ Redirect `301` từ `BetaDesigner` sang `Studio` |
| **URL Kho mẫu Canvas** | `/Resume/BetaTemplates` | `/Resume/CanvasTemplates` | Giữ Redirect `301` từ `BetaTemplates` sang `CanvasTemplates` |
| **Action Tạo / Nhân bản** | `CreateBeta`, `CloneToBeta` | `CreateCanvas`, `CloneToCanvas` | Cập nhật form post đồng bộ |
| **API Endpoint gốc** | `/api/cvbuilder-beta/...` | `/api/canvas-studio/...` | Hỗ trợ song song route attribute trong giai đoạn chuyển giao |
| **Cấu hình appsettings** | `FeatureFlags:EnableBetaDesigner` | `CanvasStudio:Enabled` & `CanvasStudio:AccessMode` | Đọc fallback cờ cũ nếu cấu hình mới chưa khai báo |
| **JSON Discriminator** | `"editor": "canvas-beta"` | `"editor": "canvas"` | `CVEditorDiscriminator` nhận diện cả `"canvas"` và `"canvas-beta"` |

### 2.2. Danh sách Tệp tin Đề xuất Chuyển đổi & Tách Module

> **Lưu ý tuân thủ Quy tắc An toàn Tệp tin:** Danh sách các tệp mang tên `Beta*` dưới đây **chỉ được di chuyển / thay thế / xóa sau khi người dùng xác nhận rõ ràng**. Tuyệt đối không xóa tự động khi chưa có lệnh duyệt.

#### A. Nhóm Backend (.NET C#)
| Tệp hiện tại (Đề xuất thay thế & xóa sau khi chuyển) | Tệp mới chuẩn hóa | Lý do thay đổi |
| :--- | :--- | :--- |
| `Controllers/CVBuilderBetaApiController.cs` | `Controllers/CanvasStudioApiController.cs` | Đổi sang tên sản phẩm chính thức, kết nối bảng CSDL mới |
| `Services/CanvasBetaTemplateCatalog.cs` | `Services/CanvasTemplateService.cs` | Chuyển từ danh mục hard-code 3 mẫu sang đọc DB `CanvasTemplates` + nạp JSON |
| `Services/CVBetaDataProjector.cs` | `Services/CanvasDataProjector.cs` | Bỏ chữ `Beta`, chuẩn hóa bộ chiếu dữ liệu cho AI/Portfolio/Search |
| `Services/CVBetaPayloadValidator.cs` | `Services/CanvasPayloadValidator.cs` | Bỏ chữ `Beta`, bổ sung kiểm định schema cho `groupId`, `themeTokens` |
| `Services/CVBetaTranslationService.cs` | `Services/CanvasTranslationService.cs` | Bỏ chữ `Beta`, giữ nguyên cơ chế dịch bảo mật PII |

#### B. Nhóm Giao diện (Razor Views, CSS & JS Modules)
Tệp `wwwroot/js/beta-designer.js` hiện nặng **~210 KB (> 4.200 dòng)** sẽ được tách thành các module độc lập trong `wwwroot/js/canvas-studio/` để dễ bảo trì và mở rộng:

| Tệp hiện tại (Đề xuất thay thế & xóa sau khi chuyển) | Tệp / Cấu trúc mới chuẩn hóa | Chức năng từng phần |
| :--- | :--- | :--- |
| `Views/Resume/BetaDesigner.cshtml` | `Views/Resume/Studio.cshtml` | Giao diện trình thiết kế chính thức |
| `Views/Resume/BetaTemplates.cshtml` | `Views/Resume/CanvasTemplates.cshtml` | Giao diện thư viện mẫu lọc theo ngành nghề, bố cục, Free/Pro |
| `wwwroot/css/beta-designer.css` | `wwwroot/css/canvas-studio.css` | Toàn bộ style scoped của trình thiết kế và `@media print` A4 |
| `wwwroot/js/beta-designer.js` | `wwwroot/js/canvas-studio/studio-state.js`<br/>`wwwroot/js/canvas-studio/studio-renderer.js`<br/>`wwwroot/js/canvas-studio/studio-interactions.js`<br/>`wwwroot/js/canvas-studio/studio-ui-panels.js`<br/>`wwwroot/js/canvas-studio/studio-io.js`<br/>`wwwroot/js/canvas-studio/studio-ai.js`<br/>`wwwroot/js/canvas-studio/studio-main.js` | - Quản lý State, Undo/Redo, Dirty status<br/>- Dựng DOM A4, `measureAndReflow`, Sample/Placeholder<br/>- Kéo thả, Resize, Rotate, Smart Guides, Loose Group/Ungroup<br/>- Sidebar 6 tab, Top Toolbar, Popover màu 2D, Theme Tokens<br/>- Lưu API, Upload ảnh, Xuất/In PDF, Admin Save Template<br/>- Công cụ AI Scan, Rewrite Bullet, Dịch CV<br/>- Điểm khởi chạy gắn kết các module |
| `wwwroot/js/beta-designer-adapter.js` | `wwwroot/js/canvas-studio/canvas-data-adapter.js` | Đồng bộ 2 chiều giữa phần tử Canvas và dữ liệu chuẩn `general`/`sections` |
| `wwwroot/js/beta-templates-registry.js` | `wwwroot/js/canvas-studio/canvas-blueprint-engine.js` + `Data/CanvasTemplates/*.json` | Bộ nạp JSON Blueprint thay thế hoàn toàn việc viết hàm JS cộng tọa độ thủ công |
| `wwwroot/js/beta-vue-adapter.js` | `wwwroot/js/canvas-studio/vue-to-canvas-converter.js` | Bộ chuyển đổi tổng quát từ mọi CV Vue cũ sang mẫu Canvas bất kỳ |

#### C. Nhóm Kiểm thử Tự động (Automated Tests)
| Tệp hiện tại (Đề xuất đổi tên) | Tệp mới chuẩn hóa |
| :--- | :--- |
| `tests/CVBetaIntegrationTests/*` | `tests/CanvasStudioIntegrationTests/*` |
| `tests/cv_beta_adapter_tests.js` | `tests/canvas_adapter_tests.js` |
| `tests/cv_beta_persistence_consumer_tests.py` | `tests/canvas_persistence_consumer_tests.py` |
| `tests/cv_beta_print_tests.js` | `tests/canvas_print_tests.js` |
| `tests/cv_beta_template_tests.js` | `tests/canvas_template_tests.js` |
| `tests/cv_beta_ui_controls_tests.js` | `tests/canvas_ui_controls_tests.js` |
| *(Bổ sung mới)* | `tests/canvas_template_linter.js` (Kiểm định hình học tự động cho mọi file mẫu JSON) |

*(Ghi chú: 2 tệp tài liệu cũ trong `docs/Plan/PLAN_CV_BETA_CANVA_FIRST.md` và `JIRA_EPIC_CV_BETA_CANVA_TASKS.md` được giữ nguyên để lưu vết lịch sử thiết kế).*

### 2.3. Bảng Kiểm Toán Toàn Bộ Tệp Bên Ngoài Đang Trỏ Tới (Cross-Reference Audit)

Kết quả quét toàn bộ kho mã nguồn xác định chính xác **8 điểm liên kết chéo bên ngoài** bắt buộc phải cập nhật đồng bộ khi đổi tên để không phát sinh lỗi biên dịch, lỗi 404 hay lỗi điều hướng:

| STT | Tệp đang tham chiếu | Chi tiết đang trỏ tới `Beta*` | Xử lý đồng bộ bắt buộc |
| :-: | :--- | :--- | :--- |
| **1** | `DoAnCS.csproj` (dòng 8) | `<DefaultItemExcludes>...tests\CVBetaIntegrationTests\**...` | Cập nhật thành `tests\CanvasStudioIntegrationTests\**` để tránh lỗi biên dịch trùng hàm `Main` |
| **2** | `Controllers/ResumeController.cs` | Action `Builder` redirect sang `"BetaDesigner"`; các action `BetaDesigner`, `BetaTemplates`, `CreateBeta`, `CloneToBeta` gọi `CanvasBetaTemplateCatalog` & `CVBetaDataProjector` | Đổi sang `Studio`, `CanvasTemplates`, `CreateCanvas`, `CloneToCanvas`; giữ action cũ làm Redirect `301` |
| **3** | `Views/Shared/_Layout.cshtml` (dòng 491–508) | Kiểm tra `RouteData["action"] == "BetaTemplates" \| "BetaDesigner"` và `asp-action="BetaTemplates"` | Cập nhật sang `"CanvasTemplates"` và `"Studio"`; hiển thị theo cấu hình `CanvasStudio:AccessMode` |
| **4** | `Views/Resume/MyResumes.cshtml` (dòng 185–235) | Đang gộp CV có `JsonContent` trỏ về `Builder` (nhờ server redirect) | Phân nhánh rõ: CV Canvas mở thẳng `Url.Action("Studio", "Resume")` kèm nhãn nhận diện chuẩn |
| **5** | `Services/CVEditorDiscriminator.cs` | Enum `CVEditorKind.CanvasBeta`, kiểm tra `editor == "canvas-beta"` | Đổi thành `CVEditorKind.Canvas`; nhận diện đồng thời cả `"canvas"` (mới) và `"canvas-beta"` (cũ) |
| **6** | URL Ảnh trong JSON cũ & `CanvasPayloadValidator.cs` | Ảnh đã tải lên lưu đường dẫn `/api/cvbuilder-beta/asset/...` và whitelist trong `IsSafeImageUrl` | `CanvasStudioApiController` gắn song song `[Route("api/canvas-studio")]` và `[Route("api/cvbuilder-beta")]`; Validator chấp nhận cả 2 tiền tố URL |
| **7** | `appsettings.json` & `appsettings.Development.json` | `FeatureFlags:EnableBetaDesigner` | Chuyển sang `CanvasStudio:Enabled` & `CanvasStudio:AccessMode` (có fallback đọc khóa cũ) |
| **8** | `tests/canvas_interaction_tests.js` & các test files | `require('../wwwroot/js/beta-...')`, đường dẫn tới `.cshtml`/`.css`/`.js` và `window.BETADESIGNER_CONFIG` | Cập nhật toàn bộ đường dẫn `require`/`path.join` sang `wwwroot/js/canvas-studio/*`, `Studio.cshtml`, `canvas-studio.css` và `window.CANVAS_STUDIO_CONFIG` |

---

## 3. KIẾN TRÚC LƯU TRỮ MẪU CV KIỂU CANVA (JSON BLUEPRINT)

### 3.1. Cấu trúc chuẩn của 1 tệp Mẫu (`Data/CanvasTemplates/<slug>.json`)

Mỗi mẫu là một tệp JSON độc lập gồm 4 khối rõ ràng: `metadata`, `theme`, `sampleData`, và `blueprint`:

```json
{
  "schemaVersion": 2,
  "metadata": {
    "templateKey": "it-system-blue",
    "templateName": "Hệ Thống Xanh Chuyên Nghiệp",
    "industryCategory": "IT / Phần mềm",
    "layoutType": "mixed-two-column",
    "isPremium": false,
    "sortOrder": 1,
    "description": "Bố cục hiện đại sử dụng font Public Sans, phân tách rõ ràng kinh nghiệm dự án và kỹ năng cốt lõi."
  },
  "theme": {
    "primaryColor": "#2563eb",
    "headingColor": "#1e3a8a",
    "textColor": "#1e293b",
    "mutedColor": "#64748b",
    "backgroundColor": "#ffffff",
    "headingFont": "Public Sans, Inter, sans-serif",
    "bodyFont": "Public Sans, Inter, sans-serif"
  },
  "sampleData": {
    "general": {
      "fullName": "Nguyễn Anh Tuấn",
      "jobTitle": "NHÀ PHÁT TRIỂN PHẦN MỀM",
      "email": "anhtuan.dev@smartcv.vn",
      "phone": "0912 345 678",
      "address": "TP. Hồ Chí Minh",
      "website": "github.com/anhtuan-dev",
      "summary": "Kỹ sư phần mềm với nền tảng vững chắc về thiết kế kiến trúc hệ thống, tối ưu hiệu năng truy vấn và phát triển ứng dụng web quy mô lớn."
    },
    "sections": [
      {
        "id": "experience",
        "type": "experience",
        "title": "KINH NGHIỆM LÀM VIỆC",
        "isVisible": true,
        "items": [
          {
            "role": "Kỹ sư Phần mềm Cao cấp",
            "company": "Công ty Công nghệ VietMind",
            "time": "01/2024 - 08/2026",
            "desc": "• Dẫn dắt nhóm 6 kỹ sư phát triển kiến trúc dịch vụ mới giúp giảm 35% độ trễ phản hồi API.\n• Thiết lập quy trình kiểm thử tự động CI/CD, giảm đáng kể lỗi phát sinh khi triển khai."
          }
        ]
      }
    ]
  },
  "blueprint": {
    "pageSize": { "name": "A4", "widthMm": 210, "heightMm": 297, "widthPx": 794, "heightPx": 1123 },
    "pages": [
      {
        "id": "page-1",
        "pageIndex": 1,
        "background": "$theme.backgroundColor",
        "elements": [
          {
            "id": "el-fullname",
            "type": "text",
            "groupId": "grp-header-left",
            "autoFlow": true,
            "x": 56, "y": 54, "width": 410, "height": 42,
            "fontFamily": "$theme.headingFont",
            "fontSize": 28,
            "fontWeight": "800",
            "color": "$theme.primaryColor",
            "binding": { "target": "general.fullName", "mode": "two-way" },
            "placeholder": "Nhập họ và tên của bạn"
          }
        ]
      }
    ]
  }
}
```

### 3.2. Ba quy tắc vận hành thông minh (Sample Data vs Placeholder vs User Data)

1. **Tạo CV mới từ Kho Mẫu:**
   * Đổ `sampleData` của đúng ngành nghề đó lên trang A4 (riêng *Họ tên, Email, SĐT* lấy từ hồ sơ tài khoản nếu đã có, hoặc giữ mẫu nếu trống) kèm cờ `isSampleContent: true`. Người dùng thấy ngay bản CV hoàn chỉnh để nhấp vào sửa trực tiếp.
2. **Khi người dùng xóa trắng một ô hoặc thêm mục mới:**
   * Hiển thị dòng nhắc mờ `placeholder` trên Canvas để hướng dẫn cách viết.
   * **Khi In / Xuất PDF / Xem Public Link:** Toàn bộ các phần tử đang rỗng (chỉ hiện `placeholder`) được **ẩn tự động 100%** trên bản xuất.
3. **Khi Đổi sang mẫu khác hoặc Chuyển từ CV Vue cũ sang:**
   * Hệ thống giữ nguyên dữ liệu thật trong `general` và `sections` của người dùng, chạy `canvas-blueprint-engine` để đổ dữ liệu thật vào các vị trí `binding` của mẫu mới (bỏ qua `sampleData` của mẫu).

### 3.3. Gom nhóm mềm (`Loose Grouping`) & Tự đẩy dòng (`measureAndReflow`)

* **Mặc định tiện lợi:** Các phần tử thuộc cùng 1 mục (VD: 1 mục kinh nghiệm hoặc khối Học vấn) có chung `groupId` và `autoFlow: true`. Khi người dùng gõ văn bản dài thêm nhiều dòng, hàm `measureAndReflow()` tự đo `scrollHeight` thực tế và tịnh tiến các nhóm phía dưới xuống (hoặc đẩy sang trang A4 tiếp theo nếu vượt chiều cao trang `1070px`).
* **Tự do phá cách:** Người dùng có thể bấm nút **`Bỏ nhóm (Ungroup)`** trên thanh công cụ (hoặc nhấp đúp chọn phần tử con và kéo sang vị trí tự do). Phần tử đó sẽ chuyển `autoFlow: false` để đặt tự do ở bất kỳ đâu trên mặt giấy mà không bị ép về khuôn cứng.

### 3.4. Quy trình thiết kế mẫu bằng AI + Kiểm định tự động (`Layout Linter`)

Vì bạn giao phần lớn việc thiết kế 10–15 mẫu cho AI, dự án sẽ có script `tests/canvas_template_linter.js` kiểm tra tự động mọi tệp `Data/CanvasTemplates/*.json` trước khi đưa lên giao diện:
* Kiểm tra không có phần tử nào tràn khỏi biên an toàn khổ A4 (`0 <= x`, `x + width <= 794`, `0 <= y`, `y + height <= 1123`).
* Phát hiện va chạm hộp bao (Bounding-Box Overlap) không chủ đích giữa các ô văn bản.
* Kiểm tra mọi đường dẫn `binding.target` hợp lệ với chuẩn `general`/`sections` và mọi biến `$theme.*` đều được khai báo.
* Ngoài ra, tài khoản **Admin** có thêm nút **"Xuất JSON Mẫu"** ngay trên `Studio` để sau khi tinh chỉnh bằng mắt trên màn hình có thể lưu ngược lại thành file mẫu chỉ với 1 cú nhấp chuột.

---

## 4. THIẾT KẾ CHI TIẾT CƠ SỞ DỮ LIỆU (CHỜ XÁC NHẬN TRƯỚC KHI THỰC THI)

> **Quy tắc CSDL bắt buộc:** Thay đổi Schema dưới đây chỉ được triển khai sau khi bạn duyệt. Khi thực thi sẽ cập nhật đồng bộ vào `DtbDoAnCS/SMARTCV_Canvas_Studio_Schema.sql`, `DtbDoAnCS/CreateTables.sql` và cơ chế tự khởi tạo / seeding trong `Program.cs`.

### 4.1. Sơ đồ Quan hệ Thực thể (ERD)

```mermaid
erDiagram
    CanvasTemplates ||--o{ Resumes : "CanvasTemplateId (SET NULL)"
    Resumes ||--o| ResumeCanvasDocuments : "ResumeID (1-1 CASCADE)"
    Resumes ||--o{ ResumeCanvasAssets : "ResumeID (1-N CASCADE)"
    Users ||--o{ ResumeCanvasAssets : "UserID (RESTRICT)"

    CanvasTemplates {
        int Id PK
        nvarchar_80 TemplateKey UK
        nvarchar_150 TemplateName
        nvarchar_80 IndustryCategory
        nvarchar_40 LayoutType
        nvarchar_100 PrimaryFont
        nvarchar_20 AccentColor
        nvarchar_max ThumbnailSvg
        nvarchar_300 ThumbnailUrl
        nvarchar_max BlueprintJson
        nvarchar_max SampleDataJson
        nvarchar_max ThemeJson
        bit IsPremium
        bit IsActive
        int SortOrder
        int UsageCount
        datetime CreatedAt
        datetime UpdatedAt
    }

    Resumes {
        int ResumeID PK
        int UserID FK
        nvarchar_20 EditorType "vue | canvas | pdf"
        int CanvasTemplateId FK "Nullable"
        nvarchar_max JsonContent "Chỉ lưu nội dung nhẹ: general + sections"
    }

    ResumeCanvasDocuments {
        int ResumeID PK,FK
        int SchemaVersion
        nvarchar_max ThemeConfigJson
        nvarchar_max PagesJson
        nvarchar_max UnplacedItemsJson
        int PageCount
        datetime UpdatedAt
    }

    ResumeCanvasAssets {
        int AssetId PK
        int ResumeID FK
        int UserID FK
        nvarchar_255 OriginalFileName
        nvarchar_255 StoredFileName
        nvarchar_500 RelativePath
        nvarchar_50 MimeType
        bigint FileSizeBytes
        datetime CreatedAt
    }
```

### 4.2. Đặc tả Bảng & Cột chi tiết

1. **Bảng mới `CanvasTemplates`:**
   * Lưu danh mục 10–15 mẫu chuẩn. Unique Index trên `TemplateKey` (`IX_CanvasTemplates_TemplateKey`).
   * `Program.cs` tự động đọc các file `.json` trong `Data/CanvasTemplates/` để seed mới hoặc cập nhật `BlueprintJson`/`SampleDataJson`/`ThemeJson` theo `TemplateKey`.
2. **Bảng mới `ResumeCanvasDocuments` (Quan hệ 1–1 với `Resumes`):**
   * Khóa chính kiêm khóa ngoại `ResumeID` (`ON DELETE CASCADE`).
   * Tách toàn bộ cấu trúc đồ họa nặng (`PagesJson`, `ThemeConfigJson`, `UnplacedItemsJson`, `PageCount`) ra khỏi bảng `Resumes`.
   * Nhờ vậy bảng `Resumes` luôn gọn nhẹ, giúp truy vấn danh sách CV, tìm kiếm ứng viên và chạy AI Matching đạt tốc độ cao.
3. **Bảng mới `ResumeCanvasAssets`:**
   * Quản lý tất cả ảnh đại diện / hình minh họa người dùng tải lên trong trình thiết kế Canvas.
   * Khóa ngoại `ResumeID` (`ON DELETE CASCADE`) và `UserID` (`ON DELETE NO ACTION / RESTRICT` để tránh lỗi *Multiple Cascade Paths* của SQL Server). Khi xóa CV sẽ có service dọn sạch tệp vật lý tương ứng trên ổ đĩa.
4. **Mở rộng bảng `Resumes`:**
   * Thêm cột `EditorType NVARCHAR(20) NOT NULL DEFAULT 'vue'` kèm Index `IX_Resumes_EditorType` (giá trị chuẩn: `'vue'`, `'canvas'`, `'pdf'`).
   * Thêm cột `CanvasTemplateId INT NULL` tham chiếu `CanvasTemplates(Id)` (`ON DELETE SET NULL`).
   * **Migration tự động an toàn:** Trong `Program.cs`, các bản ghi CV thử nghiệm đã tạo trước đó (có `"editor": "canvas-beta"` hoặc tiêu đề `"CV Canvas:"`) sẽ được tự động cập nhật `EditorType = 'canvas'` và trích tách phần `designDocument` sang `ResumeCanvasDocuments` mà không mất bất kỳ dữ liệu nào.

---

## 5. MA TRẬN KẾ THỪA & ĐỒNG BỘ TÍNH NĂNG TỪ HỆ THỐNG CV GỐC

| STT | Tính năng từ CV gốc | Giải pháp kỹ thuật trên `Canvas Studio` |
| :---: | :--- | :--- |
| **1** | **Lưu nháp, Auto-save & Chống ghi đè** | Auto-save debounce 2s kèm `SaveRequestId` (idempotent) và kiểm tra nguyên tử `Version` chống xung đột khi mở nhiều tab. |
| **2** | **Quản lý phiên bản CV theo Job (`SMARTCV-16`)** | Hỗ trợ tạo bản sao từ CV Canvas gắn với `TargetJobID` & `TargetCompanyName`; nhân bản đồng thời cả `Resumes` và `ResumeCanvasDocuments` (giữ nguyên hạn mức 5 bản Free / 20 bản Pro và khóa xóa nếu đã nộp đơn). |
| **3** | **Xuất PDF A4 sắc nét & Watermark Free/Pro** | Xuất PDF vector khổ ISO A4 (bôi đen copy được văn bản cho máy đọc ATS), tự ẩn placeholder rỗng; kiểm tra `User.IsPro` để hiển thị/ẩn chân trang watermark đồng nhất với Vue Builder. |
| **4** | **Chuyển đổi từ CV cũ sang Canvas** | Tại `MyResumes` và `Studio`, cho phép nhân bản/chuyển đổi **bất kỳ CV Vue nào** (trong toàn bộ 34 mẫu cũ) sang mẫu Canvas người dùng chọn bằng dữ liệu chuẩn `general` + `sections`. |
| **5** | **Chia sẻ Public CV Link (`/cv/{slug}`) & ViewCount** | Xây dựng chế độ xem chỉ đọc (Read-only Canvas Viewer) cho đường dẫn công khai `/cv/{slug}` khi `EditorType == 'canvas'`, giữ nguyên kiểm soát bật/tắt `IsPublic` và bộ đếm lượt xem `ViewCount`. |
| **6** | **Nộp hồ sơ ứng tuyển (`Applications`)** | Khi ứng viên nộp CV Canvas vào tin tuyển dụng, nhà tuyển dụng mở xem được đúng bản thiết kế Canvas (chế độ Read-only chuẩn A4) và tải PDF trực tiếp. |
| **7** | **Hệ sinh thái AI (ATS, Matcher, Rewrite, Dịch, Cover Letter)** | Vì `CanvasDataProjector` luôn đồng bộ dữ liệu văn bản sạch về `Resumes.JsonContent` (`general` + `sections`) và `ResumeSections` (tôn trọng cờ `isVisible`), toàn bộ AI Job Matcher, ATS Keyword Gap, AI Rewrite Bullet (Local Ollama), Dịch song ngữ Việt ↔ Anh và Tạo Cover Letter hoạt động liền mạch 100%. |
| **8** | **Đồng bộ trang `Portfolio` cá nhân** | `PortfolioController` đọc trực tiếp từ dữ liệu chuẩn hóa của CV Canvas để dựng Career Timeline mà không lộ các mục người dùng đã ẩn. |

---

## 6. DANH MỤC 12 MẪU CV CHUẨN ATS ĐA NGÀNH NGHỀ (KHÔNG LÒE LOẸT)

Bộ mẫu chính thức gồm **12 mẫu chọn lọc** (tối giản, phân cấp chữ rõ ràng, dễ đọc cho cả HR và máy quét ATS):

| # | Mã mẫu (`TemplateKey`) | Tên hiển thị | Nhóm ngành mục tiêu | Bố cục & Phong cách chủ đạo | Hạng |
| :-: | :--- | :--- | :--- | :--- | :---: |
| **1** | `it-system-blue` | Hệ Thống Xanh Hiện Đại | IT / Kỹ sư Phần mềm | Header 2 cột + Thân 1 cột, điểm nhấn xanh `#2563eb`, font `Public Sans` (theo mẫu tham khảo Canva) | Free |
| **2** | `tech-minimal-ats` | Kỹ Thuật Tối Giản ATS | Backend / Data / AI / DevOps | 1 cột thuần túy không ảnh thẻ, tối ưu tuyệt đối cho hệ thống lọc ATS quốc tế, font `Inter` | Free |
| **3** | `fresher-launchpad` | Khởi Đầu Sự Nghiệp | Sinh viên / Thực tập sinh (Fresher) | 1 cột thoáng, đưa Học vấn, Đồ án & Hoạt động ngoại khóa lên trên, font `Be Vietnam Pro` | Free |
| **4** | `finance-audit-classic` | Chuẩn Mực Tài Chính | Kế toán / Kiểm toán / Ngân hàng | 1 cột cổ điển nghiêm túc, đường kẻ mảnh sắc nét, màu xanh đen `#0f172a`, font `Merriweather` + `Inter` | Free |
| **5** | `business-sales-kpi` | Kinh Doanh Đột Phá | Sales / Phát triển kinh doanh / B2B | 2 cột cân đối (Sidebar trái gọn), làm nổi bật con số KPI & thành tích doanh số, font `Montserrat` | Free |
| **6** | `hr-admin-elegance` | Nhân Sự Thanh Lịch | Nhân sự (HR) / Hành chính / Pháp chế | 2 cột nền sáng trang nhã, có khung ảnh đại diện bo góc nhẹ, màu xanh rêu trầm `#0f766e`, font `Nunito` | Free |
| **7** | `marketing-growth-modern` | Tăng Trưởng Tiếp Thị | Marketing / Content / Truyền thông | Bố cục hiện đại chia khối rõ cho Chiến dịch, Kỹ năng công cụ & Liên kết Portfolio, font `Poppins` | Pro |
| **8** | `product-ba-timeline` | Quản Trị Sản Phẩm | Product Manager / BA / UI-UX | Trục dọc Timeline tinh tế nối các mốc phát triển sản phẩm, màu Indigo `#4f46e5`, font `Plus Jakarta Sans` / `Inter` | Pro |
| **9** | `engineering-industrial` | Kỹ Sư Công Nghiệp | Cơ khí / Điện - Điện tử / Xây dựng | Bố cục rõ ràng cho Chứng chỉ hành nghề, Kỹ năng phần mềm kỹ thuật (AutoCAD/PLC) & Dự án thực địa, font `Roboto` | Pro |
| **10** | `education-academic` | Học Thuật & Giảng Dạy | Giáo viên / Giảng viên / Nghiên cứu | Thiết kế đa trang chuẩn học thuật cho Công trình, Chứng chỉ ngoại ngữ & Kinh nghiệm giảng dạy, font `Lora` | Pro |
| **11** | `healthcare-clinical` | Y Dược Chuẩn Mực | Bác sĩ / Dược sĩ / Điều dưỡng | Sạch sẽ, chuẩn mực cho Đào tạo chuyên khoa, Chứng chỉ hành nghề & Thực hành lâm sàng, màu xanh y tế `#0284c7` | Pro |
| **12** | `executive-leadership` | Lãnh Đạo Điều Hành | Trưởng phòng / Giám đốc / Quản lý | Sang trọng, nhấn mạnh Tóm tắt điều hành (Executive Summary) & Thành tựu quản trị, font `Playfair Display` + `Inter` | Pro |

---

## 7. LỘ TRÌNH TRIỂN KHAI 5 GIAI ĐOẠN (EXECUTION ROADMAP)

### Giai đoạn 1A: Chuẩn hóa Tên gọi (`CanvasStudio`), Tách Module & Cập nhật Liên kết Chéo
1. Sau khi người dùng xác nhận danh sách tệp tại Mục 2.2 & 2.3: Tạo mới toàn bộ Controllers, Services, Views, CSS và tách `beta-designer.js` (~210KB) thành các module gọn sạch trong `wwwroot/js/canvas-studio/`.
2. Cập nhật đầy đủ **8 tệp tham chiếu chéo** ở Mục 2.3 (`DoAnCS.csproj`, `ResumeController.cs`, `_Layout.cshtml`, `MyResumes.cshtml`, `CVEditorDiscriminator.cs`, `appsettings*.json`, dual-route cho ảnh cũ và toàn bộ test suites); giữ Redirect `301` từ `/Resume/BetaDesigner` -> `/Resume/Studio` và `/Resume/BetaTemplates` -> `/Resume/CanvasTemplates`.
3. Xóa 17 tệp mang tên `Beta*` cũ sau khi đã chuyển toàn bộ mã nguồn sang cấu trúc mới.
4. **Nghiệm thu GĐ 1A:** Quét `git grep` đảm bảo không còn sót tham chiếu gãy; `dotnet build` 0 lỗi; toàn bộ 68 Integration Tests C# và 53 Unit Tests JS chạy PASS 100%.

### Giai đoạn 1B: Chuẩn hóa Cơ sở Dữ liệu Riêng Biệt (`CanvasTemplates`, `ResumeCanvasDocuments`, `ResumeCanvasAssets`)
1. Tạo các Entity `CanvasTemplate`, `ResumeCanvasDocument`, `ResumeCanvasAsset`; cập nhật `Resume` (`EditorType`, `CanvasTemplateId`) và `AppDbContext`.
2. Tạo script `DtbDoAnCS/SMARTCV_Canvas_Studio_Schema.sql`, cập nhật `DtbDoAnCS/CreateTables.sql` và viết logic auto-migration (tự tách các CV Canvas đã có sang bảng mới) + auto-seeding từ `Data/CanvasTemplates/*.json` trong `Program.cs`.
3. Kết nối `CanvasStudioApiController`, `CanvasTemplateService` và `ResumeController` đọc/ghi trực tiếp trên các bảng CSDL mới.
4. **Nghiệm thu GĐ 1B:** Khởi động server tự động migrate & seed thành công; lưu/tải CV và upload ảnh ghi nhận đúng vào 3 bảng mới; toàn bộ bộ test PASS 100%.

### Giai đoạn 2: Xây dựng JSON Blueprint Engine, Loose Grouping & Layout Linter
1. Xây dựng `canvas-blueprint-engine.js` đọc cấu trúc mẫu JSON, hỗ trợ biến `$theme.*` (đổi màu/font toàn cục 1 chạm).
2. Triển khai cơ chế 3 trạng thái dữ liệu (`sampleData`, `placeholder` tự ẩn khi in, và `binding` dữ liệu thật).
3. Triển khai **Loose Grouping (`Group` / `Ungroup`)** và thuật toán đo chiều cao tự đẩy dòng **`measureAndReflow()`**.
4. Bổ sung nút Admin **"Xuất / Lưu thành Mẫu JSON"** ngay trên `Studio` và xây dựng bộ kiểm tra hình học tự động **`tests/canvas_template_linter.js`**.
5. **Nghiệm thu GĐ2:** Gõ nội dung dài tự động đẩy khối dưới không đè chữ; bấm `Ungroup` kéo tự do mượt mà; in PDF sạch 100% không dính placeholder trống.

### Giai đoạn 3: Kết nối Trọn vẹn Tính năng Kế thừa từ CV Gốc
1. Xây dựng `vue-to-canvas-converter.js` và luồng `CloneToCanvas` hỗ trợ chuyển đổi từ mọi CV Vue cũ sang bất kỳ mẫu Canvas nào.
2. Hoàn thiện trang xem công khai Read-only cho `/cv/{slug}` và màn hình Nhà tuyển dụng xem hồ sơ ứng tuyển (`Applications`) đối với CV Canvas.
3. Đồng bộ `CreateJobVersion` (`SMARTCV-16`) nhân bản cả `ResumeCanvasDocuments`; đồng bộ Watermark gói Free/Pro khi xuất PDF.
4. Cập nhật giao diện `MyResumes.cshtml` và menu điều hướng để hiển thị đồng bộ huy hiệu, bộ lọc và thao tác cho CV Canvas.
5. **Nghiệm thu GĐ3:** Kiểm thử đầu-cuối các luồng Lưu, Nhân bản theo Job, Đổi mẫu giữ chữ, Public Link, Ứng tuyển và toàn bộ công cụ AI (*ATS, Matcher, Rewrite, Translate, Cover Letter, Portfolio*).

### Giai đoạn 4: Thiết kế & Kiểm định 12 Mẫu CV Đa Ngành Nghề
1. Thiết kế tuần tự 12 tệp mẫu chuẩn tại `Data/CanvasTemplates/*.json` (bắt đầu từ mẫu số 1 `it-system-blue` theo phong cách `Public Sans` tham khảo từ Canva), mỗi mẫu đều có dữ liệu mẫu tiếng Việt chuẩn ngành nghề và thumbnail SVG/PNG sắc nét.
2. Chạy `node tests/canvas_template_linter.js` kiểm định từng mẫu (0 tràn lề, 0 chồng lấn chữ, 100% đúng binding).
3. Cập nhật giao diện `/Resume/CanvasTemplates` có bộ lọc theo Ngành nghề, Bố cục (1 cột / 2 cột) và Hạng (Free / Pro).
4. **Nghiệm thu GĐ4:** Cả 12 mẫu hiển thị đẹp, đổ dữ liệu mẫu chuẩn, đổi qua lại giữa 12 mẫu giữ nguyên vẹn nội dung người dùng và in A4 chuẩn xác.

### Giai đoạn 5: Kiểm thử Tổng thể E2E & Mở Phát hành Chính thức (`Public`)
1. Viết bộ kiểm thử tự động kiểm chứng toàn luồng từ Chọn mẫu -> Chỉnh sửa -> Auto-save -> Đổi mẫu -> Xuất PDF -> Public Viewer.
2. Chuyển cấu hình `CanvasStudio:AccessMode` từ `"AdminOnly"` sang `"Public"` để toàn bộ ứng viên sử dụng chính thức.
3. Rà soát bảo mật lần cuối (IDOR, XSS, Magic Bytes upload ảnh, giới hạn dung lượng).

---

## 8. CÁC ĐIỂM CẦN BẠN XÁC NHẬN ĐỂ BẮT ĐẦU GIAI ĐOẠN 1

1. **Tên gọi chuẩn:** Bạn có đồng ý dùng bộ tên **`Studio`** (`/Resume/Studio/{id}`) và **`CanvasTemplates`** (`/Resume/CanvasTemplates`) để thay thế hoàn toàn chữ `Beta` không?
2. **Xác nhận thay đổi CSDL:** Bạn có phê duyệt tạo 3 bảng (`CanvasTemplates`, `ResumeCanvasDocuments`, `ResumeCanvasAssets`) và thêm 2 cột (`EditorType`, `CanvasTemplateId`) vào bảng `Resumes` như **Mục 4** không?
3. **Xác nhận thay thế/xóa tệp `Beta*` cũ:** Khi triển khai Giai đoạn 1, sau khi chuyển toàn bộ logic sang các tệp `CanvasStudio*` mới và chạy pass 100% test, bạn có cho phép xóa các tệp `Beta*` cũ liệt kê ở **Mục 2.2** để sạch kho mã nguồn không?
