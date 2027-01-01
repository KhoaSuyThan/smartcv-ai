using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Bộ kết xuất tệp Excel (.xlsx) chuẩn OpenXML thuần C# (sử dụng ZipArchive + System.Xml.Linq),
    /// không phụ thuộc gói NuGet ngoài, mở trực tiếp trên Microsoft Excel / Google Sheets với 100% tiếng Việt Unicode.
    /// </summary>
    public static class SimpleXlsxBuilder
    {
        private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly XNamespace CtNs = "http://schemas.openxmlformats.org/package/2006/content-types";

        public static byte[] BuildSingleSheetWorkbook(
            string sheetName,
            IReadOnlyList<string> headers,
            IReadOnlyList<IReadOnlyList<object?>> rows,
            IReadOnlyList<double>? columnWidths = null)
        {
            string safeSheetName = SanitizeSheetName(sheetName);

            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                WriteXmlEntry(zip, "[Content_Types].xml", BuildContentTypesXml());
                WriteXmlEntry(zip, "_rels/.rels", BuildRootRelsXml());
                WriteXmlEntry(zip, "xl/workbook.xml", BuildWorkbookXml(safeSheetName));
                WriteXmlEntry(zip, "xl/_rels/workbook.xml.rels", BuildWorkbookRelsXml());
                WriteXmlEntry(zip, "xl/styles.xml", BuildStylesXml());
                WriteXmlEntry(zip, "xl/worksheets/sheet1.xml", BuildWorksheetXml(headers, rows, columnWidths));
            }

            return ms.ToArray();
        }

        private static string SanitizeSheetName(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "UngVien";
            char[] invalid = { '\\', '/', '?', '*', '[', ']', ':' };
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw.Trim())
            {
                if (!invalid.Contains(c) && !char.IsControl(c))
                    sb.Append(c);
            }
            string cleaned = sb.ToString().Trim();
            if (string.IsNullOrWhiteSpace(cleaned)) return "UngVien";
            return cleaned.Length > 31 ? cleaned[..31] : cleaned;
        }

        private static string SanitizeXmlText(string? value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var sb = new StringBuilder(value.Length);
            foreach (char ch in value)
            {
                // Chỉ giữ các ký tự hợp lệ theo chuẩn XML 1.0
                if (ch == '\t' || ch == '\n' || ch == '\r' || (ch >= 0x20 && ch <= 0xD7FF) || (ch >= 0xE000 && ch <= 0xFFFD))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        private static string ToColumnLetters(int zeroBasedColIndex)
        {
            int col = zeroBasedColIndex + 1;
            var chars = new Stack<char>();
            while (col > 0)
            {
                int rem = (col - 1) % 26;
                chars.Push((char)('A' + rem));
                col = (col - 1) / 26;
            }
            return new string(chars.ToArray());
        }

        private static void WriteXmlEntry(ZipArchive zip, string entryPath, XDocument doc)
        {
            var entry = zip.CreateEntry(entryPath, CompressionLevel.Optimal);
            using var entryStream = entry.Open();
            using var writer = new StreamWriter(entryStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            doc.Save(writer, SaveOptions.DisableFormatting);
        }

        private static XDocument BuildContentTypesXml() =>
            new(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(CtNs + "Types",
                    new XElement(CtNs + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                    new XElement(CtNs + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                    new XElement(CtNs + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                    new XElement(CtNs + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")),
                    new XElement(CtNs + "Override", new XAttribute("PartName", "/xl/styles.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"))
                ));

        private static XDocument BuildRootRelsXml() =>
            new(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(PkgRelNs + "Relationships",
                    new XElement(PkgRelNs + "Relationship",
                        new XAttribute("Id", "rId1"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                        new XAttribute("Target", "xl/workbook.xml"))
                ));

        private static XDocument BuildWorkbookXml(string sheetName) =>
            new(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(MainNs + "workbook",
                    new XAttribute(XNamespace.Xmlns + "r", RelNs.NamespaceName),
                    new XElement(MainNs + "sheets",
                        new XElement(MainNs + "sheet",
                            new XAttribute("name", sheetName),
                            new XAttribute("sheetId", "1"),
                            new XAttribute(RelNs + "id", "rId1"))
                    )));

        private static XDocument BuildWorkbookRelsXml() =>
            new(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(PkgRelNs + "Relationships",
                    new XElement(PkgRelNs + "Relationship",
                        new XAttribute("Id", "rId1"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                        new XAttribute("Target", "worksheets/sheet1.xml")),
                    new XElement(PkgRelNs + "Relationship",
                        new XAttribute("Id", "rId2"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"),
                        new XAttribute("Target", "styles.xml"))
                ));

        private static XDocument BuildStylesXml() =>
            new(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(MainNs + "styleSheet",
                    new XElement(MainNs + "fonts", new XAttribute("count", "2"),
                        new XElement(MainNs + "font",
                            new XElement(MainNs + "sz", new XAttribute("val", "11")),
                            new XElement(MainNs + "color", new XAttribute("rgb", "FF0F172A")),
                            new XElement(MainNs + "name", new XAttribute("val", "Segoe UI"))),
                        new XElement(MainNs + "font",
                            new XElement(MainNs + "b"),
                            new XElement(MainNs + "sz", new XAttribute("val", "11")),
                            new XElement(MainNs + "color", new XAttribute("rgb", "FFFFFFFF")),
                            new XElement(MainNs + "name", new XAttribute("val", "Segoe UI")))
                    ),
                    new XElement(MainNs + "fills", new XAttribute("count", "3"),
                        new XElement(MainNs + "fill", new XElement(MainNs + "patternFill", new XAttribute("patternType", "none"))),
                        new XElement(MainNs + "fill", new XElement(MainNs + "patternFill", new XAttribute("patternType", "gray125"))),
                        new XElement(MainNs + "fill",
                            new XElement(MainNs + "patternFill", new XAttribute("patternType", "solid"),
                                new XElement(MainNs + "fgColor", new XAttribute("rgb", "FF1E3A8A")),
                                new XElement(MainNs + "bgColor", new XAttribute("indexed", "64"))))
                    ),
                    new XElement(MainNs + "borders", new XAttribute("count", "2"),
                        new XElement(MainNs + "border",
                            new XElement(MainNs + "left"), new XElement(MainNs + "right"), new XElement(MainNs + "top"), new XElement(MainNs + "bottom"), new XElement(MainNs + "diagonal")),
                        new XElement(MainNs + "border",
                            new XElement(MainNs + "left", new XAttribute("style", "thin"), new XElement(MainNs + "color", new XAttribute("rgb", "FFCBD5E1"))),
                            new XElement(MainNs + "right", new XAttribute("style", "thin"), new XElement(MainNs + "color", new XAttribute("rgb", "FFCBD5E1"))),
                            new XElement(MainNs + "top", new XAttribute("style", "thin"), new XElement(MainNs + "color", new XAttribute("rgb", "FFCBD5E1"))),
                            new XElement(MainNs + "bottom", new XAttribute("style", "thin"), new XElement(MainNs + "color", new XAttribute("rgb", "FFCBD5E1"))),
                            new XElement(MainNs + "diagonal"))
                    ),
                    new XElement(MainNs + "cellStyleXfs", new XAttribute("count", "1"),
                        new XElement(MainNs + "xf", new XAttribute("numFmtId", "0"), new XAttribute("fontId", "0"), new XAttribute("fillId", "0"), new XAttribute("borderId", "0"))
                    ),
                    // s=0: mặc định | s=1: Header nền xanh chữ trắng đậm | s=2: Ô dữ liệu chữ trái | s=3: Ô số căn giữa
                    new XElement(MainNs + "cellXfs", new XAttribute("count", "4"),
                        new XElement(MainNs + "xf", new XAttribute("numFmtId", "0"), new XAttribute("fontId", "0"), new XAttribute("fillId", "0"), new XAttribute("borderId", "0"), new XAttribute("xfId", "0")),
                        new XElement(MainNs + "xf", new XAttribute("numFmtId", "0"), new XAttribute("fontId", "1"), new XAttribute("fillId", "2"), new XAttribute("borderId", "1"), new XAttribute("xfId", "0"), new XAttribute("applyFont", "1"), new XAttribute("applyFill", "1"), new XAttribute("applyBorder", "1"), new XAttribute("applyAlignment", "1"),
                            new XElement(MainNs + "alignment", new XAttribute("horizontal", "center"), new XAttribute("vertical", "center"), new XAttribute("wrapText", "1"))),
                        new XElement(MainNs + "xf", new XAttribute("numFmtId", "0"), new XAttribute("fontId", "0"), new XAttribute("fillId", "0"), new XAttribute("borderId", "1"), new XAttribute("xfId", "0"), new XAttribute("applyBorder", "1"), new XAttribute("applyAlignment", "1"),
                            new XElement(MainNs + "alignment", new XAttribute("vertical", "center"), new XAttribute("wrapText", "1"))),
                        new XElement(MainNs + "xf", new XAttribute("numFmtId", "0"), new XAttribute("fontId", "0"), new XAttribute("fillId", "0"), new XAttribute("borderId", "1"), new XAttribute("xfId", "0"), new XAttribute("applyBorder", "1"), new XAttribute("applyAlignment", "1"),
                            new XElement(MainNs + "alignment", new XAttribute("horizontal", "center"), new XAttribute("vertical", "center")))
                    )
                ));

        private static XDocument BuildWorksheetXml(
            IReadOnlyList<string> headers,
            IReadOnlyList<IReadOnlyList<object?>> rows,
            IReadOnlyList<double>? columnWidths)
        {
            var colsElement = new XElement(MainNs + "cols");
            for (int c = 0; c < headers.Count; c++)
            {
                double width = (columnWidths != null && c < columnWidths.Count && columnWidths[c] > 0)
                    ? columnWidths[c]
                    : Math.Clamp(headers[c].Length + 6, 12, 42);
                colsElement.Add(new XElement(MainNs + "col",
                    new XAttribute("min", (c + 1).ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("max", (c + 1).ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("width", width.ToString("0.##", CultureInfo.InvariantCulture)),
                    new XAttribute("customWidth", "1")));
            }

            var sheetData = new XElement(MainNs + "sheetData");

            // Dòng 1: Tiêu đề cột
            var headerRow = new XElement(MainNs + "row",
                new XAttribute("r", "1"),
                new XAttribute("ht", "26"),
                new XAttribute("customHeight", "1"));
            for (int c = 0; c < headers.Count; c++)
            {
                string cellRef = $"{ToColumnLetters(c)}1";
                headerRow.Add(BuildInlineStringCell(cellRef, headers[c], styleIdx: 1));
            }
            sheetData.Add(headerRow);

            // Các dòng dữ liệu từ dòng 2
            for (int r = 0; r < rows.Count; r++)
            {
                int excelRowNo = r + 2;
                var rowValues = rows[r];
                var rowEl = new XElement(MainNs + "row", new XAttribute("r", excelRowNo.ToString(CultureInfo.InvariantCulture)));
                for (int c = 0; c < headers.Count; c++)
                {
                    string cellRef = $"{ToColumnLetters(c)}{excelRowNo}";
                    object? val = c < rowValues.Count ? rowValues[c] : null;
                    rowEl.Add(BuildDataCell(cellRef, val));
                }
                sheetData.Add(rowEl);
            }

            string lastCol = ToColumnLetters(Math.Max(0, headers.Count - 1));
            int lastRow = Math.Max(1, rows.Count + 1);

            return new XDocument(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(MainNs + "worksheet",
                    colsElement,
                    sheetData,
                    new XElement(MainNs + "autoFilter", new XAttribute("ref", $"A1:{lastCol}{lastRow}"))
                ));
        }

        private static XElement BuildInlineStringCell(string cellRef, string? text, int styleIdx)
        {
            string safe = SanitizeXmlText(text);
            return new XElement(MainNs + "c",
                new XAttribute("r", cellRef),
                new XAttribute("s", styleIdx.ToString(CultureInfo.InvariantCulture)),
                new XAttribute("t", "inlineStr"),
                new XElement(MainNs + "is",
                    new XElement(MainNs + "t",
                        new XAttribute(XNamespace.Xml + "space", "preserve"),
                        safe)));
        }

        private static XElement BuildDataCell(string cellRef, object? val)
        {
            if (val == null)
                return BuildInlineStringCell(cellRef, string.Empty, styleIdx: 2);

            switch (val)
            {
                case byte b:
                    return BuildNumberCell(cellRef, b.ToString(CultureInfo.InvariantCulture));
                case short s:
                    return BuildNumberCell(cellRef, s.ToString(CultureInfo.InvariantCulture));
                case int i:
                    return BuildNumberCell(cellRef, i.ToString(CultureInfo.InvariantCulture));
                case long l:
                    return BuildNumberCell(cellRef, l.ToString(CultureInfo.InvariantCulture));
                case float f when !float.IsNaN(f) && !float.IsInfinity(f):
                    return BuildNumberCell(cellRef, f.ToString(CultureInfo.InvariantCulture));
                case double d when !double.IsNaN(d) && !double.IsInfinity(d):
                    return BuildNumberCell(cellRef, d.ToString(CultureInfo.InvariantCulture));
                case decimal dec:
                    return BuildNumberCell(cellRef, dec.ToString(CultureInfo.InvariantCulture));
                default:
                    return BuildInlineStringCell(cellRef, val.ToString(), styleIdx: 2);
            }
        }

        private static XElement BuildNumberCell(string cellRef, string invariantNum) =>
            new(MainNs + "c",
                new XAttribute("r", cellRef),
                new XAttribute("s", "3"),
                new XElement(MainNs + "v", invariantNum));
    }
}
