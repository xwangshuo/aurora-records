using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>课程时间表：一门课程可以排多个时间段（星期 + 节次区间 + 教室 + 周次）。</summary>
[SugarTable("CourseSchedule")]
public class CourseSchedule
{
    [SugarColumn(ColumnName = "ScheduleID", IsPrimaryKey = true, IsIdentity = true)]
    public int ScheduleID { get; set; }

    [SugarColumn(ColumnName = "CourseID", Length = 16)]
    public string CourseID { get; set; } = string.Empty;

    /// <summary>星期：1=周一 … 7=周日。</summary>
    [SugarColumn(ColumnName = "Weekday")]
    public int Weekday { get; set; }

    [SugarColumn(ColumnName = "StartSection")]
    public int StartSection { get; set; }

    [SugarColumn(ColumnName = "EndSection")]
    public int EndSection { get; set; }

    [SugarColumn(ColumnName = "Classroom", Length = 20)]
    public string Classroom { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "WeekRange", Length = 20)]
    public string WeekRange { get; set; } = string.Empty;
}