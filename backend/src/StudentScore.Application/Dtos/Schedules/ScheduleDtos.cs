namespace StudentScore.Application.Dtos.Schedules;

/// <summary>课程时间表中的一个时间段。</summary>
public sealed class ScheduleSlotDto
{
    public int ScheduleID { get; set; }

    public string CourseID { get; set; } = string.Empty;

    public int Weekday { get; set; }

    public int StartSection { get; set; }

    public int EndSection { get; set; }

    public string Classroom { get; set; } = string.Empty;

    public string WeekRange { get; set; } = string.Empty;
}

/// <summary>周课表：按当前登录角色返回不同范围的课程。</summary>
public sealed class TimetableDto
{
    /// <summary>当前角色：学生 / 教师 / 系统管理员。</summary>
    public string Role { get; set; } = string.Empty;

    public List<TimetableSlotDto> Slots { get; set; } = [];
}

public sealed class TimetableSlotDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public decimal? Credit { get; set; }

    public int Weekday { get; set; }

    public int StartSection { get; set; }

    public int EndSection { get; set; }

    public string Classroom { get; set; } = string.Empty;

    public string WeekRange { get; set; } = string.Empty;
}

/// <summary>某门课程的排课信息。</summary>
public sealed class CourseScheduleDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public List<ScheduleSlotDto> Slots { get; set; } = [];
}

/// <summary>保存某门课程排课的请求：整体覆盖，空数组表示清空排课。</summary>
public sealed class SaveCourseScheduleRequest
{
    public List<ScheduleSlotInput> Slots { get; set; } = [];
}

public sealed class ScheduleSlotInput
{
    public int Weekday { get; set; }

    public int StartSection { get; set; }

    public int EndSection { get; set; }

    public string Classroom { get; set; } = string.Empty;

    public string WeekRange { get; set; } = string.Empty;
}