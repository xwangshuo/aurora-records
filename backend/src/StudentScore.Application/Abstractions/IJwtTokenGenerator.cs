using StudentScore.Application.Dtos.Auth;

namespace StudentScore.Application.Abstractions;

/// <summary>JWT 令牌生成器。</summary>
public interface IJwtTokenGenerator
{
    string GenerateToken(LoginResponse user);
}