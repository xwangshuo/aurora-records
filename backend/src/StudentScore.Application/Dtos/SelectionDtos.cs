using System.ComponentModel.DataAnnotations;

namespace StudentScore.Application.Dtos.Selections;

public sealed class SelectCourseRequest
{
    [Required(ErrorMessage = "请选择课程。")]
    public string CourseID { get; set; } = string.Empty;
}

public sealed class MySelectionDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public int? Mark { get; set; }

    public bool HasMark { get; set; }

    /// <summary>课程成绩状态；未锁定（Draft/Submitted）的成绩对学生按未出分展示。</summary>
    public string GradeStatus { get; set; } = string.Empty;

    public bool InPlan { get; set; }
}

public sealed class AvailableCourseDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public bool InPlan { get; set; }

    /// <summary>课程容量上限；null 表示不限容量。</summary>
    public int? Capacity { get; set; }

    /// <summary>当前已选人数。</summary>
    public int EnrolledCount { get; set; }

    /// <summary>剩余名额；不限容量时为 null。</summary>
    public int? Remaining { get; set; }

    /// <summary>是否已满员。</summary>
    public bool Full { get; set; }

    /// <summary>与已选课程的上课时间冲突说明；无冲突为 null。</summary>
    public string? Conflict { get; set; }

    /// <summary>是否因先修课程未通过而被禁止选课。</summary>
    public bool PrerequisiteBlocked { get; set; }

    /// <summary>先修未通过说明（含缺失的先修课程名称）；通过为 null。</summary>
    public string? PrerequisiteMessage { get; set; }
}

/// <summary>选课规则与当前状态（学生端展示）。</summary>
public sealed class SelectionRulesDto
{
    /// <summary>当前是否在选课时间窗口内（未配置窗口时为 true）。</summary>
    public bool WindowOpen { get; set; }

    /// <summary>是否配置了选课时间窗口。</summary>
    public bool WindowConfigured { get; set; }

    public DateTime? StartsAt { get; set; }

    public DateTime? EndsAt { get; set; }

    /// <summary>选课学分上限；null 表示不限制。</summary>
    public decimal? MaxCredits { get; set; }

    /// <summary>当前已选课程总学分。</summary>
    public decimal SelectedCredits { get; set; }

    /// <summary>剩余可选学分；未设上限时为 null。</summary>
    public decimal? RemainingCredits { get; set; }

    /// <summary>服务器当前时间。</summary>
    public DateTime ServerTime { get; set; }

    /// <summary>面向学生的规则说明。</summary>
    public string Message { get; set; } = string.Empty;
}