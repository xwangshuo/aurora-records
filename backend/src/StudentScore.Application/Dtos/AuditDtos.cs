namespace StudentScore.Application.Dtos.Audit;

/// <summary>一条操作日志（审计）。</summary>
public sealed class AuditLogDto
{
    public long ID { get; set; }

    public DateTime CreatedAt { get; set; }

    public long? UserID { get; set; }

    public string LoginName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    public string Method { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;

    public int StatusCode { get; set; }

    public bool Success { get; set; }

    public string Ip { get; set; } = string.Empty;

    public int DurationMs { get; set; }
}

/// <summary>操作日志查询参数。</summary>
public sealed class AuditLogQuery
{
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public string? Keyword { get; set; }

    public bool? Success { get; set; }

    public DateTime? From { get; set; }

    public DateTime? To { get; set; }
}