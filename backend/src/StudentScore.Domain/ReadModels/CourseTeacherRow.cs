namespace StudentScore.Domain.ReadModels;

/// <summary>任课关系行（含教师用户编号、登录名与姓名）。</summary>
public sealed class CourseTeacherRow
{
    public string CourseID { get; set; } = string.Empty;

    public long UserID { get; set; }

    public string LoginName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}