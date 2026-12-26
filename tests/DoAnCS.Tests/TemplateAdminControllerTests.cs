using System.Reflection;
using DoAnCS.Controllers;
using DoAnCS.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DoAnCS.Tests;

public sealed class TemplateAdminControllerTests
{
    private static CanvasTemplate MakeTemplate(int id, string key, string name, bool isActive = true, int sortOrder = 1) =>
        new()
        {
            Id = id,
            TemplateKey = key,
            TemplateName = name,
            IndustryCategory = "IT, Chuẩn ATS",
            LayoutType = id % 2 == 0 ? "two-column" : "single-column",
            Badge = "Chuẩn ATS",
            Description = $"Mô tả mẫu {name}",
            PrimaryFont = "Inter, sans-serif",
            AccentColor = "#2563eb",
            ThemeJson = """{"primaryColor":"#2563eb","headingFont":"Inter, sans-serif","bodyFont":"Inter, sans-serif"}""",
            SampleDataJson = """{"general":{"fullName":"Nguyễn Văn A"},"sections":{}}""",
            BlueprintJson = """{"staticElements":[],"flows":[]}""",
            IsActive = isActive,
            SortOrder = sortOrder,
            UsageCount = 0
        };

    [Fact]
    public void TemplateAdminController_RequiresAdminRole()
    {
        var attr = typeof(TemplateAdminController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
        Assert.Equal("Admin", attr!.Roles);
    }

    [Fact]
    public async Task Index_PaginatesTenPerPage_CountsUsageFromResumes_AndFilters()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        for (int i = 1; i <= 12; i++)
        {
            db.CanvasTemplates.Add(MakeTemplate(i, $"tpl-{i}", $"Mẫu CV số {i}", isActive: i != 12, sortOrder: i));
        }
        db.Users.Add(new User { UserID = 1, FullName = "Admin", Email = "admin@smartcv.vn", Role = "Admin" });
        db.Resumes.AddRange(
            new Resume { ResumeID = 1, UserID = 1, Title = "CV 1", CanvasTemplateId = 1, EditorType = "canvas" },
            new Resume { ResumeID = 2, UserID = 1, Title = "CV 2", CanvasTemplateId = 1, EditorType = "canvas" }
        );
        await db.SaveChangesAsync();

        var ctrl = new TemplateAdminController(db);
        TestHelpers.AttachUser(ctrl, 1, "Admin");

        // Trang 1 phải có đúng 10 mẫu, tổng 2 trang, mẫu #1 có 2 lượt dùng, TemplatesPreviewJson gồm đủ 12 mẫu (cả mẫu ẩn #12)
        var res1 = Assert.IsType<ViewResult>(await ctrl.Index(page: 1));
        var rows1 = Assert.IsType<List<TemplateAdminRowVm>>(res1.Model);
        Assert.Equal(10, rows1.Count);
        Assert.Equal(2, rows1[0].UsageCount);
        Assert.Equal(12, ctrl.ViewBag.TotalCount);
        Assert.Equal(11, ctrl.ViewBag.ActiveCount);
        Assert.Equal(1, ctrl.ViewBag.HiddenCount);
        Assert.Equal(2, ctrl.ViewBag.TotalPages);
        Assert.Contains("tpl-12", (string)ctrl.ViewBag.TemplatesPreviewJson);

        // Lọc theo trạng thái "hidden" chỉ trả về đúng mẫu #12
        var resHidden = Assert.IsType<ViewResult>(await ctrl.Index(status: "hidden"));
        var hiddenRows = Assert.IsType<List<TemplateAdminRowVm>>(resHidden.Model);
        Assert.Single(hiddenRows);
        Assert.Equal("tpl-12", hiddenRows[0].TemplateKey);
    }

    [Fact]
    public async Task ToggleActive_And_Update_PreventHidingLastActiveTemplate_AndSyncThemeJson()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.CanvasTemplates.AddRange(
            MakeTemplate(1, "modern-minimalist", "Tối Giản Chuẩn ATS", isActive: true, sortOrder: 1),
            MakeTemplate(2, "classic-harvard", "Cổ Điển Harvard", isActive: true, sortOrder: 2)
        );
        await db.SaveChangesAsync();

        var ctrl = new TemplateAdminController(db);
        TestHelpers.AttachUser(ctrl, 1, "Admin");

        // Ẩn mẫu thứ 2 thành công (còn lại 1 mẫu đang bật)
        var hide2 = await ctrl.ToggleActive(new ToggleTemplateActiveDto { Id = 2 });
        Assert.IsType<OkObjectResult>(hide2);

        // Cố ẩn mẫu cuối cùng đang bật (#1) qua ToggleActive -> phải bị chặn 400 BadRequest
        var hideLast = await ctrl.ToggleActive(new ToggleTemplateActiveDto { Id = 1 });
        Assert.IsType<BadRequestObjectResult>(hideLast);

        // Cố ẩn mẫu cuối cùng đang bật (#1) qua Update -> cũng phải bị chặn 400 BadRequest
        var updateHideLast = await ctrl.Update(new UpdateTemplateDto
        {
            Id = 1,
            TemplateName = "Tối Giản Chuẩn ATS",
            IsActive = false
        });
        Assert.IsType<BadRequestObjectResult>(updateHideLast);

        // Cập nhật màu nhấn & font chữ cho mẫu #1 -> đồng bộ cả cột lẫn ThemeJson
        var updateOk = await ctrl.Update(new UpdateTemplateDto
        {
            Id = 1,
            TemplateName = "Tối Giản Chuẩn ATS v2",
            IndustryCategory = "IT, Chuẩn ATS, Thực tập / Fresher",
            LayoutType = "single-column",
            Badge = "Khuyên dùng cho Tech / Dev",
            PrimaryFont = "Be Vietnam Pro, sans-serif",
            AccentColor = "#0d9488",
            Description = "Mô tả đã cập nhật",
            SortOrder = 5,
            IsActive = true
        });
        Assert.IsType<OkObjectResult>(updateOk);

        var updated = await db.CanvasTemplates.FindAsync(1);
        Assert.NotNull(updated);
        Assert.Equal("Tối Giản Chuẩn ATS v2", updated!.TemplateName);
        Assert.Equal("#0d9488", updated.AccentColor);
        Assert.Equal("Be Vietnam Pro, sans-serif", updated.PrimaryFont);
        Assert.Equal(5, updated.SortOrder);

        var theme = JObject.Parse(updated.ThemeJson!);
        Assert.Equal("#0d9488", theme["primaryColor"]?.ToString());
        Assert.Equal("Be Vietnam Pro, sans-serif", theme["headingFont"]?.ToString());
        Assert.Equal("Be Vietnam Pro, sans-serif", theme["bodyFont"]?.ToString());
    }
}
