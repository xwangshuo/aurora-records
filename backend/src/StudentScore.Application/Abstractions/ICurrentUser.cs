namespace StudentScore.Application.Abstractions;

/// <summary>当前请求用户上下文，由 API 层基于 JWT 声明实现。</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    long? UserId { get; }

    string? LoginName { get; }

    string? Name { get; }

    string RoleName { get; }

    /// <summary>学生身份对应的学号；非学生为 null。</summary>
    string? Sno { get; }
}