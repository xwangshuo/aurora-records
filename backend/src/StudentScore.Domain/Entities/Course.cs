using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>课程表：CourseID 为 8 位定长编号。</summary>
[SugarTable("Course")]
public class Course
{
    [SugarColumn(ColumnName = "CourseID", IsPrimaryKey = true, Length = 16)]
    public string CourseID { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "CourseName", Length = 50)]
    public string CourseName { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Hours")]
    public int? Hours { get; set; }

    [SugarColumn(ColumnName = "Credit", DecimalDigits = 2)]
    public decimal? Credit { get; set; }

    /// <summary>课程容量上限；NULL 表示不限容量。</summary>
    [SugarColumn(ColumnName = "Capacity", IsNullable = true)]
    public int? Capacity { get; set; }

    /// <summary>成绩流程状态：Draft 草稿 / Submitted 待审核 / Locked 已锁定。</summary>
    [SugarColumn(ColumnName = "GradeStatus", Length = 20)]
    public string GradeStatus { get; set; } = "Draft";

    [SugarColumn(IsIgnore = true)]
    public List<Mark> MarkList { get; set; } = [];
}