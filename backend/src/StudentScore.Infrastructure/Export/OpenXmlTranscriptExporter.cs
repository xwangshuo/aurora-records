using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Marks;
using A = DocumentFormat.OpenXml.Drawing;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace StudentScore.Infrastructure.Export;

/// <summary>
/// OpenXML 成绩单导出：同一份数据可落地为 Word（WordprocessingML）与 Excel（SpreadsheetML）。
/// 这是课程中“用 OpenXML 直接生成 Office 文件”的落地场景。
/// </summary>
public sealed class OpenXmlTranscriptExporter : ITranscriptExporter
{
    private const string DocxContentType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private const string XlsxContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public byte[] Export(TranscriptDto transcript, TranscriptExportFormat format) =>
        format == TranscriptExportFormat.Docx
            ? BuildDocx(transcript)
            : BuildXlsx(transcript);

    public string GetContentType(TranscriptExportFormat format) =>
        format == TranscriptExportFormat.Docx ? DocxContentType : XlsxContentType;

    public string GetFileName(TranscriptDto transcript, TranscriptExportFormat format)
    {
        var suffix = format == TranscriptExportFormat.Docx ? "docx" : "xlsx";
        // 清洗 Windows 文件名字符，避免姓名含非法字符时下载文件名非法。
        var safeName = SanitizeFileName(transcript.Student.Name);
        var safeSno = SanitizeFileName(transcript.Student.Sno);
        return $"{safeName}-{safeSno}-成绩单.{suffix}";
    }

    /// <summary>剔除文件名字符（\ / : * ? " &lt; &gt; | 等），其余字符保留。</summary>
    private static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(value.Where(ch => !invalid.Contains(ch)).ToArray());
    }

    // ---------------------------------------------------------------- Word

    private static byte[] BuildDocx(TranscriptDto transcript)
    {
        using var stream = new MemoryStream();

        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var mainPart = document.AddMainDocumentPart();
            mainPart.Document = new W.Document();
            var body = mainPart.Document.AppendChild(new W.Body());

            body.AppendChild(Paragraph("学生成绩单", size: 36, bold: true, center: true, spacingAfter: 240));

            body.AppendChild(BuildStudentTable(transcript));
            body.AppendChild(Paragraph(string.Empty, size: 12, spacingAfter: 120));

            body.AppendChild(Paragraph("课程成绩", size: 24, bold: true, spacingAfter: 120));
            body.AppendChild(BuildCourseTable(transcript));

            body.AppendChild(Paragraph(string.Empty, size: 12, spacingAfter: 120));
            body.AppendChild(Paragraph(
                $"已获学分：{transcript.EarnedCredit:0.##}/{transcript.TotalCredit:0.##}    平均分：{transcript.AverageScore:0.##}    平均绩点：{transcript.AverageGradePoint:0.###}",
                size: 21, bold: true));

            body.AppendChild(Paragraph(
                "说明：绩点 =（成绩 - 50）/ 10，成绩低于 60 分按 0 计；平均分与平均绩点仅统计已出分课程。",
                size: 18, gray: true));
            body.AppendChild(Paragraph(
                $"打印时间：{DateTime.Now:yyyy-MM-dd HH:mm}    学生成绩管理系统",
                size: 18, gray: true));
        }

        return stream.ToArray();
    }

    private static W.Table BuildStudentTable(TranscriptDto transcript)
    {
        var table = NewTable(1);
        table.Append(Row(
            Cell("学号", header: true), Cell(transcript.Student.Sno),
            Cell("姓名", header: true), Cell(transcript.Student.Name)));

        table.Append(Row(
            Cell("性别", header: true), Cell(transcript.Student.Gender is null or "" ? "-" : transcript.Student.Gender),
            Cell("专业", header: true), Cell(transcript.Student.MajorName)));

        return table;
    }

    private static W.Table BuildCourseTable(TranscriptDto transcript)
    {
        var table = NewTable(7);

        table.Append(Row(
            Cell("序号", header: true),
            Cell("课程编号", header: true),
            Cell("课程名称", header: true),
            Cell("学时", header: true),
            Cell("学分", header: true),
            Cell("成绩", header: true),
            Cell("绩点", header: true)));

        foreach (var (item, index) in transcript.Items.Select((item, index) => (item, index)))
        {
            table.Append(Row(
                Cell((index + 1).ToString()),
                Cell(item.CourseID),
                Cell(item.CourseName),
                Cell(item.Hours?.ToString() ?? "-"),
                Cell(item.Credit?.ToString("0.##") ?? "-"),
                Cell(item.Mark?.ToString() ?? "未出分"),
                Cell(item.GradePoint?.ToString("0.0") ?? "-")));
        }

        return table;
    }

    private static W.Table NewTable(int columnCount)
    {
        var grid = new W.TableGrid();
        var width = Math.Max(900, 9000 / columnCount);
        for (var i = 0; i < columnCount; i++)
        {
            grid.AppendChild(new W.GridColumn { Width = width.ToString() });
        }

        return new W.Table(
            new W.TableProperties(
                new W.TableWidth { Width = "5000", Type = W.TableWidthUnitValues.Pct },
                new W.TableBorders(
                    new W.TopBorder { Val = W.BorderValues.Single, Size = 4, Color = "BFBFBF" },
                    new W.LeftBorder { Val = W.BorderValues.Single, Size = 4, Color = "BFBFBF" },
                    new W.BottomBorder { Val = W.BorderValues.Single, Size = 4, Color = "BFBFBF" },
                    new W.RightBorder { Val = W.BorderValues.Single, Size = 4, Color = "BFBFBF" },
                    new W.InsideHorizontalBorder { Val = W.BorderValues.Single, Size = 4, Color = "BFBFBF" },
                    new W.InsideVerticalBorder { Val = W.BorderValues.Single, Size = 4, Color = "BFBFBF" })),
            grid);
    }

    private static W.TableRow Row(params W.TableCell[] cells) =>
        new(cells);

    private static W.TableCell Cell(string text, bool header = false)
    {
        var properties = new W.TableCellProperties(new W.TableCellVerticalAlignment
        {
            Val = W.TableVerticalAlignmentValues.Center,
        });

        if (header)
        {
            properties.PrependChild(new W.Shading
            {
                Val = W.ShadingPatternValues.Clear,
                Fill = "EDF2F7",
            });
        }

        var run = new W.Run(new W.Text(text) { Space = SpaceProcessingModeValues.Preserve });
        run.PrependChild(new W.RunProperties(
            new W.RunFonts { Ascii = "Times New Roman", EastAsia = "宋体", HighAnsi = "Times New Roman" },
            new W.FontSize { Val = "20" }));

        if (header)
        {
            run.RunProperties!.PrependChild(new W.Bold());
        }

        return new W.TableCell(properties, new W.Paragraph(run));
    }

    private static W.Paragraph Paragraph(
        string text,
        int size = 21,
        bool bold = false,
        bool center = false,
        bool gray = false,
        int spacingAfter = 60)
    {
        var run = new W.Run(new W.Text(text) { Space = SpaceProcessingModeValues.Preserve });

        var runProperties = new W.RunProperties(
            new W.RunFonts { Ascii = "Times New Roman", EastAsia = "宋体", HighAnsi = "Times New Roman" },
            new W.FontSize { Val = size.ToString() });

        if (bold)
        {
            runProperties.PrependChild(new W.Bold());
        }

        if (gray)
        {
            runProperties.AppendChild(new W.Color { Val = "808080" });
        }

        run.PrependChild(runProperties);

        var paragraph = new W.Paragraph();
        var paragraphProperties = new W.ParagraphProperties(
            new W.SpacingBetweenLines { After = spacingAfter.ToString() });

        if (center)
        {
            paragraphProperties.AppendChild(new W.Justification { Val = W.JustificationValues.Center });
        }

        paragraph.AppendChild(paragraphProperties);
        paragraph.AppendChild(run);

        return paragraph;
    }

    // ---------------------------------------------------------------- Excel

    private static byte[] BuildXlsx(TranscriptDto transcript)
    {
        using var stream = new MemoryStream();

        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new S.Workbook();

            var stylesPart = workbookPart.AddNewPart<WorkbookStylesPart>();
            stylesPart.Stylesheet = BuildStylesheet();
            stylesPart.Stylesheet.Save();

            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var sheetData = new S.SheetData();
            worksheetPart.Worksheet = new S.Worksheet();

            worksheetPart.Worksheet.AppendChild(new S.Columns(
                new S.Column { Min = 1, Max = 1, Width = 8, CustomWidth = true },
                new S.Column { Min = 2, Max = 2, Width = 16, CustomWidth = true },
                new S.Column { Min = 3, Max = 3, Width = 28, CustomWidth = true },
                new S.Column { Min = 4, Max = 7, Width = 10, CustomWidth = true }));

            worksheetPart.Worksheet.AppendChild(sheetData);

            var rowIndex = 1u;
            sheetData.AppendChild(Row(rowIndex++, TitleCell("A1", "学生成绩单")));

            rowIndex++;
            sheetData.AppendChild(Row(rowIndex++,
                LabelCell("A2", "学号"), TextCell("B2", transcript.Student.Sno),
                LabelCell("C2", "姓名"), TextCell("D2", transcript.Student.Name),
                LabelCell("E2", "性别"), TextCell("F2", transcript.Student.Gender ?? "-")));

            sheetData.AppendChild(Row(rowIndex++,
                LabelCell("A3", "专业"), TextCell("B3", transcript.Student.MajorName),
                LabelCell("E3", "打印时间"), TextCell("F3", DateTime.Now.ToString("yyyy-MM-dd HH:mm"))));

            rowIndex++;
            var headerRow = rowIndex;
            sheetData.AppendChild(Row(headerRow,
                HeaderCell("A5", "序号"), HeaderCell("B5", "课程编号"), HeaderCell("C5", "课程名称"),
                HeaderCell("D5", "学时"), HeaderCell("E5", "学分"), HeaderCell("F5", "成绩"),
                HeaderCell("G5", "绩点")));

            foreach (var (item, index) in transcript.Items.Select((item, index) => (item, index)))
            {
                var row = rowIndex + 1;
                sheetData.AppendChild(Row(row,
                    TextCell($"A{row}", (index + 1).ToString()),
                    TextCell($"B{row}", item.CourseID),
                    TextCell($"C{row}", item.CourseName),
                    TextCell($"D{row}", item.Hours?.ToString() ?? "-"),
                    TextCell($"E{row}", item.Credit?.ToString("0.##") ?? "-"),
                    TextCell($"F{row}", item.Mark?.ToString() ?? "未出分"),
                    TextCell($"G{row}", item.GradePoint?.ToString("0.0") ?? "-")));
                rowIndex = row;
            }

            rowIndex += 2;
            sheetData.AppendChild(Row(rowIndex,
                LabelCell($"A{rowIndex}", "已获学分"),
                BoldCell($"B{rowIndex}", $"{transcript.EarnedCredit:0.##}/{transcript.TotalCredit:0.##}")));
            rowIndex++;
            sheetData.AppendChild(Row(rowIndex,
                LabelCell($"A{rowIndex}", "平均分"), BoldCell($"B{rowIndex}", transcript.AverageScore.ToString("0.##"))));
            rowIndex++;
            sheetData.AppendChild(Row(rowIndex,
                LabelCell($"A{rowIndex}", "平均绩点"), BoldCell($"B{rowIndex}", transcript.AverageGradePoint.ToString("0.###"))));
            rowIndex += 2;
            sheetData.AppendChild(Row(rowIndex,
                NoteCell($"A{rowIndex}", "说明：绩点 =（成绩 - 50）/ 10，低于 60 分按 0 计；平均分与平均绩点仅统计已出分课程。")));

            worksheetPart.Worksheet.AppendChild(new S.MergeCells(
                new S.MergeCell { Reference = "A1:G1" },
                new S.MergeCell { Reference = "B3:D3" },
                new S.MergeCell { Reference = "F3:G3" }));

            var sheets = workbookPart.Workbook.AppendChild(new S.Sheets());
            sheets.AppendChild(new S.Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = "成绩单",
            });

            workbookPart.Workbook.Save();
        }

        return stream.ToArray();
    }

    private static S.Row Row(uint rowIndex, params S.Cell[] cells) =>
        new(cells) { RowIndex = rowIndex };

    private static S.Cell TextCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 4 };

    private static S.Cell LabelCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 1 };

    private static S.Cell BoldCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 1 };

    private static S.Cell HeaderCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 3 };

    private static S.Cell TitleCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 2 };

    private static S.Cell NoteCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 5 };

    private static S.Stylesheet BuildStylesheet() =>
        new(
            new S.Fonts(
                new S.Font(new S.FontSize { Val = 11 }),
                new S.Font(new S.Bold(), new S.FontSize { Val = 11 }),
                new S.Font(new S.Bold(), new S.FontSize { Val = 16 }),
                new S.Font(new S.FontSize { Val = 10 }, new S.Color { Rgb = "555555" }))
            { Count = 4 },
            new S.Fills(
                new S.Fill(new S.PatternFill { PatternType = S.PatternValues.None }),
                new S.Fill(new S.PatternFill { PatternType = S.PatternValues.Gray125 }),
                new S.Fill(new S.PatternFill(
                    new S.ForegroundColor { Rgb = "EDF2F7" })
                { PatternType = S.PatternValues.Solid }))
            { Count = 3 },
            new S.Borders(
                new S.Border(),
                new S.Border(
                    new S.LeftBorder(new S.Color { Rgb = "BFBFBF" }) { Style = S.BorderStyleValues.Thin },
                    new S.RightBorder(new S.Color { Rgb = "BFBFBF" }) { Style = S.BorderStyleValues.Thin },
                    new S.TopBorder(new S.Color { Rgb = "BFBFBF" }) { Style = S.BorderStyleValues.Thin },
                    new S.BottomBorder(new S.Color { Rgb = "BFBFBF" }) { Style = S.BorderStyleValues.Thin }))
            { Count = 2 },
            new S.CellStyleFormats(new S.CellFormat()) { Count = 1 },
            new S.CellFormats(
                new S.CellFormat { FontId = 0, FillId = 0, BorderId = 0 },
                new S.CellFormat { FontId = 1, FillId = 0, BorderId = 0, ApplyFont = true },
                new S.CellFormat { FontId = 2, FillId = 0, BorderId = 0, ApplyFont = true },
                new S.CellFormat
                {
                    FontId = 1,
                    FillId = 2,
                    BorderId = 1,
                    ApplyFont = true,
                    ApplyFill = true,
                    ApplyBorder = true,
                    Alignment = new S.Alignment
                    {
                        Horizontal = S.HorizontalAlignmentValues.Center,
                        Vertical = S.VerticalAlignmentValues.Center,
                    },
                },
                new S.CellFormat { FontId = 0, FillId = 0, BorderId = 1, ApplyBorder = true },
                new S.CellFormat { FontId = 3, FillId = 0, BorderId = 0, ApplyFont = true })
            { Count = 6 },
            new S.CellStyles(new S.CellStyle { Name = "Normal", FormatId = 0, BuiltinId = 0 }) { Count = 1 });
}