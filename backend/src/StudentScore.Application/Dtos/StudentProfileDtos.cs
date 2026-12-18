using StudentScore.Application.Dtos.Dashboard;

namespace StudentScore.Application.Dtos.Students;

/// <summary>
/// 学生学业画像：基本信息 + 学业汇总 + 分数段分布 + 课程成绩列表。
/// 管理员可查看任意学生，学生只能查看本人。
/// </summary>
public sealed class StudentProfileDto
{
    public StudentProfileStudentDto Student { get; set; } = new();

    public StudentProfileAcademicDto Academic { get; set; } = new();

    /// <summary>分数段分布，名称固定为「90-100」「80-89」「70-79」「60-69」「不及格」。</summary>
    public List<NameValueDto> Bands { get; set; } = [];

    public List<ProfileCourseDto> Courses { get; set; } = [];
}

/// <summary>画像中的学生基本信息。</summary>
public sealed class StudentProfileStudentDto
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public DateTime? Birthday { get; set; }

    public string MajorID { get; set; } = string.Empty;

    public string? MajorName { get; set; }

    public bool HasAccount { get; set; }
}

/// <summary>画像中的学业汇总指标（口径与成绩单一致：加权均分、加权平均绩点）。</summary>
public sealed class StudentProfileAcademicDto
{
    /// <summary>已出分门数。</summary>
    public int GradedCount { get; set; }

    /// <summary>课程记录总数（含培养计划中尚未出分的课程）。</summary>
    public int PlannedCount { get; set; }

    /// <summary>挂科门数（成绩低于 60）。</summary>
    public int FailedCount { get; set; }

    public decimal AverageScore { get; set; }

    public decimal AverageGradePoint { get; set; }

    public decimal TotalCredit { get; set; }

    public decimal EarnedCredit { get; set; }

    /// <summary>同专业排名（按均分降序、并列同名次）；无成绩为 0。</summary>
    public int MajorRank { get; set; }

    /// <summary>同专业学生总数。</summary>
    public int MajorSize { get; set; }

    /// <summary>学业状态枚举名，如 Excellent。</summary>
    public string Standing { get; set; } = string.Empty;

    /// <summary>学业状态中文标签。</summary>
    public string StandingLabel { get; set; } = string.Empty;
}

/// <summary>画像中的单门课程成绩。</summary>
public sealed class ProfileCourseDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public int? Mark { get; set; }

    /// <summary>5 分制绩点；未出分时为 null。</summary>
    public decimal? GradePoint { get; set; }

    /// <summary>是否属于所在专业的培养计划课程。</summary>
    public bool InPlan { get; set; }

    public bool HasMark { get; set; }

    /// <summary>是否及格（成绩 ≥ 60）；未出分为 false。</summary>
    public bool Passed { get; set; }
}