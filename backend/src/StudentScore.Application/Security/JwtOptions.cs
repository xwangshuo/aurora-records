namespace StudentScore.Application.Security;

/// <summary>JWT 配置项，对应 appsettings.json 的 Jwt 节点。</summary>
public sealed class JwtOptions
{
    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = "StudentScore";

    public string Audience { get; set; } = "StudentScoreClient";

    /// <summary>令牌有效期（小时）。</summary>
    public int ExpireHours { get; set; } = 8;
}