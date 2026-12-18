using StudentScore.Application.Dtos.Dashboard;

namespace StudentScore.Application.Dtos.Marks;

/// <summary>
/// 课程成绩花名册导出数据：课程信息 + 名单行。
/// 花名册包含全部选课学生（含尚未出分的学生），状态列区分「未出分/不及格/及格」。
/// </summary>
public sealed class RosterExportDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    /// <summary>课程学分（所有名单行共用）。</summary>
    public decimal? Credit { get; set; }

    public List<RosterRowDto> Rows { get; set; } = [];
}

/// <summary>花名册中的一行学生成绩。</summary>
public sealed class RosterRowDto
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public string? MajorName { get; set; }

    public int? Mark { get; set; }

    /// <summary>5 分制绩点；未出分时为 null。</summary>
    public decimal? GradePoint { get; set; }

    /// <summary>状态文本：未出分/不及格/及格。</summary>
    public string Status { get; set; } = string.Empty;
}

/// <summary>
/// 从 xlsx 读取到的一行原始数据。Mark 为 null 时由 RawMark 判定是「空单元格」还是「非法成绩」。
/// </summary>
public sealed class RosterImportRow
{
    /// <summary>Excel 中的实际行号（用于错误提示）。</summary>
    public int RowNumber { get; set; }

    public string Sno { get; set; } = string.Empty;

    /// <summary>解析出的整数成绩；无法解析为整数时为 null（范围校验由应用服务完成）。</summary>
    public int? Mark { get; set; }

    /// <summary>成绩单元格的原始文本；空单元格时为空字符串。</summary>
    public string RawMark { get; set; } = string.Empty;
}

/// <summary>花名册导入结果。</summary>
public sealed class RosterImportResultDto
{
    /// <summary>读取到的数据行数（不含表头与空行）。</summary>
    public int TotalRows { get; set; }

    /// <summary>成功写入的成绩条数。</summary>
    public int Updated { get; set; }

    /// <summary>因成绩为空而跳过的行数。</summary>
    public int Skipped { get; set; }

    /// <summary>错误明细（最多 20 条，其余用一条汇总说明）。</summary>
    public List<string> Errors { get; set; } = [];
}

/// <summary>单门课程成绩统计。</summary>
public sealed class CourseStatsDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int TotalCount { get; set; }

    public int GradedCount { get; set; }

    public int UngradedCount { get; set; }

    public decimal AverageScore { get; set; }

    /// <summary>及格率，百分数保留两位小数。</summary>
    public decimal PassRate { get; set; }

    public int MaxScore { get; set; }

    public int MinScore { get; set; }

    /// <summary>分数段分布，名称固定为「90-100」「80-89」「70-79」「60-69」「不及格」。</summary>
    public List<NameValueDto> Bands { get; set; } = [];
}