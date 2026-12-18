using StudentScore.Application.Dtos.Marks;

namespace StudentScore.Application.Abstractions;

/// <summary>花名册导出结果：文件内容、文件名与 MIME 类型。</summary>
public sealed record RosterExportResult(byte[] Content, string FileName, string ContentType);

/// <summary>课程成绩花名册导出器（OpenXML SpreadsheetML）。</summary>
public interface IRosterExporter
{
    byte[] Export(RosterExportDto roster);

    string GetContentType();

    /// <summary>文件名格式：课程名-成绩花名册-YYYYMMDD.xlsx。</summary>
    string GetFileName(RosterExportDto roster);
}