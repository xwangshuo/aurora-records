using System.ComponentModel.DataAnnotations;

namespace StudentScore.Application.Dtos.Users;

public sealed class UserItemDto
{
    public long UserID { get; set; }

    public string LoginName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    public bool IsAvailable { get; set; }
}

public sealed class CreateTeacherRequest
{
    [Required(ErrorMessage = "请输入工号。")]
    [RegularExpression(@"^\d{4}$", ErrorMessage = "工号必须为 4 位数字。")]
    public string LoginName { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入姓名。")]
    [MaxLength(50, ErrorMessage = "姓名不能超过 50 个字符。")]
    public string Name { get; set; } = string.Empty;

    /// <summary>初始密码；为空时默认「工号@123」。</summary>
    public string? Password { get; set; }

    public bool IsAvailable { get; set; } = true;
}

public sealed class UpdateTeacherRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "用户标识无效。")]
    public long UserID { get; set; }

    [Required(ErrorMessage = "请输入工号。")]
    [RegularExpression(@"^\d{4}$", ErrorMessage = "工号必须为 4 位数字。")]
    public string LoginName { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入姓名。")]
    [MaxLength(50, ErrorMessage = "姓名不能超过 50 个字符。")]
    public string Name { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;
}

public sealed class CreateAdminRequest
{
    [Required(ErrorMessage = "请输入登录名。")]
    [MinLength(3, ErrorMessage = "登录名长度不能少于 3 位。")]
    [MaxLength(50, ErrorMessage = "登录名不能超过 50 个字符。")]
    public string LoginName { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入姓名。")]
    [MaxLength(50, ErrorMessage = "姓名不能超过 50 个字符。")]
    public string Name { get; set; } = string.Empty;

    /// <summary>初始密码；为空时默认「登录名@123」。</summary>
    public string? Password { get; set; }

    public bool IsAvailable { get; set; } = true;
}

public sealed class UpdateAdminRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "用户标识无效。")]
    public long UserID { get; set; }

    [Required(ErrorMessage = "请输入登录名。")]
    [MinLength(3, ErrorMessage = "登录名长度不能少于 3 位。")]
    [MaxLength(50, ErrorMessage = "登录名不能超过 50 个字符。")]
    public string LoginName { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入姓名。")]
    [MaxLength(50, ErrorMessage = "姓名不能超过 50 个字符。")]
    public string Name { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;
}

public sealed class ResetUserPasswordRequest
{
    /// <summary>新密码；为空时重置为「登录名@123」。</summary>
    public string? NewPassword { get; set; }
}