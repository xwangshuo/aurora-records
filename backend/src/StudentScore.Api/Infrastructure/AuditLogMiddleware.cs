using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Api.Infrastructure;

/// <summary>
/// 写操作审计中间件：记录 /api 下所有 POST/PUT/DELETE/PATCH 请求的操作人、动作、结果、耗时与来源 IP。
/// 登录接口由 AuthController 自行记录，中间件不再重复落库。
/// </summary>
public sealed class AuditLogMiddleware(
    RequestDelegate next,
    ILogger<AuditLogMiddleware> logger,
    IServiceScopeFactory scopeFactory)
{
    private static readonly string[] AuditedMethods = ["POST", "PUT", "DELETE", "PATCH"];

    private static readonly (string Method, Regex Pattern, string Action)[] ActionRules =
    [
        ("POST", new Regex(@"^/api/major/?$", RegexOptions.IgnoreCase), "新增专业"),
        ("PUT", new Regex(@"^/api/major/.+", RegexOptions.IgnoreCase), "修改专业"),
        ("DELETE", new Regex(@"^/api/major/.+", RegexOptions.IgnoreCase), "删除专业"),

        ("POST", new Regex(@"^/api/student/?$", RegexOptions.IgnoreCase), "新增学生"),
        ("POST", new Regex(@"^/api/student/.+/reset-password$", RegexOptions.IgnoreCase), "重置学生密码"),
        ("PUT", new Regex(@"^/api/student/.+", RegexOptions.IgnoreCase), "修改学生"),
        ("DELETE", new Regex(@"^/api/student/.+", RegexOptions.IgnoreCase), "删除学生"),

        ("POST", new Regex(@"^/api/course/?$", RegexOptions.IgnoreCase), "新增课程"),
        ("PUT", new Regex(@"^/api/course/.+", RegexOptions.IgnoreCase), "修改课程"),
        ("DELETE", new Regex(@"^/api/course/.+", RegexOptions.IgnoreCase), "删除课程"),

        ("PUT", new Regex(@"^/api/schedule/course/.+", RegexOptions.IgnoreCase), "保存排课"),

        ("POST", new Regex(@"^/api/course-selection/?$", RegexOptions.IgnoreCase), "学生选课"),
        ("DELETE", new Regex(@"^/api/course-selection/.+", RegexOptions.IgnoreCase), "学生退选"),

        ("POST", new Regex(@"^/api/mark/save/?$", RegexOptions.IgnoreCase), "保存成绩"),
        ("POST", new Regex(@"^/api/mark/roster/import", RegexOptions.IgnoreCase), "导入成绩花名册"),

        ("POST", new Regex(@"^/api/training-plan/add-course", RegexOptions.IgnoreCase), "培养计划加课"),
        ("DELETE", new Regex(@"^/api/training-plan/course", RegexOptions.IgnoreCase), "培养计划移课"),

        ("POST", new Regex(@"^/api/user/teacher", RegexOptions.IgnoreCase), "新增教师账号"),
        ("PUT", new Regex(@"^/api/user/teacher", RegexOptions.IgnoreCase), "修改教师账号"),
        ("POST", new Regex(@"^/api/user/admin", RegexOptions.IgnoreCase), "新增管理员账号"),
        ("PUT", new Regex(@"^/api/user/admin", RegexOptions.IgnoreCase), "修改管理员账号"),
        ("DELETE", new Regex(@"^/api/user/.+", RegexOptions.IgnoreCase), "删除账号"),
        ("POST", new Regex(@"^/api/user/.+/reset-password$", RegexOptions.IgnoreCase), "重置账号密码"),
        ("POST", new Regex(@"^/api/user/.+/toggle-available$", RegexOptions.IgnoreCase), "启停账号"),

        ("POST", new Regex(@"^/api/announcement/?$", RegexOptions.IgnoreCase), "新建公告"),
        ("PUT", new Regex(@"^/api/announcement/.+", RegexOptions.IgnoreCase), "编辑公告"),
        ("POST", new Regex(@"^/api/announcement/.+/publish$", RegexOptions.IgnoreCase), "发布公告"),
        ("POST", new Regex(@"^/api/announcement/.+/withdraw$", RegexOptions.IgnoreCase), "撤回公告"),
        ("DELETE", new Regex(@"^/api/announcement/.+", RegexOptions.IgnoreCase), "删除公告"),

        ("POST", new Regex(@"^/api/auth/change-password$", RegexOptions.IgnoreCase), "修改密码"),
        ("PUT", new Regex(@"^/api/settings/?$", RegexOptions.IgnoreCase), "保存教务设置"),
    ];

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var method = context.Request.Method;

        if (!path.StartsWith("/api", StringComparison.OrdinalIgnoreCase)
            || !AuditedMethods.Contains(method, StringComparer.OrdinalIgnoreCase)
            || path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        var log = await BuildLogAsync(context, method, path);

        try
        {
            await next(context);
            stopwatch.Stop();
            log.StatusCode = context.Response.StatusCode;
            log.Success = context.Response.StatusCode < 400;
            log.DurationMs = (int)stopwatch.ElapsedMilliseconds;
            await WriteAsync(log);
        }
        catch (BusinessException ex)
        {
            stopwatch.Stop();
            log.StatusCode = ex.StatusCode;
            log.Success = false;
            log.DurationMs = (int)stopwatch.ElapsedMilliseconds;
            if (string.IsNullOrEmpty(log.Detail))
            {
                log.Detail = ex.Message;
            }

            await WriteAsync(log);
            throw;
        }
        catch (Exception)
        {
            stopwatch.Stop();
            log.StatusCode = StatusCodes.Status500InternalServerError;
            log.Success = false;
            log.DurationMs = (int)stopwatch.ElapsedMilliseconds;
            await WriteAsync(log);
            throw;
        }
    }

    private async Task<AuditLog> BuildLogAsync(HttpContext context, string method, string path)
    {
        var user = context.User;
        var log = new AuditLog
        {
            Method = method,
            Path = path,
            Action = ResolveAction(method, path),
            Detail = await ReadDetailAsync(context, path),
            Ip = ResolveIp(context),
        };

        if (long.TryParse(user.FindFirst("uid")?.Value, out var userId))
        {
            log.UserID = userId;
        }

        log.LoginName = user.FindFirst("login")?.Value ?? string.Empty;
        log.Name = user.FindFirst("name")?.Value ?? string.Empty;
        log.RoleName = user.FindFirst("role")?.Value ?? string.Empty;
        return log;
    }

    private static string ResolveAction(string method, string path)
    {
        foreach (var (ruleMethod, pattern, action) in ActionRules)
        {
            if (string.Equals(ruleMethod, method, StringComparison.OrdinalIgnoreCase) && pattern.IsMatch(path))
            {
                return action;
            }
        }

        return $"{method} {path}";
    }

    private async Task<string> ReadDetailAsync(HttpContext context, string path)
    {
        var length = context.Request.ContentLength;
        if (length is null or < 1 or > 4096 || !IsDetailAllowed(path))
        {
            return string.Empty;
        }

        try
        {
            context.Request.EnableBuffering();
            using var reader = new StreamReader(context.Request.Body, leaveOpen: true);
            var body = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;

            var detail = body?.Trim() ?? string.Empty;
            return detail.Length > 280 ? detail[..280] : detail;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "读取请求体写入审计详情失败：{Path}", path);
            return string.Empty;
        }
    }

    private static bool IsDetailAllowed(string path)
    {
        // 注意先判断更长前缀，避免 /api/course-selection 被 /api/course 前缀抢先命中。
        if (path.StartsWith("/api/course-selection", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.StartsWith("/api/mark/save", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.StartsWith("/api/announcement", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.StartsWith("/api/settings", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.StartsWith("/api/schedule/course", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.StartsWith("/api/major", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.StartsWith("/api/course", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.StartsWith("/api/training-plan", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static string ResolveIp(HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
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

    private async Task WriteAsync(AuditLog log)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var audit = scope.ServiceProvider.GetRequiredService<AuditService>();
            await audit.RecordAsync(log);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "写入操作审计日志失败：{Method} {Path}", log.Method, log.Path);
        }
    }
}
