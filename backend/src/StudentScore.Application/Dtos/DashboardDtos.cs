namespace StudentScore.Application.Dtos.Dashboard;

public sealed class DashboardOverviewDto
{
    public int MajorCount { get; set; }

    public int CourseCount { get; set; }

    public int StudentCount { get; set; }

    public int TeacherCount { get; set; }

    public int SelectionCount { get; set; }

    public int GradedCount { get; set; }

    public decimal AverageScore { get; set; }
}

public sealed class NameValueDto
{
    public NameValueDto()
    {
    }

    public NameValueDto(string name, int value)
    {
        Name = name;
        Value = value;
    }

    public string Name { get; set; } = string.Empty;

    public int Value { get; set; }
}

public sealed class NameValueDecimalDto
{
    public NameValueDecimalDto()
    {
    }

    public NameValueDecimalDto(string name, decimal value)
    {
        Name = name;
        Value = value;
    }

    public string Name { get; set; } = string.Empty;

    public decimal Value { get; set; }
}

public sealed class DashboardChartsDto
{
    public List<NameValueDto> StudentsByMajor { get; set; } = [];

    public List<NameValueDto> SelectionsByCourse { get; set; } = [];

    public List<NameValueDecimalDto> AverageByMajor { get; set; } = [];

    public List<NameValueDto> ScoreDistribution { get; set; } = [];
}

public sealed class CourseAnalysisDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public decimal Average { get; set; }

    /// <summary>及格率（百分数，保留 2 位小数）。</summary>
    public decimal PassRate { get; set; }

    public int Max { get; set; }

    public int Min { get; set; }

    /// <summary>已出分人数。</summary>
    public int Total { get; set; }
}

/// <summary>
/// 首页学业洞察：优秀学生、学业预警、专业统计、待录成绩课程与学业状态分布。
/// 字段顺序与前端图表约定一致。
/// </summary>
public sealed class DashboardInsightsDto
{
    /// <summary>优秀学生 Top6（已出分 ≥ 3 门，按均分降序）。</summary>
    public List<TopStudentDto> TopStudents { get; set; } = [];

    /// <summary>学业预警名单（挂科 ≥ 1 门或均分 &lt; 60，且有成绩）。</summary>
    public List<AtRiskStudentDto> AtRiskStudents { get; set; } = [];

    /// <summary>专业统计（覆盖全部专业）。</summary>
    public List<MajorStatsDto> MajorStats { get; set; } = [];

    /// <summary>待录成绩课程（未出分人数 &gt; 0，按未出分人数降序）。</summary>
    public List<UngradedCourseDto> UngradedCourses { get; set; } = [];

    /// <summary>学业状态分布，名称固定为「优秀/良好/关注/高风险」。</summary>
    public List<NameValueDto> StandingSummary { get; set; } = [];
}

/// <summary>优秀学生行。</summary>
public sealed class TopStudentDto
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? MajorName { get; set; }

    public decimal AverageScore { get; set; }

    public int GradedCount { get; set; }
}

/// <summary>学业预警学生行。</summary>
public sealed class AtRiskStudentDto
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? MajorName { get; set; }

    public int FailedCount { get; set; }

    public decimal AverageScore { get; set; }

    /// <summary>学业状态枚举名，如 HighRisk。</summary>
    public string Standing { get; set; } = string.Empty;

    /// <summary>学业状态中文标签，如「高风险」。</summary>
    public string StandingLabel { get; set; } = string.Empty;
}

/// <summary>专业学业统计行。</summary>
public sealed class MajorStatsDto
{
    public string MajorID { get; set; } = string.Empty;

    public string MajorName { get; set; } = string.Empty;

    public int StudentCount { get; set; }

    public decimal AverageScore { get; set; }

    /// <summary>及格率，百分数保留两位小数。</summary>
    public decimal PassRate { get; set; }
}

/// <summary>待录成绩课程行。</summary>
public sealed class UngradedCourseDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int TotalCount { get; set; }

    public int GradedCount { get; set; }

    public int UngradedCount { get; set; }
}