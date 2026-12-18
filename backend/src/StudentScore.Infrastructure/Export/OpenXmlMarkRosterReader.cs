using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Domain.Common;
using S = DocumentFormat.OpenXml.Spreadsheet;

namespace StudentScore.Infrastructure.Export;

/// <summary>
/// OpenXML 课程成绩花名册读取器：读取第一个工作表，按表头定位「学号」「成绩」列。
/// 兼容共享字符串（SharedString）、内联字符串（InlineString）与数字单元格。
/// </summary>
public sealed class OpenXmlMarkRosterReader : IMarkRosterReader
{
    /// <summary>表头行最多向下探测的行数。</summary>
    private const int HeaderSearchDepth = 10;

    public IReadOnlyList<RosterImportRow> Read(Stream stream)
    {
        SpreadsheetDocument document;
        try
        {
            document = SpreadsheetDocument.Open(stream, false);
        }
        catch (Exception)
        {
            throw new BusinessException("上传的文件不是有效的 xlsx 文件。", 400);
        }

        using (document)
        {
            return ReadWorkbook(document);
        }
    }

    /// <summary>读取已打开的工作簿：定位第一个工作表与表头列。</summary>
    private static IReadOnlyList<RosterImportRow> ReadWorkbook(SpreadsheetDocument document)
    {

        var workbookPart = document.WorkbookPart
            ?? throw new BusinessException("上传的文件不是有效的 xlsx 工作簿。", 400);
        var sheet = workbookPart.Workbook?.Sheets?.Elements<S.Sheet>().FirstOrDefault()
            ?? throw new BusinessException("工作簿中没有工作表。", 400);
        if (sheet.Id?.Value is null || workbookPart.GetPartById(sheet.Id.Value) is not WorksheetPart worksheetPart)
        {
            throw new BusinessException("无法读取第一个工作表。", 400);
        }

        var sheetData = worksheetPart.Worksheet?.GetFirstChild<S.SheetData>()
            ?? throw new BusinessException("第一个工作表没有内容。", 400);

        var sharedStrings = workbookPart.SharedStringTablePart?.SharedStringTable?
            .Elements<S.SharedStringItem>()
            .Select(item => item.InnerText)
            .ToList() ?? [];

        var rows = sheetData.Elements<S.Row>().ToList();

        // 表头行不一定在第 1 行（可能带标题行），在前 10 行内查找同时含「学号」「成绩」的行。
        var headerIndex = -1;
        var snoColumn = -1;
        var markColumn = -1;
        for (var i = 0; i < Math.Min(rows.Count, HeaderSearchDepth); i++)
        {
            var cells = ReadCells(rows[i], sharedStrings);
            var sno = -1;
            var mark = -1;
            foreach (var (column, text) in cells)
            {
                switch (Normalize(text))
                {
                    case "学号":
                        sno = column;
                        break;
                    case "成绩":
                        mark = column;
                        break;
                }
            }

            if (sno >= 0 && mark >= 0)
            {
                headerIndex = i;
                snoColumn = sno;
                markColumn = mark;
                break;
            }
        }

        if (headerIndex < 0)
        {
            throw new BusinessException("花名册缺少「学号」或「成绩」表头，请使用导出模板填写。", 400);
        }

        var result = new List<RosterImportRow>();
        for (var i = headerIndex + 1; i < rows.Count; i++)
        {
            var row = rows[i];
            var cells = ReadCells(row, sharedStrings);
            var sno = cells.TryGetValue(snoColumn, out var snoText) ? snoText.Trim() : string.Empty;
            var rawMark = cells.TryGetValue(markColumn, out var markText) ? markText.Trim() : string.Empty;

            // 完全空白的行不参与统计。
            if (sno.Length == 0 && rawMark.Length == 0)
            {
                continue;
            }

            result.Add(new RosterImportRow
            {
                RowNumber = (int)(row.RowIndex?.Value ?? (uint)(i + 1)),
                Sno = sno,
                Mark = ParseMark(rawMark),
                RawMark = rawMark,
            });
        }

        return result;
    }

    /// <summary>读取一行的「列号 - 单元格文本」，列号从 0 开始。</summary>
    private static Dictionary<int, string> ReadCells(S.Row row, IReadOnlyList<string> sharedStrings)
    {
        var cells = new Dictionary<int, string>();
        var fallbackColumn = 0;
        foreach (var cell in row.Elements<S.Cell>())
        {
            var column = cell.CellReference?.Value is { } reference
                ? ParseColumnIndex(reference)
                : fallbackColumn;
            if (column < 0)
            {
                continue;
            }

            fallbackColumn = column + 1;
            cells[column] = ReadCellText(cell, sharedStrings);
        }

        return cells;
    }

    private static string ReadCellText(S.Cell cell, IReadOnlyList<string> sharedStrings)
    {
        var value = cell.CellValue?.Text ?? string.Empty;

        if (cell.DataType?.Value == S.CellValues.SharedString)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
                && index >= 0
                && index < sharedStrings.Count
                    ? sharedStrings[index]
                    : string.Empty;
        }

        if (cell.DataType?.Value == S.CellValues.InlineString)
        {
            return cell.InlineString?.InnerText ?? string.Empty;
        }

        return value;
    }

    /// <summary>把 "C12" 这样的单元格引用解析成 0 基列号。</summary>
    private static int ParseColumnIndex(string reference)
    {
        var index = 0;
        var found = false;
        foreach (var ch in reference)
        {
            if (!char.IsLetter(ch))
            {
                break;
            }

            index = index * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            found = true;
        }

        return found ? index - 1 : -1;
    }

    /// <summary>表头文本归一化：去空白与不换行空格，便于容错匹配。</summary>
    private static string Normalize(string text) =>
        text.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("\u00A0", string.Empty, StringComparison.Ordinal)
            .Trim();

    /// <summary>把成绩单元格文本解析成整数；空、非数字或 88.5 之类的小数返回 null。</summary>
    private static int? ParseMark(string raw)
    {
        if (raw.Length == 0)
        {
            return null;
        }

        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mark))
        {
            return mark;
        }

        // Excel 中录入 88.0 时可能读出浮点文本，整数数值仍按整数处理。
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && value >= int.MinValue && value <= int.MaxValue
            && value == Math.Floor(value))
        {
            return (int)value;
        }

        return null;
    }
}