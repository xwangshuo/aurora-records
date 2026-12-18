using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Auth;
using StudentScore.Application.Services;

namespace StudentScore.Api.Controllers;

/// <summary>登录、个人信息与修改密码。</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ApiResult> Login([FromBody] LoginRequest request)
    {
        var result = await auth.LoginAsync(request);
        return ApiResult.Ok(result, "登录成功");
    }

    [HttpGet("profile")]
    [Authorize]
    public async Task<ApiResult> Profile()
    {
        var result = await auth.GetProfileAsync();
        return ApiResult.Ok(result);
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<ApiResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        await auth.ChangePasswordAsync(request);
        return ApiResult.Ok(message: "密码修改成功，请重新登录。");
    }
}