using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>学生表：Sno 为 7 位学号（年份 + 3 位流水）。</summary>
[SugarTable("Student")]
public class Student
{
    [SugarColumn(ColumnName = "Sno", IsPrimaryKey = true, Length = 16)]
    public string Sno { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Name", Length = 50)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Gender", Length = 10, IsNullable = true)]
    public string? Gender { get; set; }

    [SugarColumn(ColumnName = "Birthday", IsNullable = true)]
    public DateTime? Birthday { get; set; }

    [SugarColumn(ColumnName = "MajorID", Length = 10)]
    public string MajorID { get; set; } = string.Empty;

    [SugarColumn(IsIgnore = true)]
    public Major? Major { get; set; }

    [SugarColumn(IsIgnore = true)]
    public List<Mark> MarkList { get; set; } = [];
}