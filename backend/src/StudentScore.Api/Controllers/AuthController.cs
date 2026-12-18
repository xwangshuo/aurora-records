using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Auth;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Api.Controllers;

/// <summary>登录、个人信息与修改密码。</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth, AuditService audit) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ApiResult> Login([FromBody] LoginRequest request)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await auth.LoginAsync(request);
            stopwatch.Stop();
            await RecordLoginAsync(
                200,
                true,
                result.UserId,
                result.LoginName,
                result.Name,
                result.RoleName,
                $"登录名: {request.LoginName?.Trim()}",
                (int)stopwatch.ElapsedMilliseconds);
            return ApiResult.Ok(result, "登录成功");
        }
        catch (BusinessException ex)
        {
            stopwatch.Stop();
            await RecordLoginAsync(
                ex.StatusCode,
                false,
                null,
                request.LoginName?.Trim() ?? string.Empty,
                string.Empty,
                string.Empty,
                $"登录失败：{ex.Message}",
                (int)stopwatch.ElapsedMilliseconds);
            throw;
        }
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

    private async Task RecordLoginAsync(
        int statusCode,
        bool success,
        long? userId,
        string loginName,
        string name,
        string roleName,
        string detail,
        int durationMs)
    {
        try
        {
            await audit.RecordAsync(new AuditLog
            {
                Method = "POST",
                Path = "/api/auth/login",
                Action = "用户登录",
                Detail = detail,
                UserID = userId,
                LoginName = loginName,
                Name = name,
                RoleName = roleName,
                StatusCode = statusCode,
                Success = success,
                Ip = ResolveIp(),
                DurationMs = durationMs,
            });
        }
        catch (Exception ex)
        {
            // 审计写入失败不影响登录主流程。
            Console.Error.WriteLine($"[audit] 登录审计写入失败：{ex.Message}");
        }
    }

    private string ResolveIp()
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        if (ip == "::1")
        {
            ip = "127.0.0.1";
        }

        const string ipv6Prefix = "::ffff:";
        if (ip.StartsWith(ipv6Prefix, StringComparison.OrdinalIgnoreCase))
        {
            ip = ip[ipv6Prefix.Length..];
        }

        return ip.Length > 45 ? ip[..45] : ip;
    }
}
