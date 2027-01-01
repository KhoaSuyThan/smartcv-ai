using System.Text;
using DoAnCS.Controllers;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DoAnCS.Tests;

public sealed class ProfileBlocksTests
{
    // Header PNG hợp lệ tối thiểu (8-byte magic + IHDR) phục vụ kiểm thử FileSecurityHelper.ValidateImage
    private static readonly byte[] MinimalPngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x02, 0x00, 0x00, 0x00, 0x90, 0x77, 0x53, 0xDE
    ];

    private static IFormFile CreateFakePng(string fileName = "avatar.png")
    {
        var stream = new MemoryStream(MinimalPngBytes);
        return new FormFile(stream, 0, stream.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
    }

    private static (ProfileBlocksController Controller, string TempUploads) CreateController(
        DoAnCS.Data.AppDbContext db,
        int userId)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"smartcv72_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var config = TestHelpers.CreateConfiguration(new Dictionary<string, string?>
        {
            ["Storage:UploadsFolder"] = tempDir
        });
        var env = new FakeWebHostEnvironment { ContentRootPath = tempDir };
        var cache = new MemoryCache(new MemoryCacheOptions());
        var ctrl = new ProfileBlocksController(db, config, env, cache);
        TestHelpers.AttachUser(ctrl, userId, "User");
        return (ctrl, tempDir);
    }

    [Fact]
    public void Validator_AllowsProfileBlocksAvatarUrl_AndBlocksJavascript()
    {
        string validPayload = """
        {
          "editor": "canvas",
          "schemaVersion": 2,
          "designDocument": {
            "pages": [
              {
                "id": "page-1",
                "elements": [
                  { "id": "el-avatar", "type": "image", "x": 40, "y": 40, "width": 120, "height": 120, "src": "/api/profile-blocks/avatar/42?v=123" }
                ]
              }
            ]
          }
        }
        """;

        var ok = CanvasPayloadValidator.ValidateAndSanitize(validPayload);
        Assert.True(ok.IsValid, ok.ErrorMessage);

        string xssPayload = validPayload.Replace("/api/profile-blocks/avatar/42?v=123", "javascript:alert(1)");
        var bad = CanvasPayloadValidator.ValidateAndSanitize(xssPayload);
        Assert.False(bad.IsValid);
    }

    [Fact]
    public void FileSecurityHelper_AcceptsCommonRasterImageFormats_AndRejectsSvgAndSpoofedFiles()
    {
        static IFormFile MakeFile(string name, byte[] bytes) =>
            new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name);

        Assert.True(FileSecurityHelper.ValidateImage(MakeFile("a.png", MinimalPngBytes)).IsValid);
        Assert.Equal(".jpg", FileSecurityHelper.ValidateImage(MakeFile("a.jpg", [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10])).SafeExtension);
        Assert.Equal(".jpg", FileSecurityHelper.ValidateImage(MakeFile("a.jfif", [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10])).SafeExtension);
        Assert.Equal(".webp", FileSecurityHelper.ValidateImage(MakeFile("a.webp", Encoding.ASCII.GetBytes("RIFF\x24\x00\x00\x00WEBPVP8 "))).SafeExtension);
        Assert.Equal(".gif", FileSecurityHelper.ValidateImage(MakeFile("a.gif", Encoding.ASCII.GetBytes("GIF89a\x01\x00\x01\x00"))).SafeExtension);
        Assert.Equal(".bmp", FileSecurityHelper.ValidateImage(MakeFile("a.bmp", [0x42, 0x4D, 0x36, 0x00, 0x00, 0x00])).SafeExtension);
        Assert.Equal(".avif", FileSecurityHelper.ValidateImage(MakeFile("a.avif", [0x00, 0x00, 0x00, 0x1C, 0x66, 0x74, 0x79, 0x70, 0x61, 0x76, 0x69, 0x66])).SafeExtension);
        // Ảnh đổi đuôi từ WebP sang .jpg (hay gặp khi tải từ Zalo/Chrome) vẫn nhận đúng định dạng thật .webp
        Assert.Equal(".webp", FileSecurityHelper.ValidateImage(MakeFile("zalo.jpg", Encoding.ASCII.GetBytes("RIFF\x24\x00\x00\x00WEBPVP8 "))).SafeExtension);

        // Chặn tuyệt đối SVG và file giả mạo nội dung
        Assert.False(FileSecurityHelper.ValidateImage(MakeFile("evil.svg", Encoding.UTF8.GetBytes("<svg></svg>"))).IsValid);
        Assert.False(FileSecurityHelper.ValidateImage(MakeFile("fake.png", Encoding.UTF8.GetBytes("<html>script</html>"))).IsValid);
    }

    [Fact]
    public void ContactLinksHelper_ParsesAndMergesPortfolioLinksTwoWay()
    {
        string existing = "https://linkedin.com/in/old\nhttps://github.com/olduser\nhttps://old.dev\nhttps://behance.net/extra";
        var parsed = ProfileContactLinksHelper.ParseFromUserFields(existing, "Quận 1, TP.HCM");

        Assert.Equal("https://github.com/olduser", parsed.Github);
        Assert.Equal("https://linkedin.com/in/old", parsed.Linkedin);
        Assert.Equal("https://old.dev", parsed.Portfolio);
        Assert.Equal("Quận 1, TP.HCM", parsed.Address);

        var updated = new ProfileContactLinksData
        {
            Github = "https://github.com/newuser",
            Linkedin = "https://linkedin.com/in/new",
            Portfolio = "https://new.dev",
            Address = "TP. Thủ Đức"
        };
        string? merged = ProfileContactLinksHelper.BuildMergedPortfolioLinks(existing, updated);

        Assert.NotNull(merged);
        Assert.Contains("https://github.com/newuser", merged);
        Assert.Contains("https://linkedin.com/in/new", merged);
        Assert.Contains("https://new.dev", merged);
        Assert.Contains("https://behance.net/extra", merged);
        Assert.DoesNotContain("olduser", merged);
    }

    [Fact]
    public async Task ProfileBlocks_CrudBatchAndMultiPriorityPerCategory()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.Users.Add(new User { UserID = 10, FullName = "Nguyễn Văn Test", Email = "test@smartcv.vn", Phone = "0901234567" });
        await db.SaveChangesAsync();

        var (ctrl, tempDir) = CreateController(db, 10);
        try
        {
            // Cho phép bật nhiều mục ưu tiên cùng nhóm (Vault v2: điền tuần tự items.0, items.1, items.2...)
            await ctrl.Create(new ProfileBlockDto { Category = "education", Title = "HUTECH", IsDefault = true, RoleTags = ["Backend"] }, default);
            await ctrl.Create(new ProfileBlockDto { Category = "education", Title = "Bách Khoa", IsDefault = true, RoleTags = ["Full-Stack"] }, default);

            var eduDefaults = await db.UserProfileBlocks.Where(b => b.UserID == 10 && b.Category == "education" && b.IsDefault).ToListAsync();
            Assert.Equal(2, eduDefaults.Count);

            // Batch vượt quá 50 mục bị từ chối
            var tooMany = Enumerable.Range(1, 51).Select(i => new ProfileBlockDto { Category = "skill", Title = $"Skill {i}" }).ToList();
            var badBatch = await ctrl.CreateBatch(new ProfileBlockBatchDto { Items = tooMany }, default);
            Assert.IsType<BadRequestObjectResult>(badBatch);

            // Batch hợp lệ 3 mục kỹ năng
            var goodBatch = await ctrl.CreateBatch(new ProfileBlockBatchDto
            {
                Items =
                [
                    new ProfileBlockDto { Category = "skill", Title = "C# / ASP.NET Core", RoleTags = ["Backend"] },
                    new ProfileBlockDto { Category = "skill", Title = "SQL Server", RoleTags = ["Backend"] },
                    new ProfileBlockDto { Category = "hobby", Title = "Chạy bộ" }
                ]
            }, default);
            Assert.IsType<OkObjectResult>(goodBatch);

            var listRes = await ctrl.List("skill", "Backend", default) as OkObjectResult;
            Assert.NotNull(listRes);
            var jo = JObject.FromObject(listRes!.Value!);
            Assert.Equal(2, jo["items"]?.Count());
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task CustomRoleTags_AddListAssignFilterAndDelete()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.Users.Add(new User { UserID = 15, FullName = "Tag User", Email = "tag@smartcv.vn" });
        await db.SaveChangesAsync();

        var (ctrl, tempDir) = CreateController(db, 15);
        try
        {
            var addRes = await ctrl.AddRoleTag(new RoleTagDto { Name = "UI/UX Design" }, default) as OkObjectResult;
            Assert.NotNull(addRes);

            // Trùng tên (không phân biệt hoa/thường) phải bị chặn
            var dupRes = await ctrl.AddRoleTag(new RoleTagDto { Name = "ui/ux design" }, default);
            Assert.IsType<BadRequestObjectResult>(dupRes);

            // Trùng ngành mặc định cũng bị chặn
            var defDup = await ctrl.AddRoleTag(new RoleTagDto { Name = "Backend" }, default);
            Assert.IsType<BadRequestObjectResult>(defDup);

            // Gắn ngành tùy chỉnh vào 1 block và lọc theo ngành đó
            await ctrl.Create(new ProfileBlockDto { Category = "project", Title = "Thiết kế App", RoleTags = ["UI/UX Design"] }, default);
            var listFiltered = await ctrl.List(null, "UI/UX Design", default) as OkObjectResult;
            Assert.NotNull(listFiltered);
            var listJson = JObject.FromObject(listFiltered!.Value!);
            Assert.Single(listJson["items"]!);

            // Đảm bảo GET /api/profile-blocks không bao giờ trả bản ghi custom_role_tags
            var allBlocks = await ctrl.List(null, "all", default) as OkObjectResult;
            var allJson = JObject.FromObject(allBlocks!.Value!);
            Assert.Single(allJson["items"]!);

            var delRes = await ctrl.DeleteRoleTag("UI/UX Design", default);
            Assert.IsType<OkObjectResult>(delRes);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task UploadAvatar_EnforcesMaxThreeImages_AndFirstIsDefault()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.Users.Add(new User { UserID = 20, FullName = "Avatar User", Email = "avt@smartcv.vn" });
        await db.SaveChangesAsync();

        var (ctrl, tempDir) = CreateController(db, 20);
        try
        {
            var r1 = await ctrl.UploadAvatar(CreateFakePng("1.png"), default);
            var r2 = await ctrl.UploadAvatar(CreateFakePng("2.png"), default);
            var r3 = await ctrl.UploadAvatar(CreateFakePng("3.png"), default);
            var r4 = await ctrl.UploadAvatar(CreateFakePng("4.png"), default);

            Assert.IsType<OkObjectResult>(r1);
            Assert.IsType<OkObjectResult>(r2);
            Assert.IsType<OkObjectResult>(r3);
            Assert.IsType<BadRequestObjectResult>(r4);

            var avatars = await db.UserProfileBlocks.Where(b => b.UserID == 20 && b.Category == ProfileContactLinksHelper.AvatarCategory).ToListAsync();
            Assert.Equal(3, avatars.Count);
            Assert.Single(avatars, a => a.IsDefault);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task SaveContactLinks_AndSyncToResumes_UpdatesUserResumesAndCanvasDocument()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.Users.Add(new User
        {
            UserID = 30,
            FullName = "Trần Minh Khoa",
            Email = "khoa@smartcv.vn",
            Phone = "0988777666",
            Address = "TP.HCM"
        });
        var resume = new Resume
        {
            ResumeID = 100,
            UserID = 30,
            Title = "CV Backend",
            FullName = "Nguyễn Văn A",
            Email = "old@example.com",
            EditorType = "canvas",
            JsonContent = """{"general":{"fullName":"Nguyễn Văn A","email":"old@example.com"},"sections":[{"id":"education","type":"education","items":[{"school":"Old School"}]}]}"""
        };
        var canvasDoc = new ResumeCanvasDocument
        {
            ResumeID = 100,
            PagesJson = """{"pageSize":"A4","pages":[{"id":"page-1","elements":[{"id":"el-name","type":"text","x":50,"y":40,"width":300,"height":30,"text":"Nguyễn Văn A","binding":{"target":"general.fullName"}},{"id":"el-email","type":"text","x":50,"y":80,"width":200,"height":20,"text":"old@example.com","binding":{"target":"general.email"}},{"id":"el-edu-time","type":"text","x":50,"y":230,"width":120,"height":20,"text":"2022 - 2026","binding":{"target":"sections.education.items.0.time"}},{"id":"el-edu-0","type":"text","x":50,"y":250,"width":300,"height":20,"text":"Old School","runs":[{"t":"Old ","fw":"bold"},{"t":"School"}],"binding":{"target":"sections.education.items.0.school"}},{"id":"el-proj-0","type":"text","x":50,"y":300,"width":300,"height":20,"text":"Old Project 0","binding":{"target":"sections.projects.items.0.name"}},{"id":"el-proj-1","type":"text","x":50,"y":360,"width":300,"height":20,"text":"Old Project 1","binding":{"target":"sections.projects.items.1.name"}}]}]}"""
        };
        db.Resumes.Add(resume);
        db.ResumeCanvasDocuments.Add(canvasDoc);
        db.UserProfileBlocks.AddRange(
            new UserProfileBlock { UserID = 30, Category = "education", Title = "Đại học HUTECH", IsDefault = true },
            new UserProfileBlock { UserID = 30, Category = "project", Title = "SmartCV AI", Organization = "Lead Backend", IsDefault = true },
            new UserProfileBlock { UserID = 30, Category = "project", Title = "Realtime Proctor", Organization = "AI Engineer", IsDefault = true }
        );
        await db.SaveChangesAsync();

        var (ctrl, tempDir) = CreateController(db, 30);
        try
        {
            await ctrl.SaveContactLinks(new ContactLinksDto
            {
                Github = "github.com/khoa-dev",
                Portfolio = "khoa.dev",
                Linkedin = "linkedin.com/in/khoa-dev",
                Address = "TP. Thủ Đức, TP.HCM"
            }, default);

            var user = await db.Users.FindAsync(30);
            Assert.NotNull(user);
            Assert.Contains("https://github.com/khoa-dev", user!.PortfolioLinks ?? "");
            Assert.Equal("TP. Thủ Đức, TP.HCM", user.Address);

            var syncRes = await ctrl.SyncToAllResumes(new SyncProfileToResumesRequest
            {
                IncludeBasicProfile = true,
                IncludePriorityBlocks = true,
                CurrentResumeId = 100
            }, default);
            var syncOk = Assert.IsType<OkObjectResult>(syncRes);
            var syncJson = JObject.FromObject(syncOk.Value!);
            Assert.True(syncJson["currentResumeVersion"]?.Value<int>() > 1);

            var updatedResume = await db.Resumes.FindAsync(100);
            var updatedDoc = await db.ResumeCanvasDocuments.FindAsync(100);

            Assert.Equal("Trần Minh Khoa", updatedResume!.FullName);
            Assert.Equal("khoa@smartcv.vn", updatedResume.Email);
            Assert.Equal("TP. Thủ Đức, TP.HCM", updatedResume.Address);
            Assert.Contains("Đại học HUTECH", updatedResume.JsonContent ?? "");

            Assert.Contains("Trần Minh Khoa", updatedDoc!.PagesJson);
            Assert.Contains("github.com/khoa-dev", updatedDoc.PagesJson);
            Assert.DoesNotContain("el-contact-portfolio", updatedDoc.PagesJson);
            Assert.DoesNotContain("el-contact-linkedin", updatedDoc.PagesJson);
            // Mốc năm học "2022 - 2026" không bao giờ bị nhận nhầm thành SĐT "0988777666"
            Assert.Contains("2022 - 2026", updatedDoc.PagesJson);
            // Nhiều mục dự án ưu tiên được điền tuần tự vào items.0 và items.1
            Assert.Contains("Đại học HUTECH", updatedDoc.PagesJson);
            Assert.Contains("SmartCV AI", updatedDoc.PagesJson);
            Assert.Contains("Realtime Proctor", updatedDoc.PagesJson);
            // Xóa runs cũ khi sync text mới để không lệch Inline Rich Text Runs
            Assert.DoesNotContain("\"Old \"", updatedDoc.PagesJson);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task SyncFromUserProfileToVault_SyncsAvatarAndSkills_WithoutOverwritingCustomBlocks()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        string tempDir = Path.Combine(Path.GetTempPath(), $"smartcv_sync_{Guid.NewGuid():N}");
        string avtDir = Path.Combine(tempDir, "avt");
        Directory.CreateDirectory(avtDir);

        try
        {
            string avatarFile = "profile1.png";
            await File.WriteAllBytesAsync(Path.Combine(avtDir, avatarFile), MinimalPngBytes);

            var user = new User
            {
                UserID = 10,
                FullName = "Nguyễn An",
                Email = "an@smartcv.vn",
                AvatarUrl = "/avt/" + avatarFile,
                Skills = "C#, .NET Core; SQL Server\n• Docker, c#",
                PortfolioLinks = "https://github.com/an-dev",
                Address = "TP.HCM"
            };
            db.Users.Add(user);
            // Block kỹ năng tự tạo riêng của người dùng phải được bảo toàn
            db.UserProfileBlocks.Add(new UserProfileBlock
            {
                UserID = 10,
                Category = "skill",
                Title = "Kỹ năng mềm riêng",
                DescriptionHtml = "• Thuyết trình",
                ContentJson = "{}",
                IsDefault = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            await ProfileContactLinksHelper.SyncFromUserProfileToVaultAsync(db, user, default, tempDir);

            // Gọi lại lần 2 không tạo bản sao trùng
            await ProfileContactLinksHelper.SyncFromUserProfileToVaultAsync(db, user, default, tempDir);

            var blocks = await db.UserProfileBlocks.Where(b => b.UserID == 10).ToListAsync();
            var syncedSkills = blocks.Where(b => b.Category == "skill" && b.Title == ProfileContactLinksHelper.SyncedSkillTitle).ToList();
            var syncedAvatars = blocks.Where(b => b.Category == "avatar").ToList();
            var customSkill = blocks.FirstOrDefault(b => b.Title == "Kỹ năng mềm riêng");

            Assert.Single(syncedSkills);
            Assert.Contains("• C#", syncedSkills[0].DescriptionHtml);
            Assert.Contains("• .NET Core", syncedSkills[0].DescriptionHtml);
            Assert.Contains("• SQL Server", syncedSkills[0].DescriptionHtml);
            Assert.Contains("• Docker", syncedSkills[0].DescriptionHtml);
            Assert.Equal(4, syncedSkills[0].DescriptionHtml!.Split('\n').Length);
            Assert.NotNull(customSkill);

            Assert.Single(syncedAvatars);
            Assert.True(syncedAvatars[0].IsDefault);
            var avatarMeta = JObject.Parse(syncedAvatars[0].ContentJson!);
            string copiedFile = Path.Combine(tempDir, "profile-avatars", avatarMeta["fileName"]!.ToString());
            Assert.True(File.Exists(copiedFile));

            // Xóa ảnh trên /Account/Profile -> chỉ xóa block avatar đồng bộ
            user.AvatarUrl = null;
            await ProfileContactLinksHelper.SyncAvatarFromUserProfileAsync(db, user, tempDir, default);
            Assert.Empty(await db.UserProfileBlocks.Where(b => b.UserID == 10 && b.Category == "avatar").ToListAsync());
            Assert.False(File.Exists(copiedFile));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }
}
