using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>专业表：MajorID 为 4 位定长编号。</summary>
[SugarTable("Major")]
public class Major
{
    [SugarColumn(ColumnName = "MajorID", IsPrimaryKey = true, Length = 10)]
    public string MajorID { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "MajorName", Length = 50)]
    public string MajorName { get; set; } = string.Empty;

    [SugarColumn(IsIgnore = true)]
    public List<Student> StudentList { get; set; } = [];
}