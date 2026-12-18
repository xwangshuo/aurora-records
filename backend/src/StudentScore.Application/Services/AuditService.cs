using StudentScore.Application.Dtos.Audit;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>操作日志（审计）服务：记录写操作与登录，按条件分页查询。</summary>
public sealed class AuditService(IAuditLogRepository logs)
{
    private const int MaxDetailLength = 300;

    /// <summary>记录一条审计日志；必要字段为空时跳过不写。</summary>
    public async Task RecordAsync(AuditLog log)
    {
        if (log.CreatedAt == default)
        {
            log.CreatedAt = DateTime.Now;
        }

        log.LoginName ??= string.Empty;
        log.Name ??= string.Empty;
        log.RoleName ??= string.Empty;
        log.Method ??= string.Empty;
        log.Path ??= string.Empty;
        log.Action ??= string.Empty;
        log.Detail ??= string.Empty;

        if (log.Detail.Length > MaxDetailLength)
        {
            log.Detail = log.Detail[..(MaxDetailLength - 1)] + "…";
        }

        if (string.IsNullOrWhiteSpace(log.Method)
            || string.IsNullOrWhiteSpace(log.Path)
            || string.IsNullOrWhiteSpace(log.Action))
        {
            return;
        }

        await logs.AddAsync(log);
    }

    /// <summary>分页查询操作日志；时间区间非法时抛 <see cref="BusinessException"/>。</summary>
    public async Task<(int Total, List<AuditLogDto> Items)> QueryAsync(AuditLogQuery query)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? 20 : Math.Min(100, query.PageSize);

        if (query.From.HasValue && query.To.HasValue && query.From.Value > query.To.Value)
        {
            throw new BusinessException("开始时间不能晚于结束时间。");
        }

        var (total, items) = await logs.GetPagedAsync(
            query.Keyword, query.Success, query.From, query.To, page, pageSize);

        var dtos = items.Select(log => new AuditLogDto
        {
            ID = log.LogID,
            CreatedAt = log.CreatedAt,
            UserID = log.UserID,
            LoginName = log.LoginName,
            Name = log.Name,
            RoleName = log.RoleName,
            Method = log.Method,
            Path = log.Path,
            Action = log.Action,
            Detail = log.Detail,
            StatusCode = log.StatusCode,
            Success = log.Success,
            Ip = log.Ip,
            DurationMs = log.DurationMs,
        }).ToList();

        return (total, dtos);
    }
}
