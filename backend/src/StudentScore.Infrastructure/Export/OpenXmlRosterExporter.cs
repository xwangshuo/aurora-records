using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Marks;
using S = DocumentFormat.OpenXml.Spreadsheet;

namespace StudentScore.Infrastructure.Export;

/// <summary>
/// OpenXML 课程成绩花名册导出：表头加粗带底色、列宽自适应、冻结首行，
/// 名单包含全部选课学生（未出分学生同样占一行，成绩列显示「未出分」）。
/// </summary>
public sealed class OpenXmlRosterExporter : IRosterExporter
{
    private const string XlsxContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>列顺序与前端约定一致：学号、姓名、性别、专业、课程编号、课程名称、学分、成绩、绩点、状态。</summary>
    private static readonly string[] Headers =
    [
        "学号", "姓名", "性别", "专业", "课程编号", "课程名称", "学分", "成绩", "绩点", "状态",
    ];

    public byte[] Export(RosterExportDto roster)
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
            worksheetPart.Worksheet = new S.Worksheet();

            // 冻结首行：标题行固定可见，便于长名单滚动查看。
            worksheetPart.Worksheet.AppendChild(new S.SheetViews(
                new S.SheetView(
                    new S.Pane
                    {
                        VerticalSplit = 1D,
                        TopLeftCell = "A2",
                        ActivePane = S.PaneValues.BottomLeft,
                        State = S.PaneStateValues.Frozen,
                    })
                {
                    TabSelected = true,
                    WorkbookViewId = 0U,
                }));

            worksheetPart.Worksheet.AppendChild(new S.Columns(
                new S.Column { Min = 1, Max = 1, Width = 14, CustomWidth = true },
                new S.Column { Min = 2, Max = 2, Width = 12, CustomWidth = true },
                new S.Column { Min = 3, Max = 3, Width = 6, CustomWidth = true },
                new S.Column { Min = 4, Max = 4, Width = 22, CustomWidth = true },
                new S.Column { Min = 5, Max = 5, Width = 12, CustomWidth = true },
                new S.Column { Min = 6, Max = 6, Width = 26, CustomWidth = true },
                new S.Column { Min = 7, Max = 7, Width = 8, CustomWidth = true },
                new S.Column { Min = 8, Max = 8, Width = 8, CustomWidth = true },
                new S.Column { Min = 9, Max = 9, Width = 8, CustomWidth = true },
                new S.Column { Min = 10, Max = 10, Width = 10, CustomWidth = true }));

            var sheetData = new S.SheetData();
            worksheetPart.Worksheet.AppendChild(sheetData);

            uint rowIndex = 1;
            sheetData.AppendChild(Row(
                rowIndex,
                Headers.Select((header, index) => HeaderCell($"{Letter(index)}{rowIndex}", header)).ToArray()));

            foreach (var item in roster.Rows)
            {
                rowIndex++;
                sheetData.AppendChild(Row(
                    rowIndex,
                    TextCell($"A{rowIndex}", item.Sno),
                    TextCell($"B{rowIndex}", item.Name),
                    TextCell($"C{rowIndex}", item.Gender ?? "-"),
                    TextCell($"D{rowIndex}", item.MajorName ?? "-"),
                    TextCell($"E{rowIndex}", roster.CourseID),
                    TextCell($"F{rowIndex}", roster.CourseName),
                    CenterCell($"G{rowIndex}", roster.Credit?.ToString("0.##") ?? "-"),
                    CenterCell($"H{rowIndex}", item.Mark?.ToString() ?? string.Empty),
                    CenterCell($"I{rowIndex}", item.GradePoint?.ToString("0.0") ?? "-"),
                    CenterCell($"J{rowIndex}", item.Status)));
            }

            var sheets = workbookPart.Workbook.AppendChild(new S.Sheets());
            sheets.AppendChild(new S.Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1,
                Name = "成绩花名册",
            });

            workbookPart.Workbook.Save();
        }

        return stream.ToArray();
    }

    public string GetContentType() => XlsxContentType;

    public string GetFileName(RosterExportDto roster)
    {
        var courseName = string.IsNullOrWhiteSpace(roster.CourseName) ? roster.CourseID : roster.CourseName;
        var invalid = Path.GetInvalidFileNameChars();
        var safeName = new string(courseName.Where(ch => !invalid.Contains(ch)).ToArray());
        return $"{safeName}-成绩花名册-{DateTime.Now:yyyyMMdd}.xlsx";
    }

    // ---------------------------------------------------------------- 单元格与样式

    private static S.Row Row(uint rowIndex, params S.Cell[] cells) =>
        new(cells) { RowIndex = rowIndex };

    private static S.Cell TextCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 4 };

    private static S.Cell HeaderCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 3 };

    private static S.Cell CenterCell(string reference, string text) =>
        new(new S.CellValue(text)) { CellReference = reference, DataType = S.CellValues.String, StyleIndex = 6 };

    /// <summary>0 基列号转 Excel 列字母（仅需支持 A ~ J）。</summary>
    private static string Letter(int index) => ((char)('A' + index)).ToString();

    private static S.Stylesheet BuildStylesheet() =>
        new(
            new S.Fonts(
                new S.Font(new S.FontSize { Val = 11 }),
                new S.Font(new S.Bold(), new S.FontSize { Val = 11 }))
            { Count = 2 },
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
                new S.CellFormat { FontId = 1, FillId = 0, BorderId = 0, ApplyFont = true },
                new S.CellFormat
                {
                    FontId = 1,
                    FillId = 2,
                    BorderId = 1,
                    ApplyFont = true,
                    ApplyFill = true,
                    ApplyBorder = true,
                    ApplyAlignment = true,
                    Alignment = new S.Alignment
                    {
                        Horizontal = S.HorizontalAlignmentValues.Center,
                        Vertical = S.VerticalAlignmentValues.Center,
                    },
                },
                new S.CellFormat
                {
                    FontId = 0,
                    FillId = 0,
                    BorderId = 1,
                    ApplyBorder = true,
                    ApplyAlignment = true,
                    Alignment = new S.Alignment { Vertical = S.VerticalAlignmentValues.Center },
                },
                new S.CellFormat { FontId = 0, FillId = 0, BorderId = 0 },
                new S.CellFormat
                {
                    FontId = 0,
                    FillId = 0,
                    BorderId = 1,
                    ApplyBorder = true,
                    ApplyAlignment = true,
                    Alignment = new S.Alignment
                    {
                        Horizontal = S.HorizontalAlignmentValues.Center,
                        Vertical = S.VerticalAlignmentValues.Center,
                    },
                })
            { Count = 7 },
            new S.CellStyles(new S.CellStyle { Name = "Normal", FormatId = 0, BuiltinId = 0 }) { Count = 1 });
}