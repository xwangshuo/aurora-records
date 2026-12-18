using System.ComponentModel.DataAnnotations;

namespace StudentScore.Application.Dtos.Auth;

public sealed class LoginRequest
{
    [Required(ErrorMessage = "请输入登录名。")]
    public string LoginName { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入密码。")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>登录/个人信息响应（与前端 LoginResponse 类型一致）。</summary>
public sealed class LoginResponse
{
    public string Token { get; set; } = string.Empty;

    public long UserId { get; set; }

    public string LoginName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    /// <summary>学生学号；教师、管理员为 null。</summary>
    public string? Sno { get; set; }
}

public sealed class ChangePasswordRequest
{
    [Required(ErrorMessage = "请输入原密码。")]
    public string OldPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入新密码。")]
    [MinLength(6, ErrorMessage = "新密码长度不能少于 6 位。")]
    public string NewPassword { get; set; } = string.Empty;
}