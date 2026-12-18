using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>任课关系：某教师用户负责某门课程的教学班（成绩录入、花名册、统计与课表范围均以此为准）。</summary>
[SugarTable("CourseTeacher")]
public class CourseTeacher
{
    [SugarColumn(ColumnName = "CourseID", IsPrimaryKey = true, Length = 16)]
    public string CourseID { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "TeacherUserID", IsPrimaryKey = true)]
    public long TeacherUserID { get; set; }
}