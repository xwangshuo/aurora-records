using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Auth;
using StudentScore.Application.Security;

namespace StudentScore.Infrastructure.Security;

/// <summary>JWT 生成器：签发包含角色与学号的令牌，由 API 层负责校验。</summary>
public sealed class JwtTokenGenerator(JwtOptions options) : IJwtTokenGenerator
{
    public string GenerateToken(LoginResponse user)
    {
        var claims = new List<Claim>
        {
            new("uid", user.UserId.ToString()),
            new("login", user.LoginName),
            new("name", user.Name),
            new("role", user.RoleName),
        };

        if (!string.IsNullOrWhiteSpace(user.Sno))
        {
            claims.Add(new Claim("sno", user.Sno));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(options.ExpireHours),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}