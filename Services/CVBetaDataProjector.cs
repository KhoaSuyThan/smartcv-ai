using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Bộ chuyển đổi và sinh phép chiếu (Projections & Compatibility Aliases)
    /// Đảm bảo tương thích ngược 100% với ResumeDataExtractor, SmartMatch, Interview, Home và Portfolio
    /// theo đặc tả Stage 0 (STAGE_0_INTEGRATION_CONTRACT.md)
    /// </summary>
    public static class CVBetaDataProjector
    {
        public static JObject ProjectBetaPayload(JObject root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));

            // 1. Cố định discriminator & version
            root["schemaVersion"] = 1;
            root["editor"] = "canvas-beta";

            var sections = root["sections"] as JArray;
            var skillsList = new JArray();
            var workList = new JArray();

            if (sections != null)
            {
                foreach (var secToken in sections)
                {
                    if (secToken is not JObject sec) continue;

                    string secId = sec["id"]?.ToString()?.ToLowerInvariant() ?? "";
                    string secType = sec["type"]?.ToString()?.ToLowerInvariant() ?? secId;
                    var items = sec["items"] as JArray;

                    // Chuẩn hóa cờ isVisible
                    if (sec["isVisible"] == null)
                    {
                        sec["isVisible"] = true;
                    }

                    // Tôn trọng quyền riêng tư: Nếu người dùng ẩn section (isVisible: false),
                    // BẮT BUỘC bỏ qua, không trích xuất dữ liệu vào root skills và work chiếu ra ngoài
                    bool isVisible = (bool?)sec["isVisible"] ?? true;
                    if (!isVisible) continue;

                    if (items == null) continue;

                    // A. Xử lý nhóm kỹ năng (Skills)
                    if (secId.Contains("skill") || secType.Contains("skill"))
                    {
                        foreach (var itToken in items)
                        {
                            if (itToken is not JObject it) continue;
                            string name = it["name"]?.ToString() ?? it["title"]?.ToString() ?? "";
                            if (string.IsNullOrWhiteSpace(name)) continue;

                            string level = it["level"]?.ToString() ?? "Thành thạo";
                            skillsList.Add(new JObject
                            {
                                ["name"] = name,
                                ["level"] = level
                            });
                        }
                    }

                    // B. Xử lý nhóm kinh nghiệm (Experience / Work)
                    if (secId.Contains("exp") || secType.Contains("exp") || secId.Contains("work") || secType.Contains("work"))
                    {
                        foreach (var itToken in items)
                        {
                            if (itToken is not JObject it) continue;

                            string role = it["role"]?.ToString() ?? it["position"]?.ToString() ?? it["title"]?.ToString() ?? "";
                            string company = it["company"]?.ToString() ?? it["subtitle"]?.ToString() ?? it["name"]?.ToString() ?? "";
                            string time = it["time"]?.ToString() ?? it["period"]?.ToString() ?? it["date"]?.ToString() ?? "";
                            string desc = it["desc"]?.ToString() ?? it["description"]?.ToString() ?? "";

                            // Chuẩn hóa và gán đầy đủ cả canonical lẫn alias tương thích
                            it["role"] = role;
                            it["position"] = role;
                            it["company"] = company;
                            it["time"] = time;
                            it["period"] = time;
                            it["desc"] = desc;
                            it["description"] = desc;

                            if (!string.IsNullOrWhiteSpace(role) || !string.IsNullOrWhiteSpace(desc))
                            {
                                workList.Add(new JObject
                                {
                                    ["position"] = role,
                                    ["company"] = company,
                                    ["time"] = time,
                                    ["period"] = time,
                                    ["desc"] = desc,
                                    ["description"] = desc,
                                    ["summary"] = desc
                                });
                            }
                        }
                    }

                    // C. Xử lý nhóm học vấn (Education)
                    if (secId.Contains("edu") || secType.Contains("edu"))
                    {
                        foreach (var itToken in items)
                        {
                            if (itToken is not JObject it) continue;

                            string school = it["school"]?.ToString() ?? it["company"]?.ToString() ?? it["subtitle"]?.ToString() ?? "";
                            string major = it["major"]?.ToString() ?? it["role"]?.ToString() ?? it["title"]?.ToString() ?? "";
                            string time = it["time"]?.ToString() ?? it["period"]?.ToString() ?? it["date"]?.ToString() ?? "";
                            string desc = it["desc"]?.ToString() ?? it["description"]?.ToString() ?? "";

                            it["school"] = school;
                            it["major"] = major;
                            it["time"] = time;
                            it["period"] = time;
                            it["desc"] = desc;
                            it["description"] = desc;
                        }
                    }
                }
            }

            // Gán root projections cho InterviewController và SmartMatchController
            root["skills"] = skillsList;
            root["work"] = workList;

            // Đảm bảo metadata có thông tin cập nhật
            if (root["metadata"] is not JObject meta)
            {
                meta = new JObject();
                root["metadata"] = meta;
            }
            meta["updatedAt"] = DateTime.UtcNow.ToString("o");
            if (meta["templateKey"] == null)
            {
                meta["templateKey"] = "canvas-modern-clean";
            }

            return root;
        }
    }
}
