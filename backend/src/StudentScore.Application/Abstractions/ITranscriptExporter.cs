using StudentScore.Application.Dtos.Marks;

namespace StudentScore.Application.Abstractions;

/// <summary>成绩单导出格式。</summary>
public enum TranscriptExportFormat
{
    Docx,
    Xlsx,
}

/// <summary>导出结果：文件内容、文件名与 MIME 类型。</summary>
public sealed record TranscriptExportResult(byte[] Content, string FileName, string ContentType);

/// <summary>成绩单 Office 文件导出器（OpenXML）。</summary>
public interface ITranscriptExporter
{
    byte[] Export(TranscriptDto transcript, TranscriptExportFormat format);

    string GetContentType(TranscriptExportFormat format);

    string GetFileName(TranscriptDto transcript, TranscriptExportFormat format);
}