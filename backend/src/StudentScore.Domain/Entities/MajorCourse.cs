using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>专业培养计划课程：某专业“应修”的课程清单。</summary>
/// <remarks>
/// 参考实现只通过 Mark 表间接表达培养计划，无法区分“计划内课程”和“学生自主加选”。
/// 这里显式建立 MajorCourse 关系表，培养计划维护页与选课页的“是否计划内”判断都以它为准。
/// </remarks>
[SugarTable("MajorCourse")]
public sealed class MajorCourse
{
    [SugarColumn(ColumnName = "MajorID", IsPrimaryKey = true, Length = 10)]
    public string MajorID { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "CourseID", IsPrimaryKey = true, Length = 16)]
    public string CourseID { get; set; } = string.Empty;
}