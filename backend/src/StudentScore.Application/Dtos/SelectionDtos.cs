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

    public bool InPlan { get; set; }
}

public sealed class AvailableCourseDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public bool InPlan { get; set; }
}