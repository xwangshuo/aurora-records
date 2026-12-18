using System.ComponentModel.DataAnnotations;

namespace StudentScore.Application.Dtos.Courses;

public sealed class CreateCourseRequest
{
    /// <summary>课程编号；为空时由后端按 8 位流水号自动生成。</summary>
    public string? CourseID { get; set; }

    [Required(ErrorMessage = "请输入课程名称。")]
    [MaxLength(50, ErrorMessage = "课程名称不能超过 50 个字符。")]
    public string CourseName { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入学时。")]
    [Range(1, 1000, ErrorMessage = "学时必须在 1~1000 之间。")]
    public int? Hours { get; set; }

    [Required(ErrorMessage = "请输入学分。")]
    [Range(0, 100, ErrorMessage = "学分必须在 0~100 之间。")]
    public decimal? Credit { get; set; }

    /// <summary>课程容量上限；null 表示不限容量。</summary>
    [Range(1, 1000, ErrorMessage = "课程容量必须在 1~1000 之间，留空表示不限。")]
    public int? Capacity { get; set; }

    /// <summary>任课教师用户编号列表；不传（null）表示不改动任课关系，空数组表示清空。</summary>
    public List<long>? TeacherIds { get; set; }
}

public sealed class UpdateCourseRequest
{
    [Required(ErrorMessage = "请输入课程名称。")]
    [MaxLength(50, ErrorMessage = "课程名称不能超过 50 个字符。")]
    public string CourseName { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入学时。")]
    [Range(1, 1000, ErrorMessage = "学时必须在 1~1000 之间。")]
    public int? Hours { get; set; }

    [Required(ErrorMessage = "请输入学分。")]
    [Range(0, 100, ErrorMessage = "学分必须在 0~100 之间。")]
    public decimal? Credit { get; set; }

    /// <summary>课程容量上限；null 表示不限容量。</summary>
    [Range(1, 1000, ErrorMessage = "课程容量必须在 1~1000 之间，留空表示不限。")]
    public int? Capacity { get; set; }

    /// <summary>任课教师用户编号列表；不传（null）表示不改动任课关系，空数组表示清空。</summary>
    public List<long>? TeacherIds { get; set; }
}

public sealed class CourseDto
{
    public string CourseID { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public int? Hours { get; set; }

    public decimal? Credit { get; set; }

    /// <summary>课程容量上限；null 表示不限容量。</summary>
    public int? Capacity { get; set; }

    /// <summary>成绩流程状态：Draft 草稿 / Submitted 待审核 / Locked 已锁定。</summary>
    public string GradeStatus { get; set; } = "Draft";

    /// <summary>任课教师列表。</summary>
    public List<CourseTeacherDto> Teachers { get; set; } = [];
}

/// <summary>课程任课教师简要信息。</summary>
public sealed class CourseTeacherDto
{
    public long UserID { get; set; }

    public string LoginName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}