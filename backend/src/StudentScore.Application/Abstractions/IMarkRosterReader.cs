using StudentScore.Application.Dtos.Marks;

namespace StudentScore.Application.Abstractions;

/// <summary>
/// 课程成绩花名册读取器：从上传的 xlsx 中解析出「学号 + 成绩」行。
/// 只负责读取与单元格解析，成绩校验与落库由应用服务完成。
/// </summary>
public interface IMarkRosterReader
{
    /// <summary>读取第一个工作表的全部数据行（跳过表头与空行）。</summary>
    IReadOnlyList<RosterImportRow> Read(Stream stream);
}