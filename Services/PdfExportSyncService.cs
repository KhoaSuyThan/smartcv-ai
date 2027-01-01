using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace DoAnCS.Services
{
    /// <summary>
    /// Dữ liệu đầu vào để dựng HTML thư xin việc (Cover Letter) chuẩn khổ A4 hỗ trợ 5 ngôn ngữ VI/EN/JP/KR/CN.
    /// </summary>
    public sealed class CoverLetterPdfModel
    {
        public string Content { get; set; } = string.Empty;
        public string Language { get; set; } = "vi";
        public string? CandidateName { get; set; }
        public string? CandidateTitle { get; set; }
        public string? CandidateEmail { get; set; }
        public string? CandidatePhone { get; set; }
        public string? CandidateAddress { get; set; }
        public string? JobTitle { get; set; }
        public string? CompanyName { get; set; }
        public DateTime? ExportDate { get; set; }
    }

    public interface IPdfExportSyncService
    {
        Task<byte[]> RenderHtmlToPdfBytesAsync(string html, CancellationToken ct = default);
    }

    /// <summary>
    /// Dịch vụ xuất PDF Vector khổ A4 trực tiếp từ HTML bằng Playwright Chromium (có hỗ trợ font tiếng Việt &amp; CJK).
    /// </summary>
    public class PdfExportSyncService : IPdfExportSyncService
    {
        // Giới hạn tối đa 2 tiến trình Chromium song song để tránh chiếm dụng RAM/CPU quá mức
        private static readonly SemaphoreSlim PlaywrightGate = new(2, 2);

        public async Task<byte[]> RenderHtmlToPdfBytesAsync(string html, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(html))
                throw new ArgumentException("Nội dung HTML xuất PDF không được để trống.", nameof(html));

            await PlaywrightGate.WaitAsync(ct);
            try
            {
                using var playwright = await Playwright.CreateAsync();
                await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
                {
                    Headless = true,
                    Args = new[] { "--no-sandbox", "--disable-setuid-sandbox", "--disable-dev-shm-usage" }
                });

                await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
                {
                    ViewportSize = new ViewportSize { Width = 794, Height = 1123 },
                    IgnoreHTTPSErrors = true
                });

                var page = await context.NewPageAsync();

                // Dùng WaitUntilState.Load để không bị treo khi môi trường offline hoặc Google Fonts chậm
                await page.SetContentAsync(html, new PageSetContentOptions
                {
                    WaitUntil = WaitUntilState.Load,
                    Timeout = 15000
                });

                // Chờ font sẵn sàng với giới hạn thời gian tối đa 3.5 giây
                try
                {
                    await page.EvaluateAsync(
                        "() => Promise.race([document.fonts ? document.fonts.ready : Promise.resolve(), new Promise(r => setTimeout(r, 3500))])");
                }
                catch
                {
                    // Bỏ qua nếu môi trường không có mạng để tải webfont; trình duyệt dùng font hệ thống fallback
                }

                byte[] pdfBytes = await page.PdfAsync(new PagePdfOptions
                {
                    Format = "A4",
                    PrintBackground = true,
                    PreferCSSPageSize = true,
                    Margin = new Margin { Top = "0", Right = "0", Bottom = "0", Left = "0" }
                });

                if (!HasPdfSignature(pdfBytes))
                    throw new InvalidOperationException("Dữ liệu PDF xuất ra không chứa chữ ký %PDF- hợp lệ.");

                return pdfBytes;
            }
            finally
            {
                PlaywrightGate.Release();
            }
        }

        public static bool HasPdfSignature(byte[]? pdfBytes)
        {
            return pdfBytes != null
                && pdfBytes.Length >= 5
                && pdfBytes[0] == 0x25
                && pdfBytes[1] == 0x50
                && pdfBytes[2] == 0x44
                && pdfBytes[3] == 0x46
                && pdfBytes[4] == 0x2D;
        }

        /// <summary>
        /// Chuẩn hóa mã ngôn ngữ về 1 trong 5 giá trị: vi, en, ja, ko, zh.
        /// </summary>
        public static string NormalizeLanguage(string? rawLanguage)
        {
            string code = (rawLanguage ?? "vi").Trim().ToLowerInvariant();
            return code switch
            {
                "en" or "english" => "en",
                "ja" or "jp" or "japanese" => "ja",
                "ko" or "kr" or "korean" => "ko",
                "zh" or "cn" or "zh-cn" or "chinese" => "zh",
                _ => "vi"
            };
        }

        /// <summary>
        /// Dựng HTML thư xin việc khổ A4 trang nhã, chống XSS bằng HtmlEncode và ưu tiên đúng bộ font CJK theo ngôn ngữ.
        /// </summary>
        public static string BuildCoverLetterA4Html(CoverLetterPdfModel model)
        {
            string lang = NormalizeLanguage(model.Language);
            string htmlLang = lang == "zh" ? "zh-CN" : lang;
            DateTime exportDate = model.ExportDate ?? DateTime.Now;

            string fontFamilyStack = lang switch
            {
                "ja" => "'Noto Sans JP', 'Yu Gothic UI', 'Meiryo', 'Hiragino Sans', 'Noto Sans CJK JP', 'Inter', sans-serif",
                "ko" => "'Noto Sans KR', 'Malgun Gothic', 'Apple SD Gothic Neo', 'Noto Sans CJK KR', 'Inter', sans-serif",
                "zh" => "'Noto Sans SC', 'Microsoft YaHei', 'PingFang SC', 'SimHei', 'Noto Sans CJK SC', 'Inter', sans-serif",
                _ => "'Be Vietnam Pro', 'Inter', 'Noto Sans', 'Segoe UI', 'DejaVu Sans', Arial, sans-serif"
            };

            string formattedDate = lang switch
            {
                "en" => exportDate.ToString("MMMM dd, yyyy", System.Globalization.CultureInfo.InvariantCulture),
                "ja" => exportDate.ToString("yyyy年MM月dd日"),
                "ko" => exportDate.ToString("yyyy년 MM월 dd일"),
                "zh" => exportDate.ToString("yyyy年MM月dd日"),
                _ => $"Ngày {exportDate:dd} tháng {exportDate:MM} năm {exportDate:yyyy}"
            };

            string docLabel = lang switch
            {
                "en" => "COVER LETTER",
                "ja" => "志望動機・送付状",
                "ko" => "자기소개서",
                "zh" => "求职信",
                _ => "THƯ XIN VIỆC"
            };

            string applyPrefix = lang switch
            {
                "en" => "Application for",
                "ja" => "応募職種：",
                "ko" => "지원 직무:",
                "zh" => "应聘职位：",
                _ => "Ứng tuyển vị trí:"
            };

            string safeName = WebUtility.HtmlEncode((model.CandidateName ?? string.Empty).Trim());
            string safeTitle = WebUtility.HtmlEncode((model.CandidateTitle ?? string.Empty).Trim());
            string safeJobTitle = WebUtility.HtmlEncode((model.JobTitle ?? string.Empty).Trim());
            string safeCompany = WebUtility.HtmlEncode((model.CompanyName ?? string.Empty).Trim());
            string safeDate = WebUtility.HtmlEncode(formattedDate);
            string safeDocLabel = WebUtility.HtmlEncode(docLabel);
            string safeApplyPrefix = WebUtility.HtmlEncode(applyPrefix);

            var contactParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(model.CandidateEmail))
                contactParts.Add(WebUtility.HtmlEncode(model.CandidateEmail.Trim()));
            if (!string.IsNullOrWhiteSpace(model.CandidatePhone))
                contactParts.Add(WebUtility.HtmlEncode(model.CandidatePhone.Trim()));
            if (!string.IsNullOrWhiteSpace(model.CandidateAddress))
                contactParts.Add(WebUtility.HtmlEncode(model.CandidateAddress.Trim()));

            string contactHtml = contactParts.Count > 0
                ? $"<div class=\"cl-contact\">{string.Join(" &nbsp;•&nbsp; ", contactParts)}</div>"
                : string.Empty;

            var targetParts = new List<string>();
            if (!string.IsNullOrEmpty(safeJobTitle)) targetParts.Add(safeJobTitle);
            if (!string.IsNullOrEmpty(safeCompany)) targetParts.Add(safeCompany);
            string targetHtml = targetParts.Count > 0
                ? $"<div class=\"cl-target\"><span class=\"cl-target-label\">{safeApplyPrefix}</span> {string.Join(" — ", targetParts)}</div>"
                : string.Empty;

            string displayHeading = !string.IsNullOrEmpty(safeName) ? safeName : safeDocLabel;
            string subtitleHtml = !string.IsNullOrEmpty(safeTitle)
                ? $"<div class=\"cl-role\">{safeTitle}</div>"
                : string.Empty;

            // Tách nội dung theo đoạn (\n\n) và xuống dòng trong đoạn (\n) kèm mã hóa HTML chống XSS
            string normalizedContent = (model.Content ?? string.Empty)
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Trim();

            string[] paragraphs = Regex.Split(normalizedContent, @"\n{2,}");
            var bodySb = new StringBuilder();
            foreach (string rawPara in paragraphs)
            {
                string trimmedPara = rawPara.Trim();
                if (string.IsNullOrEmpty(trimmedPara)) continue;
                string encodedPara = WebUtility.HtmlEncode(trimmedPara).Replace("\n", "<br/>");
                bodySb.Append("<p>").Append(encodedPara).Append("</p>\n");
            }

            string pageTitle = !string.IsNullOrEmpty(safeName) ? $"{safeDocLabel} - {safeName}" : safeDocLabel;

            return $@"<!DOCTYPE html>
<html lang=""{htmlLang}"">
<head>
    <meta charset=""utf-8"" />
    <title>{pageTitle}</title>
    <link rel=""preconnect"" href=""https://fonts.googleapis.com"" />
    <link rel=""preconnect"" href=""https://fonts.gstatic.com"" crossorigin />
    <link href=""https://fonts.googleapis.com/css2?family=Be+Vietnam+Pro:wght@400;500;600;700&family=Inter:wght@400;500;600;700&family=Noto+Sans+JP:wght@400;500;700&family=Noto+Sans+KR:wght@400;500;700&family=Noto+Sans+SC:wght@400;500;700&family=Noto+Sans:wght@400;500;700&display=swap"" rel=""stylesheet"" />
    <style>
        @page {{
            size: A4 portrait;
            margin: 18mm 18mm 18mm 18mm;
        }}
        * {{
            box-sizing: border-box;
            -webkit-print-color-adjust: exact !important;
            print-color-adjust: exact !important;
        }}
        html, body {{
            margin: 0;
            padding: 0;
            background: #ffffff;
            color: #1e293b;
            font-family: {fontFamilyStack};
            font-size: 11pt;
            line-height: 1.72;
            word-break: break-word;
            overflow-wrap: anywhere;
        }}
        .cl-sheet {{
            width: 100%;
            background: #ffffff;
        }}
        .cl-header {{
            display: flex;
            justify-content: space-between;
            align-items: flex-start;
            gap: 16px;
            padding-bottom: 14px;
            margin-bottom: 22px;
            border-bottom: 1.5px solid #e2e8f0;
        }}
        .cl-header-left {{
            flex: 1 1 auto;
            min-width: 0;
        }}
        .cl-kicker {{
            font-size: 8.5pt;
            font-weight: 700;
            letter-spacing: 0.08em;
            color: #2563eb;
            margin-bottom: 4px;
        }}
        .cl-name {{
            font-size: 17pt;
            font-weight: 700;
            color: #0f172a;
            line-height: 1.25;
            margin: 0;
        }}
        .cl-role {{
            font-size: 10.5pt;
            font-weight: 500;
            color: #475569;
            margin-top: 3px;
        }}
        .cl-contact {{
            font-size: 9pt;
            color: #64748b;
            margin-top: 6px;
            line-height: 1.45;
        }}
        .cl-header-right {{
            flex: 0 0 auto;
            text-align: right;
            font-size: 9.5pt;
            color: #64748b;
            padding-top: 4px;
            white-space: nowrap;
        }}
        .cl-target {{
            margin-bottom: 18px;
            padding: 8px 12px;
            background: #f8fafc;
            border-left: 3px solid #2563eb;
            border-radius: 0 6px 6px 0;
            font-size: 10pt;
            color: #0f172a;
        }}
        .cl-target-label {{
            font-weight: 600;
            color: #475569;
        }}
        .cl-body p {{
            margin: 0 0 12px 0;
            text-align: left;
            color: #1e293b;
        }}
        .cl-body p:last-child {{
            margin-bottom: 0;
        }}
    </style>
</head>
<body>
    <article class=""cl-sheet"">
        <header class=""cl-header"">
            <div class=""cl-header-left"">
                <div class=""cl-kicker"">{safeDocLabel}</div>
                <h1 class=""cl-name"">{displayHeading}</h1>
                {subtitleHtml}
                {contactHtml}
            </div>
            <div class=""cl-header-right"">{safeDate}</div>
        </header>
        {targetHtml}
        <section class=""cl-body"">
            {bodySb}
        </section>
    </article>
</body>
</html>";
        }
    }
}
