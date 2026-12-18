using System.ComponentModel.DataAnnotations;
using StudentScore.Application.Common;

namespace StudentScore.Application.Dtos.Students;

public sealed class StudentQuery : PageQuery
{
    public string? MajorID { get; set; }

    public string? Gender { get; set; }
}

public sealed class CreateStudentRequest
{
    [Required(ErrorMessage = "请输入学号。")]
    [RegularExpression(@"^\d{7}$", ErrorMessage = "学号必须为 7 位数字。")]
    public string Sno { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入姓名。")]
    [MaxLength(50, ErrorMessage = "姓名不能超过 50 个字符。")]
    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public DateTime? Birthday { get; set; }

    [Required(ErrorMessage = "请选择所属专业。")]
    public string MajorID { get; set; } = string.Empty;

    /// <summary>是否同时创建学生登录账号（登录名 = 学号）。</summary>
    public bool CreateAccount { get; set; }

    /// <summary>初始密码；为空时默认「学号@123」。</summary>
    public string? Password { get; set; }
}

public sealed class UpdateStudentRequest
{
    [Required(ErrorMessage = "请输入姓名。")]
    [MaxLength(50, ErrorMessage = "姓名不能超过 50 个字符。")]
    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public DateTime? Birthday { get; set; }

    [Required(ErrorMessage = "请选择所属专业。")]
    public string MajorID { get; set; } = string.Empty;
}

public sealed class ResetPasswordRequest
{
    /// <summary>新密码；为空时重置为「学号@123」。</summary>
    public string? NewPassword { get; set; }
}

public sealed class StudentDto
{
    public string Sno { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Gender { get; set; }

    public DateTime? Birthday { get; set; }

    public string MajorID { get; set; } = string.Empty;

    public string MajorName { get; set; } = string.Empty;

    public bool HasAccount { get; set; }

    public int MarkCount { get; set; }
}