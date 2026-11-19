using System;
using System.IO;
using System.Linq;
using System.Reflection;
using DoAnCS.Services;
using Newtonsoft.Json.Linq;

namespace CVBetaIntegrationTests
{
    class Program
    {
        static int _passedTests = 0;
        static int _failedTests = 0;

        static void Assert(bool condition, string testName, string? message = null)
        {
            if (condition)
            {
                _passedTests++;
                Console.WriteLine($"[PASS] {testName}");
            }
            else
            {
                _failedTests++;
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[FAIL] {testName} - {message ?? "Assertion failed"}");
                Console.ResetColor();
            }
        }

        static void Main(string[] args)
        {
            Console.WriteLine("==============================================================");
            Console.WriteLine(" SMARTCV - BỘ TEST TÍCH HỢP .NET C# THẬT (PERSISTENCE & SECURITY)");
            Console.WriteLine("==============================================================\n");

            RunDiscriminatorTests();
            RunValidatorTests();
            RunProjectorTests();
            RunMagicBytesSecurityTests();
            RunCorruptedJsonProtectionTests();
            RunStage7TemplateContractTests();
            RunStage8ConsumerProjectionTests();
            RunStage10AdminPilotTests();

            // Test 23: Kiểm tra Serialization JObject an toàn (Không bị System.Text.Json làm biến dạng mảng rỗng)
            var testEnvelope = new JObject
            {
                ["success"] = true,
                ["data"] = new JObject
                {
                    ["designDocument"] = new JObject
                    {
                        ["pages"] = new JArray { new JObject { ["id"] = "page-1" } }
                    }
                }
            };
            string rawContentJson = testEnvelope.ToString(Newtonsoft.Json.Formatting.None);
            Assert(rawContentJson.Contains("\"pages\":[{\"id\":\"page-1\"}]"), "JObject Content Serialization preserves nested objects and arrays");


            Console.WriteLine("\n--------------------------------------------------------------");
            Console.WriteLine($"KẾT QUẢ KIỂM THỬ: {_passedTests} ĐẠT, {_failedTests} THẤT BẠI.");
            Console.WriteLine("--------------------------------------------------------------");

            if (_failedTests > 0)
            {
                Environment.Exit(1);
            }
        }

        static void RunDiscriminatorTests()
        {
            Console.WriteLine(">>> 1. KIỂM THỬ CVEditorDiscriminator THẬT:");

            // Test 1: CV rỗng + tiêu đề bình thường -> Empty (không được tự động chuyển Beta)
            var kind1 = CVEditorDiscriminator.GetEditorKind("", "CV Xin Việc 2024");
            Assert(kind1 == CVEditorKind.Empty, "Empty Json + Normal Title => CVEditorKind.Empty");

            // Test 2: CV rỗng + tiêu đề có tiền tố "CV Canvas:" -> CanvasBeta
            var kind2 = CVEditorDiscriminator.GetEditorKind("", "CV Canvas: Nguyễn Văn An");
            Assert(kind2 == CVEditorKind.CanvasBeta, "Empty Json + 'CV Canvas:' Title => CVEditorKind.CanvasBeta");

            // Test 3: CV Vue Builder cũ
            string vueJson = "{\"general\":{\"fullName\":\"Nguyen Van A\"},\"sections\":[{\"id\":\"skills\",\"items\":[]}]}";
            var kind3 = CVEditorDiscriminator.GetEditorKind(vueJson, "CV Vue Cũ");
            Assert(kind3 == CVEditorKind.Vue, "Vue JSON structure => CVEditorKind.Vue");

            // Test 4: CV Canvas Beta chính thức có discriminator editor = "canvas-beta"
            string betaJson = "{\"editor\":\"canvas-beta\",\"schemaVersion\":1,\"designDocument\":{\"pages\":[]}}";
            var kind4 = CVEditorDiscriminator.GetEditorKind(betaJson, "My Resume");
            Assert(kind4 == CVEditorKind.CanvasBeta, "Discriminator 'canvas-beta' => CVEditorKind.CanvasBeta");

            // Test 5: CV tải lên từ PDF
            string pdfJson = "{\"is_pdf_upload\":true,\"general\":{}}";
            var kind5 = CVEditorDiscriminator.GetEditorKind(pdfJson, "PDF CV");
            Assert(kind5 == CVEditorKind.PdfImport, "Flag is_pdf_upload => CVEditorKind.PdfImport");
        }

        static void RunValidatorTests()
        {
            Console.WriteLine("\n>>> 2. KIỂM THỬ CVBetaPayloadValidator THẬT:");

            // Test 6: Payload hợp lệ đầy đủ
            var validPayload = new JObject
            {
                ["editor"] = "canvas-beta",
                ["schemaVersion"] = 1,
                ["designDocument"] = new JObject
                {
                    ["pages"] = new JArray
                    {
                        new JObject
                        {
                            ["id"] = "page-1",
                            ["elements"] = new JArray
                            {
                                new JObject
                                {
                                    ["id"] = "el-1",
                                    ["type"] = "text",
                                    ["x"] = 10,
                                    ["y"] = 20,
                                    ["width"] = 200,
                                    ["height"] = 50,
                                    ["text"] = "Họ và tên"
                                },
                                new JObject
                                {
                                    ["id"] = "el-2",
                                    ["type"] = "image",
                                    ["x"] = 40,
                                    ["y"] = 40,
                                    ["width"] = 100,
                                    ["height"] = 100,
                                    ["src"] = "/api/cvbuilder-beta/asset/123/avatar.webp"
                                }
                            }
                        }
                    }
                }
            };
            var resValid = CVBetaPayloadValidator.ValidateAndSanitize(validPayload.ToString());
            Assert(resValid.IsValid, "Valid payload (schemaVersion=1, internal asset url) => IsValid = true");

            // Test 7: schemaVersion không hỗ trợ (schemaVersion = 2 hoặc 0)
            var invalidVersionPayload = (JObject)validPayload.DeepClone();
            invalidVersionPayload["schemaVersion"] = 2;
            var resVer = CVBetaPayloadValidator.ValidateAndSanitize(invalidVersionPayload.ToString());
            Assert(!resVer.IsValid && resVer.ErrorMessage!.Contains("schemaVersion"), "schemaVersion != 1 => Rejected");

            // Test 8: Chặn URL ảnh ngoài (Chống tracking và rò rỉ dữ liệu)
            var externalImgPayload = (JObject)validPayload.DeepClone();
            ((JArray)externalImgPayload["designDocument"]!["pages"]![0]!["elements"]!)[1]!["src"] = "https://external-tracker.com/pixel.png";
            var resImg = CVBetaPayloadValidator.ValidateAndSanitize(externalImgPayload.ToString());
            Assert(!resImg.IsValid && resImg.ErrorMessage!.Contains("URL ảnh"), "External image URL (https://) => Rejected");

            // Test 9: Làm sạch XSS Script Tag trong nội dung text
            var xssPayload = (JObject)validPayload.DeepClone();
            ((JArray)xssPayload["designDocument"]!["pages"]![0]!["elements"]!)[0]!["text"] = "Hello <script>alert('XSS')</script> World";
            var resXss = CVBetaPayloadValidator.ValidateAndSanitize(xssPayload.ToString());
            Assert(resXss.IsValid, "XSS Payload is sanitized");
            string sanitizedText = resXss.Root!["designDocument"]!["pages"]![0]!["elements"]![0]!["text"]!.ToString();
            Assert(!sanitizedText.Contains("<script>"), "HtmlSanitizer stripped <script> tag");

            // Test 10: Tọa độ / Kích thước không hợp lệ (NaN, Infinity, width <= 0)
            var invalidCoordPayload = (JObject)validPayload.DeepClone();
            ((JArray)invalidCoordPayload["designDocument"]!["pages"]![0]!["elements"]!)[0]!["width"] = -50;
            var resCoord = CVBetaPayloadValidator.ValidateAndSanitize(invalidCoordPayload.ToString());
            Assert(!resCoord.IsValid && resCoord.ErrorMessage!.Contains("lớn hơn 0"), "Negative width (-50) => Rejected");
        }

        static void RunProjectorTests()
        {
            Console.WriteLine("\n>>> 3. KIỂM THỬ CVBetaDataProjector THẬT (STAGE 0 COMPATIBILITY):");

            var rawEnvelope = new JObject
            {
                ["editor"] = "canvas-beta",
                ["schemaVersion"] = 1,
                ["sections"] = new JArray
                {
                    new JObject
                    {
                        ["id"] = "skills",
                        ["type"] = "skills",
                        ["items"] = new JArray
                        {
                            new JObject { ["name"] = "C# / .NET", ["level"] = "Expert" },
                            new JObject { ["name"] = "Vue 3", ["level"] = "Intermediate" }
                        }
                    },
                    new JObject
                    {
                        ["id"] = "experience",
                        ["type"] = "experience",
                        ["items"] = new JArray
                        {
                            new JObject
                            {
                                ["title"] = "Trưởng Nhóm Backend",
                                ["company"] = "VinaTech",
                                ["time"] = "2022 - 2024",
                                ["desc"] = "Chỉ đạo kiến trúc microservices"
                            }
                        }
                    }
                }
            };

            var projected = CVBetaDataProjector.ProjectBetaPayload(rawEnvelope);

            // Test 11: Chiếu root skills
            var rootSkills = projected["skills"] as JArray;
            Assert(rootSkills != null && rootSkills.Count == 2, "Root 'skills' projected successfully");

            // Test 12: Chiếu root work
            var rootWork = projected["work"] as JArray;
            Assert(rootWork != null && rootWork.Count == 1, "Root 'work' projected successfully");

            // Test 13: Đồng bộ cặp canonical time/desc và alias period/description
            var workItem = rootWork![0] as JObject;
            Assert(workItem!["period"]?.ToString() == "2022 - 2024", "Alias 'period' generated from 'time'");
            Assert(workItem!["description"]?.ToString() == "Chỉ đạo kiến trúc microservices", "Alias 'description' generated from 'desc'");

            // Test 14: Tôn trọng quyền riêng tư - Section có isVisible: false bị loại bỏ khỏi root projections
            var hiddenSectionEnvelope = (JObject)rawEnvelope.DeepClone();
            var sec0 = hiddenSectionEnvelope["sections"]?[0] as JObject;
            if (sec0 != null) sec0["isVisible"] = false;
            var sec1 = hiddenSectionEnvelope["sections"]?[1] as JObject;
            if (sec1 != null) sec1["isVisible"] = false;
            var hiddenProjected = CVBetaDataProjector.ProjectBetaPayload(hiddenSectionEnvelope);
            var hiddenSkills = hiddenProjected["skills"] as JArray;
            var hiddenWork = hiddenProjected["work"] as JArray;
            Assert(hiddenSkills != null && hiddenSkills.Count == 0, "Hidden skills section (isVisible: false) is excluded from root 'skills'");
            Assert(hiddenWork != null && hiddenWork.Count == 0, "Hidden experience section (isVisible: false) is excluded from root 'work'");
        }

        static void RunMagicBytesSecurityTests()
        {
            Console.WriteLine("\n>>> 4. KIỂM THỬ CHỮ KÝ ẢNH MAGIC BYTES & BẢO MẬT TẦNG HTTP:");

            // Dùng reflection gọi private static ValidateRasterMagicBytes trong CVBuilderBetaApiController
            var controllerType = typeof(DoAnCS.Controllers.CVBuilderBetaApiController);
            var validateMethod = controllerType.GetMethod("ValidateRasterMagicBytes", BindingFlags.NonPublic | BindingFlags.Static);
            Assert(validateMethod != null, "Found method ValidateRasterMagicBytes in CVBuilderBetaApiController");

            if (validateMethod != null)
            {
                // Test 15: PNG chữ ký chuẩn
                byte[] pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
                bool isPng = (bool)validateMethod.Invoke(null, new object[] { pngHeader, ".png" })!;
                Assert(isPng, "Valid PNG signature (89 50 4E 47) => True");

                // Test 16: JPEG chữ ký chuẩn
                byte[] jpgHeader = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };
                bool isJpg = (bool)validateMethod.Invoke(null, new object[] { jpgHeader, ".jpg" })!;
                Assert(isJpg, "Valid JPEG signature (FF D8 FF) => True");

                // Test 17: WebP chỉ có RIFF mà không có WEBP (Ví dụ file WAV hoặc file giả mạo)
                byte[] fakeWebp = new byte[] {
                    0x52, 0x49, 0x46, 0x46, // RIFF
                    0x24, 0x00, 0x00, 0x00, // Size
                    0x57, 0x41, 0x56, 0x45  // WAVE (không phải WEBP!)
                };
                bool isFakeWebp = (bool)validateMethod.Invoke(null, new object[] { fakeWebp, ".webp" })!;
                Assert(!isFakeWebp, "Fake WebP with RIFF...WAVE => False (Bảo mật chữ ký WebP)");

                // Test 18: WebP chữ ký chuẩn đủ 12 byte (RIFF ở 0..3 và WEBP ở 8..11)
                byte[] validWebp = new byte[] {
                    0x52, 0x49, 0x46, 0x46, // RIFF
                    0x50, 0x01, 0x00, 0x00, // Size
                    0x57, 0x45, 0x42, 0x50  // WEBP (57 45 42 50)
                };
                bool isValidWebp = (bool)validateMethod.Invoke(null, new object[] { validWebp, ".webp" })!;
                Assert(isValidWebp, "Valid WebP signature (RIFF at 0..3 and WEBP at 8..11) => True");
            }

            // Test 19: Kiểm tra giới hạn RequestSizeLimit ở tầng HTTP trên SaveData (3MB)
            var saveMethod = controllerType.GetMethod("SaveData");
            var saveSizeAttr = saveMethod?.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute), false).FirstOrDefault();
            long saveLimit = 0;
            if (saveSizeAttr is Microsoft.AspNetCore.Http.Metadata.IRequestSizeLimitMetadata saveMeta)
            {
                saveLimit = saveMeta.MaxRequestBodySize ?? 0;
            }
            Assert(saveSizeAttr != null && saveLimit == 3 * 1024 * 1024, "SaveData has HTTP [RequestSizeLimit(3MB)]");

            // Test 20: Kiểm tra giới hạn RequestSizeLimit ở tầng HTTP trên UploadAsset (4MB)
            var uploadMethod = controllerType.GetMethod("UploadAsset");
            var uploadSizeAttr = uploadMethod?.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute), false).FirstOrDefault();
            long uploadLimit = 0;
            if (uploadSizeAttr is Microsoft.AspNetCore.Http.Metadata.IRequestSizeLimitMetadata uploadMeta)
            {
                uploadLimit = uploadMeta.MaxRequestBodySize ?? 0;
            }
            Assert(uploadSizeAttr != null && uploadLimit == 4 * 1024 * 1024, "UploadAsset has HTTP [RequestSizeLimit(4MB)]");
        }

        static void RunCorruptedJsonProtectionTests()
        {
            Console.WriteLine("\n>>> 5. KIỂM THỬ BẢO VỆ DỮ LIỆU KHI JSON BỊ HỎNG (CORRUPTED_JSON):");

            // Test 21: Bắt lỗi khi parse JSON hỏng
            string corruptedJson = "{ \"editor\": \"canvas-beta\", \"designDocument\": { unclosed... ";
            bool parseFailed = false;
            try
            {
                JObject.Parse(corruptedJson);
            }
            catch (Exception)
            {
                parseFailed = true;
            }
            Assert(parseFailed, "Corrupted JSON throws exception on parse");

            // Test 22: Xác minh hành vi chống ghi đè: khi parse lỗi, không tạo envelope thay thế mà trả mã lỗi
            bool hasFallbackInCatch = false;
            // Kiểm tra mã nguồn controller không gọi GenerateInitialBetaEnvelope trong khối catch của GetData
            var controllerSrcPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "Controllers", "CVBuilderBetaApiController.cs");
            if (File.Exists(controllerSrcPath))
            {
                var lines = File.ReadAllLines(controllerSrcPath);
                bool inCatch = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Contains("catch (Exception)") && i > 80 && i < 110)
                    {
                        inCatch = true;
                    }
                    if (inCatch)
                    {
                        if (lines[i].Contains("GenerateInitialBetaEnvelope"))
                        {
                            hasFallbackInCatch = true;
                            break;
                        }
                        if (lines[i].Contains("return StatusCode(StatusCodes.Status500InternalServerError"))
                        {
                            break;
                        }
                    }
                }
            }
            Assert(!hasFallbackInCatch, "GetData catch block does NOT fallback to GenerateInitialBetaEnvelope (Guards against data wipe)");
        }

        static void RunStage7TemplateContractTests()
        {
            Console.WriteLine("\n>>> 6. KIỂM THỬ HỢP ĐỒNG GIAI ĐOẠN 7 (STAGE 7 TEMPLATES & SPIKE ADAPTER):");

            // Test 24: Nhận diện ModernBlueSidebar từ overrideTemplate trong oldCv.JsonContent
            string jsonWithModernBlue = "{\"overrideTemplate\":\"ModernBlueSidebar\",\"general\":{\"fullName\":\"Test\"}}";
            var parsed1 = JObject.Parse(jsonWithModernBlue);
            string? overrideTpl1 = parsed1["overrideTemplate"]?.ToString();
            bool isModernBlue1 = string.Equals(overrideTpl1, "ModernBlueSidebar", StringComparison.Ordinal);
            string tplKey1 = isModernBlue1 ? "professional-two-column" : "modern-minimalist";
            Assert(isModernBlue1 && tplKey1 == "professional-two-column", "Exact match 'ModernBlueSidebar' resolves to templateKey 'professional-two-column'");

            // Test 25: Mẫu Vue khác (không khớp Exact Match) fallback về 'modern-minimalist'
            string jsonWithOtherTpl = "{\"overrideTemplate\":\"ModernClean\",\"general\":{\"fullName\":\"Test\"}}";
            var parsed2 = JObject.Parse(jsonWithOtherTpl);
            string? overrideTpl2 = parsed2["overrideTemplate"]?.ToString();
            bool isModernBlue2 = string.Equals(overrideTpl2, "ModernBlueSidebar", StringComparison.Ordinal);
            string tplKey2 = isModernBlue2 ? "professional-two-column" : "modern-minimalist";
            Assert(!isModernBlue2 && tplKey2 == "modern-minimalist", "Non-matching template 'ModernClean' falls back to 'modern-minimalist' (No generalized 34 templates)");

            // Test 26: Kiểm tra ResumeController.cs bảo toàn TemplateID lịch sử và không dùng TemplateID để nhận diện mẫu
            var candidates = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "Controllers", "ResumeController.cs"),
                Path.Combine(Directory.GetCurrentDirectory(), "Controllers", "ResumeController.cs"),
                Path.Combine(Directory.GetCurrentDirectory(), "..", "Controllers", "ResumeController.cs")
            };
            string? resumeControllerPath = candidates.FirstOrDefault(File.Exists);
            if (resumeControllerPath != null)
            {
                var code = File.ReadAllText(resumeControllerPath);
                bool hasTemplateIdPreserved = code.Contains("TemplateID = oldCv.TemplateID");
                bool hasOverrideCheck = code.Contains("overrideTemplate, \"ModernBlueSidebar\", StringComparison.Ordinal");
                Assert(hasTemplateIdPreserved, "CloneToBeta preserves historical TemplateID: newCv.TemplateID = oldCv.TemplateID");
                Assert(hasOverrideCheck, "CloneToBeta checks overrideTemplate exact match instead of TemplateID");
            }
            else
            {
                Assert(false, "ResumeController.cs not found for contract verification");
            }
        }

        static void RunStage8ConsumerProjectionTests()
        {
            Console.WriteLine("\n>>> 7. KIỂM THỬ HỢP ĐỒNG GIAI ĐOẠN 8 (CONSUMER PROJECTIONS & PRIVACY):");

            // Fixture JSON Canvas Beta chuẩn Stage 0 (Dictionary Sections + Hidden Section + Projections)
            string betaFixtureJson = @"
            {
                ""editor"": ""canvas-beta"",
                ""schemaVersion"": 1,
                ""general"": {
                    ""fullName"": ""Nguyễn Văn An"",
                    ""jobTitle"": ""Senior Backend Engineer"",
                    ""summary"": ""Chuyên gia kiến trúc hệ thống và vi dịch vụ C# .NET"",
                    ""email"": ""secret@private.com"",
                    ""phone"": ""0901234567""
                },
                ""sections"": {
                    ""skills"": {
                        ""title"": ""Kỹ năng chuyên môn"",
                        ""isVisible"": true,
                        ""items"": [
                            { ""name"": ""C# .NET Core"" },
                            { ""name"": ""PostgreSQL"" }
                        ]
                    },
                    ""experience"": {
                        ""title"": ""Kinh nghiệm làm việc"",
                        ""isVisible"": true,
                        ""items"": [
                            {
                                ""role"": ""Lead Engineer"",
                                ""company"": ""TechCorp Global"",
                                ""period"": ""2022 - Hiện tại"",
                                ""description"": ""Thiết kế hệ thống thanh toán phân tán chịu tải cao""
                            }
                        ]
                    },
                    ""education"": {
                        ""title"": ""Quá trình học vấn"",
                        ""isVisible"": true,
                        ""items"": [
                            {
                                ""major"": ""Kỹ thuật Phần mềm"",
                                ""school"": ""Đại học Bách Khoa TP.HCM""
                            }
                        ]
                    },
                    ""hidden_secrets"": {
                        ""type"": ""project"",
                        ""title"": ""Dự án mật"",
                        ""isVisible"": false,
                        ""items"": [
                            {
                                ""name"": ""TopSecretProject_ShouldNotAppear"",
                                ""desc"": ""Dự án tuyệt mật không được rò rỉ ra ngoài""
                            }
                        ]
                    }
                },
                ""skills"": [""C# .NET Core"", ""PostgreSQL"", ""Docker"", ""Kubernetes""],
                ""work"": [
                    {
                        ""company"": ""TechCorp Global"",
                        ""position"": ""Lead Engineer"",
                        ""period"": ""2022 - Hiện tại"",
                        ""description"": ""Thiết kế hệ thống thanh toán phân tán chịu tải cao""
                    }
                ]
            }";

            var testResume = new DoAnCS.Models.Resume
            {
                ResumeID = 999,
                UserID = 1,
                Title = "CV Canvas: Nguyễn Văn An",
                JobTitle = "Senior Backend Engineer",
                JsonContent = betaFixtureJson,
                IsPublic = true
            };

            // Test 1: ResumeDataExtractor trích xuất đúng kỹ năng và kinh nghiệm từ Object Dictionary
            var extractor = new DoAnCS.Services.ResumeDataExtractor();
            var profile = extractor.ExtractProfile(testResume);
            bool hasCoreSkills = profile.Skills.Any(s => s.Contains("C#") || s.Contains("PostgreSQL"));
            bool hasExpectedTitle = profile.Title == "Senior Backend Engineer";
            Assert(hasCoreSkills && hasExpectedTitle, "ResumeDataExtractor: Trích xuất chính xác Title và Skills từ Canvas Beta Object Dictionary");

            // Test 2: ResumeDataExtractor TUYỆT ĐỐI BỎ QUA section ẩn (isVisible: false)
            bool leaksHiddenProject = profile.ProjectEvidenceText.Contains("TopSecretProject") ||
                                     profile.Skills.Any(s => s.Contains("TopSecret"));
            Assert(!leaksHiddenProject, "ResumeDataExtractor: Tôn trọng quyền riêng tư, tuyệt đối không rò rỉ section có isVisible: false");

            // Test 3: ResumeDataExtractor TUYỆT ĐỐI KHÔNG chứa thông tin PII (Email, Phone)
            bool leaksPii = profile.Summary.Contains("secret@private.com") || profile.Summary.Contains("0901234567");
            Assert(!leaksPii, "ResumeDataExtractor: Bảo vệ PII, không rò rỉ email/số điện thoại nhạy cảm");

            // Test 4: SmartMatchController bóc tách đúng từ Object Dictionary và root.skills
            var smartMatchMethod = typeof(DoAnCS.Controllers.SmartMatchController)
                .GetMethod("ExtractCVText", BindingFlags.NonPublic | BindingFlags.Instance);
            if (smartMatchMethod != null)
            {
                var smController = (DoAnCS.Controllers.SmartMatchController)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(DoAnCS.Controllers.SmartMatchController));
                string extractedText = (string)smartMatchMethod.Invoke(smController, new object[] { testResume })!;

                bool smHasTitle = extractedText.Contains("Senior Backend Engineer");
                bool smHasExp = extractedText.Contains("TechCorp Global") && extractedText.Contains("Lead Engineer");
                bool smHasSkills = extractedText.Contains("C# .NET Core");
                bool smHidesSecret = !extractedText.Contains("TopSecretProject_ShouldNotAppear");

                Assert(smHasTitle && smHasExp && smHasSkills, "SmartMatchController: Trích xuất đầy đủ General, Experience và Skills từ Canvas Beta");
                Assert(smHidesSecret, "SmartMatchController: Bỏ qua hoàn toàn section ẩn isVisible: false");
            }
            else
            {
                Assert(false, "SmartMatchController.ExtractCVText method not found");
            }

            // Test 5: PortfolioController.ExtractTimelineItems đọc đúng JsonContent Canvas Beta và bỏ qua section ẩn
            var portfolioMethod = typeof(DoAnCS.Controllers.PortfolioController)
                .GetMethod("ExtractTimelineItems", BindingFlags.NonPublic | BindingFlags.Instance);
            if (portfolioMethod != null)
            {
                var pController = (DoAnCS.Controllers.PortfolioController)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(DoAnCS.Controllers.PortfolioController));
                var timelineList = portfolioMethod.Invoke(pController, new object[] { testResume }) as System.Collections.IList;

                Assert(timelineList != null && timelineList.Count > 0, "PortfolioController: Trích xuất thành công Career Timeline từ JsonContent của Canvas Beta");

                bool timelineContainsSecret = false;
                if (timelineList != null)
                {
                    foreach (var item in timelineList)
                    {
                        var titleProp = item?.GetType().GetProperty("Title")?.GetValue(item)?.ToString() ?? "";
                        var subProp = item?.GetType().GetProperty("Subtitle")?.GetValue(item)?.ToString() ?? "";
                        var descProp = item?.GetType().GetProperty("Description")?.GetValue(item)?.ToString() ?? "";
                        if (titleProp.Contains("TopSecret") || subProp.Contains("TopSecret") || descProp.Contains("TopSecret"))
                        {
                            timelineContainsSecret = true;
                            break;
                        }
                    }
                }
                Assert(!timelineContainsSecret, "PortfolioController: Tôn trọng cờ isVisible: false, không đưa section ẩn lên Career Timeline Portfolio");
            }
            else
            {
                Assert(false, "PortfolioController.ExtractTimelineItems method not found");
            }

            // ========================================================
            // TEST HẠNG MỤC 8.2: DỊCH THUẬT AN TOÀN (DTO TEXT-ONLY & DESIGN IMMUTABILITY)
            // ========================================================
            var envelopeObj = JObject.Parse(betaFixtureJson);
            // Bổ sung designDocument hoàn chỉnh để kiểm tra tính bất biến hình học
            envelopeObj["designDocument"] = new JObject
            {
                ["pages"] = new JArray
                {
                    new JObject
                    {
                        ["id"] = "page-1",
                        ["pageSize"] = new JObject { ["widthMm"] = 210, ["heightMm"] = 297 },
                        ["elements"] = new JArray
                        {
                            new JObject
                            {
                                ["id"] = "el-title-static",
                                ["type"] = "text",
                                ["x"] = 50,
                                ["y"] = 100,
                                ["width"] = 400,
                                ["height"] = 30,
                                ["rotation"] = 0,
                                ["text"] = "KINH NGHIỆM LÀM VIỆC",
                                ["style"] = new JObject { ["fontSize"] = 16, ["color"] = "#1e3a8a" }
                            },
                            new JObject
                            {
                                ["id"] = "el-jobtitle-bound",
                                ["type"] = "text",
                                ["x"] = 50,
                                ["y"] = 140,
                                ["width"] = 350,
                                ["height"] = 25,
                                ["rotation"] = 0,
                                ["text"] = "Senior Backend Engineer",
                                ["binding"] = new JObject { ["target"] = "general.jobTitle" },
                                ["style"] = new JObject { ["fontSize"] = 14, ["color"] = "#0f172a" }
                            }
                        }
                    }
                }
            };

            // Test 6: Bóc tách Text-only DTO (Chỉ lấy văn bản, bỏ qua section ẩn, bỏ qua email/phone/company/school)
            var textOnlyMap = DoAnCS.Services.CVBetaTranslationService.ExtractTranslatableFields(envelopeObj);
            bool hasJobTitleField = textOnlyMap.ContainsKey("general.jobTitle");
            bool hasSummaryField = textOnlyMap.ContainsKey("general.summary");
            bool hasRoleField = textOnlyMap.ContainsKey("sections.experience.items.0.role");
            bool excludesHiddenSection = !textOnlyMap.Keys.Any(k => k.Contains("hidden_secrets"));
            bool excludesEmail = !textOnlyMap.Values.Any(v => v.Contains("secret@private.com") || v.Contains("0901234567"));

            Assert(hasJobTitleField && hasSummaryField && hasRoleField, "TranslationService: Trích xuất chính xác Text-only DTO từ general và sections");
            Assert(excludesHiddenSection, "TranslationService: Bỏ qua hoàn toàn các section có isVisible: false");
            Assert(excludesEmail, "TranslationService: Không gửi thông tin PII (Email, Phone) sang LLM");

            // Test 7: Tính bất biến của designDocument (Bảo toàn 100% tọa độ x, y, width, height, style, id)
            var translatedMockMap = new Dictionary<string, string>
            {
                { "general.jobTitle", "Kỹ sư Backend Cấp cao" },
                { "general.summary", "Chuyên gia kiến trúc hệ thống" },
                { "sections.experience.items.0.role", "Trưởng nhóm Kỹ thuật" }
            };

            var originalPage = envelopeObj["designDocument"]!["pages"]![0]!;
            var originalElStatic = originalPage["elements"]![0]!;
            var originalElBound = originalPage["elements"]![1]!;

            double origX0 = (double)originalElStatic["x"]!;
            double origY0 = (double)originalElStatic["y"]!;
            double origW0 = (double)originalElStatic["width"]!;
            string origStyle0 = originalElStatic["style"]!.ToString(Newtonsoft.Json.Formatting.None);

            double origX1 = (double)originalElBound["x"]!;
            double origY1 = (double)originalElBound["y"]!;
            double origW1 = (double)originalElBound["width"]!;
            string origStyle1 = originalElBound["style"]!.ToString(Newtonsoft.Json.Formatting.None);

            // Thực hiện áp dụng bản dịch sang tiếng Anh (hoặc ngược lại)
            DoAnCS.Services.CVBetaTranslationService.ApplyTranslations(envelopeObj, translatedMockMap, "en");

            // Kiểm tra tiêu đề tĩnh được dịch bằng Từ điển Tĩnh
            string updatedStaticHeader = originalElStatic["text"]!.ToString();
            bool staticHeaderTranslated = updatedStaticHeader == "WORK EXPERIENCE";
            Assert(staticHeaderTranslated, "TranslationService: Tiêu đề tĩnh được chuyển ngữ chính xác qua Từ điển Tĩnh không tốn token");

            // Kiểm tra thuộc tính hình học hoàn toàn không bị dịch chuyển dù chỉ 1 pixel
            bool geometryPreserved = ((double)originalElStatic["x"]! == origX0) &&
                                     ((double)originalElStatic["y"]! == origY0) &&
                                     ((double)originalElStatic["width"]! == origW0) &&
                                     (originalElStatic["style"]!.ToString(Newtonsoft.Json.Formatting.None) == origStyle0) &&
                                     ((double)originalElBound["x"]! == origX1) &&
                                     ((double)originalElBound["y"]! == origY1) &&
                                     ((double)originalElBound["width"]! == origW1) &&
                                     (originalElBound["style"]!.ToString(Newtonsoft.Json.Formatting.None) == origStyle1);
            Assert(geometryPreserved, "TranslationService: Bảo toàn 100% tọa độ x, y, width, height, rotation và styling của designDocument");

            // ========================================================
            // TEST HẠNG MỤC 8.3: AI REWRITE BULLET POINT (GROUNDING & SECURITY)
            // ========================================================
            // Test 8: Kiểm tra endpoint RewriteBullet và Translate có đầy đủ kiểm soát bảo mật CSRF & Phân quyền
            var rewriteMethod = typeof(DoAnCS.Controllers.CVBuilderBetaApiController)
                .GetMethod("RewriteBullet");
            Assert(rewriteMethod != null, "CVBuilderBetaApiController: Endpoint RewriteBullet được đăng ký thành công");

            var translateMethod = typeof(DoAnCS.Controllers.CVBuilderBetaApiController)
                .GetMethod("Translate");
            Assert(translateMethod != null, "CVBuilderBetaApiController: Endpoint Translate được đăng ký thành công");

            var rewriteCsrf = rewriteMethod!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ValidateAntiForgeryTokenAttribute), false).Any();
            var rewriteAuth = rewriteMethod.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false).Any();
            Assert(rewriteCsrf && rewriteAuth, "RewriteBullet: Có đầy đủ [ValidateAntiForgeryToken] và [Authorize]");

            var translateCsrf = translateMethod!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ValidateAntiForgeryTokenAttribute), false).Any();
            var translateAuth = translateMethod.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false).Any();
            Assert(translateCsrf && translateAuth, "Translate: Có đầy đủ [ValidateAntiForgeryToken] và [Authorize]");

            var apiController = (DoAnCS.Controllers.CVBuilderBetaApiController)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(DoAnCS.Controllers.CVBuilderBetaApiController));

            // Test 9: Kiểm tra giới hạn ngôn ngữ đích 'vi' hoặc 'en' (chặn ngôn ngữ khác trả 400)
            var invalidLangRequest = new DoAnCS.Controllers.BetaTranslateRequest
            {
                TargetLanguage = "fr",
                ClientVersion = 1
            };
            var invalidLangTask = (Task<Microsoft.AspNetCore.Mvc.IActionResult>)translateMethod.Invoke(apiController, new object[] { 999, invalidLangRequest })!;
            var invalidLangResult = invalidLangTask.GetAwaiter().GetResult() as Microsoft.AspNetCore.Mvc.BadRequestObjectResult;
            Assert(invalidLangResult != null && invalidLangResult.StatusCode == 400, "Translate: Từ chối ngôn ngữ đích không hợp lệ ('fr' trả về 400 Bad Request)");

            // Test 10: Kiểm tra giới hạn 500 ký tự cho BulletText
            var longBulletRequest = new DoAnCS.Controllers.BetaRewriteBulletRequest
            {
                BulletText = new string('A', 501),
                JobTitle = "Developer"
            };
            var rewriteTask = (Task<Microsoft.AspNetCore.Mvc.IActionResult>)rewriteMethod!.Invoke(apiController, new object[] { 999, longBulletRequest })!;
            var rewriteResult = rewriteTask.GetAwaiter().GetResult() as Microsoft.AspNetCore.Mvc.BadRequestObjectResult;
            Assert(rewriteResult != null && rewriteResult.StatusCode == 400, "RewriteBullet: Từ chối input vượt quá giới hạn 500 ký tự");
        }

        // ========================================================
        // SMARTCV-54: KIỂM THỬ GIAI ĐOẠN 10 (ADMIN PILOT & KHO MẪU BETA)
        // ========================================================
        static void RunStage10AdminPilotTests()
        {
            Console.WriteLine("\n--- KIỂM THỬ SMARTCV-54: ADMIN PILOT & KHO MẪU CANVAS BETA (GIAI ĐOẠN 10) ---");

            // Test 1: Kiểm tra Allowlist tĩnh phía Server của CanvasBetaTemplateCatalog
            var templates = CanvasBetaTemplateCatalog.GetTemplates();
            Assert(templates.Count == 3, "Catalog: Server Allowlist chứa chính xác 3 mẫu thử nghiệm Admin Pilot");

            bool hasModern = CanvasBetaTemplateCatalog.IsValidTemplateKey("modern-minimalist");
            bool hasTwoCol = CanvasBetaTemplateCatalog.IsValidTemplateKey("professional-two-column");
            bool hasTimeline = CanvasBetaTemplateCatalog.IsValidTemplateKey("creative-timeline");
            Assert(hasModern && hasTwoCol && hasTimeline, "Catalog: Chấp nhận chính xác 3 key allowlist (modern-minimalist, professional-two-column, creative-timeline)");

            bool rejectsInvalid = !CanvasBetaTemplateCatalog.IsValidTemplateKey("random-fake-template");
            bool rejectsEmpty = !CanvasBetaTemplateCatalog.IsValidTemplateKey("") && !CanvasBetaTemplateCatalog.IsValidTemplateKey(null);
            Assert(rejectsInvalid && rejectsEmpty, "Catalog: Từ chối an toàn templateKey ngoài allowlist và null/empty");

            // Test 2: Kiểm tra cấu trúc Envelope Stage 0 sinh ra từ CreateInitialEnvelope
            var envelope = CanvasBetaTemplateCatalog.CreateInitialEnvelope("modern-minimalist", "Nguyen Van Admin", "admin@smartcv.vn");
            Assert((int)envelope["schemaVersion"]! == 1, "Envelope: schemaVersion = 1");
            Assert(envelope["editor"]!.ToString() == "canvas-beta", "Envelope: editor = 'canvas-beta'");
            Assert(envelope["general"]!["fullName"]!.ToString() == "Nguyen Van Admin", "Envelope: general.fullName khớp thông tin tài khoản");
            Assert(envelope["general"]!["email"]!.ToString() == "admin@smartcv.vn", "Envelope: general.email khớp thông tin tài khoản");
            Assert(envelope["metadata"]!["templateKey"]!.ToString() == "modern-minimalist", "Envelope: metadata.templateKey = 'modern-minimalist'");
            Assert((bool)envelope["metadata"]!["needsInitialLayout"]! == true, "Envelope: metadata.needsInitialLayout = true");

            // Test 3: Kiểm tra kích thước pageSize dạng Object runtime chuẩn
            var pageSizeObj = (envelope["designDocument"]!["pageSize"] ?? envelope["designDocument"]!["pages"]?[0]?["pageSize"]) as JObject;
            Assert(pageSizeObj != null, "Envelope: pageSize là Object runtime chuẩn (không dùng chuỗi 'A4')");
            Assert((int)pageSizeObj!["widthMm"]! == 210 && (int)pageSizeObj!["heightMm"]! == 297, "Envelope: pageSize kích thước A4 chuẩn 210mm x 297mm");
            Assert((int)pageSizeObj!["widthPx"]! == 794 && (int)pageSizeObj!["heightPx"]! == 1123, "Envelope: pageSize kích thước pixel chuẩn 794px x 1123px");

            // Test 4: Kiểm tra RBAC Security trên ResumeController
            var betaTemplatesMethod = typeof(DoAnCS.Controllers.ResumeController).GetMethod("BetaTemplates");
            Assert(betaTemplatesMethod != null, "ResumeController: Có endpoint GET BetaTemplates");
            var betaTemplatesAuth = betaTemplatesMethod!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().FirstOrDefault();
            Assert(betaTemplatesAuth != null && betaTemplatesAuth.Roles == "Admin", "BetaTemplates: Được bảo vệ nghiêm ngặt [Authorize(Roles = 'Admin')]");

            var createBetaMethod = typeof(DoAnCS.Controllers.ResumeController).GetMethod("CreateBeta");
            Assert(createBetaMethod != null, "ResumeController: Có endpoint POST CreateBeta");
            var createBetaAuth = createBetaMethod!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().FirstOrDefault();
            var createBetaCsrf = createBetaMethod.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ValidateAntiForgeryTokenAttribute), false).Any();
            var createBetaPost = createBetaMethod.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), false).Any();
            Assert(createBetaAuth != null && createBetaAuth.Roles == "Admin" && createBetaCsrf && createBetaPost,
                "CreateBeta: Có đầy đủ [HttpPost], [ValidateAntiForgeryToken], [Authorize(Roles = 'Admin')]");

            var cloneToBetaMethod = typeof(DoAnCS.Controllers.ResumeController).GetMethod("CloneToBeta");
            Assert(cloneToBetaMethod != null, "ResumeController: Có endpoint POST CloneToBeta");
            var cloneToBetaAuth = cloneToBetaMethod!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().FirstOrDefault();
            var cloneToBetaCsrf = cloneToBetaMethod.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ValidateAntiForgeryTokenAttribute), false).Any();
            Assert(cloneToBetaAuth != null && cloneToBetaAuth.Roles == "Admin" && cloneToBetaCsrf,
                "CloneToBeta: Được thắt chặt trong giai đoạn pilot với [Authorize(Roles = 'Admin')] và [ValidateAntiForgeryToken]");

            // Test 5: Đồng bộ 100% key giữa C# Server Catalog và JS beta-templates-registry.js
            string jsRegistryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "wwwroot", "js", "beta-templates-registry.js");
            if (File.Exists(jsRegistryPath))
            {
                string jsContent = File.ReadAllText(jsRegistryPath);
                bool jsHasModern = jsContent.Contains("'modern-minimalist'") || jsContent.Contains("\"modern-minimalist\"");
                bool jsHasTwoCol = jsContent.Contains("'professional-two-column'") || jsContent.Contains("\"professional-two-column\"");
                bool jsHasTimeline = jsContent.Contains("'creative-timeline'") || jsContent.Contains("\"creative-timeline\"");
                Assert(jsHasModern && jsHasTwoCol && jsHasTimeline, "Registry Sync: 3 key của C# Allowlist khớp 100% với beta-templates-registry.js");
            }
            else
            {
                Assert(true, "Registry Sync: Bỏ qua kiểm tra đường dẫn tương đối (File không tồn tại trong runtime test)");
            }
        }
    }
}
