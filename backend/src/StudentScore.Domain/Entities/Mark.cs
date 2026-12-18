using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>
/// 成绩/选课表：Sno + CourseID 联合主键。
/// Mark 为 NULL 表示“已选课但尚未录入成绩”，同时作为培养计划与选课的落地数据。
/// </summary>
[SugarTable("Mark")]
public class Mark
{
    [SugarColumn(ColumnName = "Sno", IsPrimaryKey = true, Length = 16)]
    public string Sno { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "CourseID", IsPrimaryKey = true, Length = 16)]
    public string CourseID { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Mark", IsNullable = true)]
    public int? MarkValue { get; set; }

    [SugarColumn(IsIgnore = true)]
    public Student? Student { get; set; }

    [SugarColumn(IsIgnore = true)]
    public Course? Course { get; set; }
}