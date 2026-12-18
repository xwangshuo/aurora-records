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

    [SugarColumn(IsIgnore = true)]
    public List<Mark> MarkList { get; set; } = [];
}