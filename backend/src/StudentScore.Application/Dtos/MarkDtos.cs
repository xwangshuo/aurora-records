using System.ComponentModel.DataAnnotations;

namespace StudentScore.Application.Dtos.Marks;

public sealed class MarkCourseDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int TotalCount { get; set; }

    public int GradedCount { get; set; }
}

public sealed class MarkEntryDto
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public string? MajorName { get; set; }

    public int? Mark { get; set; }
}

public sealed class SaveMarksRequest
{
    [Required(ErrorMessage = "请选择课程。")]
    public string CourseID { get; set; } = string.Empty;

    [Required(ErrorMessage = "没有需要保存的成绩。")]
    [MinLength(1, ErrorMessage = "没有需要保存的成绩。")]
    public List<SaveMarkItem> Items { get; set; } = [];
}

public sealed class SaveMarkItem
{
    [Required(ErrorMessage = "学号不能为空。")]
    public string Sno { get; set; } = string.Empty;

    public int? Mark { get; set; }
}

public sealed class TranscriptStudentDto
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public string MajorName { get; set; } = string.Empty;
}

public sealed class TranscriptItemDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public int? Mark { get; set; }

    /// <summary>5 分制绩点；未出分时为 null。</summary>
    public decimal? GradePoint { get; set; }
}

public sealed class TranscriptDto
{
    public TranscriptStudentDto Student { get; set; } = new();

    public List<TranscriptItemDto> Items { get; set; } = [];

    public decimal TotalCredit { get; set; }

    /// <summary>已获得学分（仅统计及格课程）。</summary>
    public decimal EarnedCredit { get; set; }

    public decimal AverageScore { get; set; }

    public decimal AverageGradePoint { get; set; }
}