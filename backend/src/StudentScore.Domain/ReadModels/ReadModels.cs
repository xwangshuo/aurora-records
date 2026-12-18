namespace StudentScore.Domain.ReadModels;

/// <summary>学生详情行（含专业名称、是否已建账号、选课数量）。</summary>
public sealed class StudentDetailRow
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public DateTime? Birthday { get; set; }

    public string MajorID { get; set; } = string.Empty;

    public string? MajorName { get; set; }

    public bool HasAccount { get; set; }

    public int MarkCount { get; set; }
}

/// <summary>学生已选课程行。</summary>
public sealed class StudentCourseRow
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public int? Mark { get; set; }

    public bool HasMark { get; set; }

    /// <summary>课程成绩状态（Draft / Submitted / Locked）；仅 Locked 时成绩对学生可见。</summary>
    public string GradeStatus { get; set; } = "Locked";

    /// <summary>是否已发布（锁定）成绩；未发布的成绩对学生按「未出分」处理。</summary>
    public bool IsPublished => string.Equals(GradeStatus, "Locked", StringComparison.OrdinalIgnoreCase);

    /// <summary>学生视角可见成绩（未锁定为 null）。</summary>
    public int? VisibleMark => IsPublished ? Mark : null;

    public bool HasVisibleMark => VisibleMark.HasValue;

    /// <summary>该课程是否属于学生所在专业的培养计划。</summary>
    public bool InPlan { get; set; }

    /// <summary>复制一行并把成绩按发布状态脱敏（学生端使用）。</summary>
    public StudentCourseRow MaskGrade()
    {
        if (IsPublished) return this;
        return new StudentCourseRow
        {
            CourseID = CourseID,
            CourseName = CourseName,
            Hours = Hours,
            Credit = Credit,
            Mark = null,
            HasMark = false,
            GradeStatus = GradeStatus,
            InPlan = InPlan,
        };
    }
}

/// <summary>可选课程行（InPlan 表示该课程是否为所在专业的培养计划课程）。</summary>
public sealed class AvailableCourseRow
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public bool InPlan { get; set; }
}

/// <summary>教师端课程录入进度行。</summary>
public sealed class CourseProgressRow
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int TotalCount { get; set; }

    public int GradedCount { get; set; }
}

/// <summary>某门课程的学生成绩行。</summary>
public sealed class CourseStudentRow
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public string? MajorName { get; set; }

    public int? Mark { get; set; }
}

/// <summary>培养计划中的课程行（StudentCount 为已纳入该计划的学生数）。</summary>
public sealed class CourseEnrollmentRow
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public int StudentCount { get; set; }
}

/// <summary>培养计划中的学生行。</summary>
public sealed class StudentMarkRow
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public string? MajorName { get; set; }

    public int? Mark { get; set; }
}

/// <summary>成绩分布：优秀/良好/中等/及格/不及格门次。</summary>
public sealed class ScoreDistributionRow
{
    public int Excellent { get; set; }

    public int Good { get; set; }

    public int Medium { get; set; }

    public int Pass { get; set; }

    public int Fail { get; set; }
}

/// <summary>名称-整数对，供图表使用。</summary>
public sealed class NameValueRow
{
    public string Name { get; set; } = string.Empty;

    public int Value { get; set; }
}

/// <summary>名称-小数对，供图表使用。</summary>
public sealed class NameValueDecimalRow
{
    public string Name { get; set; } = string.Empty;

    public decimal Value { get; set; }
}

/// <summary>课程成绩分析行。</summary>
public sealed class CourseAnalysisRow
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public decimal Average { get; set; }

    /// <summary>及格率，百分数（保留两位小数）。</summary>
    public decimal PassRate { get; set; }

    public int Max { get; set; }

    public int Min { get; set; }

    public int Total { get; set; }
}

/// <summary>用户列表行。</summary>
public sealed class UserRow
{
    public long UserID { get; set; }

    public string LoginName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    public bool IsAvailable { get; set; }
}

/// <summary>
/// 学生学业汇总行：按学生聚合已出分门数、挂科数、平均分与学分完成度。
/// 无成绩学生同样返回（GradedCount = 0、AverageScore = 0）。
/// </summary>
public sealed class StudentAcademicRow
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public string MajorID { get; set; } = string.Empty;

    public string? MajorName { get; set; }

    /// <summary>已出分门数。</summary>
    public int GradedCount { get; set; }

    /// <summary>挂科门数（成绩低于 60 的课程数）。</summary>
    public int FailedCount { get; set; }

    /// <summary>已出分课程的算术平均分（保留两位小数，无成绩为 0）。</summary>
    public decimal AverageScore { get; set; }

    /// <summary>已获得学分（仅统计及格课程）。</summary>
    public decimal EarnedCredit { get; set; }

    /// <summary>课程记录对应的总学分（含未出分课程）。</summary>
    public decimal TotalCredit { get; set; }
}

/// <summary>专业学业统计行：学生数、专业平均分与及格率（百分数）。</summary>
public sealed class MajorAcademicRow
{
    public string MajorID { get; set; } = string.Empty;

    public string MajorName { get; set; } = string.Empty;

    /// <summary>专业学生总数（含无成绩学生）。</summary>
    public int StudentCount { get; set; }

    /// <summary>已出分学生的平均分均值（保留两位小数，无数据为 0）。</summary>
    public decimal AverageScore { get; set; }

    /// <summary>已出分学生中无挂科学生的占比，百分数保留两位小数。</summary>
    public decimal PassRate { get; set; }
}

/// <summary>待录成绩课程行：总人数、已出分人数（未出分人数由两者相减得出）。</summary>
public sealed class CourseUngradedRow
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int TotalCount { get; set; }

    public int GradedCount { get; set; }
}

/// <summary>专业内排名行：用于按加权均分计算名次（并列同名次）。</summary>
public sealed class StudentRankRow
{
    public string Sno { get; set; } = string.Empty;

    public string MajorID { get; set; } = string.Empty;

    public string? MajorName { get; set; }

    public decimal AverageScore { get; set; }

    public int GradedCount { get; set; }
}

/// <summary>看板统计卡片。</summary>
public sealed class DashboardCounts
{
    public int MajorCount { get; set; }

    public int CourseCount { get; set; }

    public int StudentCount { get; set; }

    public int TeacherCount { get; set; }

    public int SelectionCount { get; set; }

    public int GradedCount { get; set; }

    public decimal AverageScore { get; set; }
}

/* ===================== 全局搜索读模型 ===================== */

/// <summary>全局搜索：学生命中行。</summary>
public sealed class SearchStudentRow
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? MajorName { get; set; }
}

/// <summary>全局搜索：课程命中行（含容量与已选人数）。</summary>
public sealed class SearchCourseRow
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public int? Capacity { get; set; }

    public int EnrolledCount { get; set; }
}

/// <summary>全局搜索：专业命中行。</summary>
public sealed class SearchMajorRow
{
    public string MajorID { get; set; } = string.Empty;

    public string MajorName { get; set; } = string.Empty;
}

/// <summary>全局搜索：账号命中行。</summary>
public sealed class SearchUserRow
{
    public long UserID { get; set; }

    public string LoginName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    public bool IsAvailable { get; set; }
}