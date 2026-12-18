using System.Security.Claims;
using StudentScore.Application.Abstractions;

namespace StudentScore.Api.Infrastructure;

/// <summary>从当前 JWT 中读取登录人信息；业务层只依赖 ICurrentUser 接口。</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public bool IsAuthenticated =>
        accessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    public long? UserId =>
        long.TryParse(Find("uid"), out var userId) ? userId : null;

    public string? LoginName => Find("login");

    public string? Name => Find("name");

    public string RoleName => Find("role") ?? string.Empty;

    public string? Sno => Find("sno");

    private string? Find(string claimType) =>
        accessor.HttpContext?.User.FindFirstValue(claimType);
}