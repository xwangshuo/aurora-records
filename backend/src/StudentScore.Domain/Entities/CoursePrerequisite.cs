using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>课程先修关系：修读 CourseID 之前须已通过 PrerequisiteCourseID。</summary>
[SugarTable("CoursePrerequisite")]
public class CoursePrerequisite
{
    [SugarColumn(ColumnName = "CourseID", IsPrimaryKey = true, Length = 16)]
    public string CourseID { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "PrerequisiteCourseID", IsPrimaryKey = true, Length = 16)]
    public string PrerequisiteCourseID { get; set; } = string.Empty;
}