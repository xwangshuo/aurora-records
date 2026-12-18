using System.ComponentModel.DataAnnotations;

namespace StudentScore.Application.Dtos.Training;

public sealed class AddTrainingCourseRequest
{
    [Required(ErrorMessage = "请选择专业。")]
    public string MajorID { get; set; } = string.Empty;

    [Required(ErrorMessage = "请选择要添加的课程。")]
    [MinLength(1, ErrorMessage = "请至少选择一门课程。")]
    public List<string> CourseIDs { get; set; } = [];
}

public sealed class TrainingPlanCourseDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    public int StudentCount { get; set; }
}

public sealed class TrainingPlanStudentDto
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public string? MajorName { get; set; }

    public int? Mark { get; set; }
}