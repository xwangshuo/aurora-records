using StudentScore.Domain.Entities;

namespace StudentScore.Domain.Repositories;

/// <summary>操作日志（审计）仓储接口。</summary>
public interface IAuditLogRepository
{
    /// <summary>分页查询：keyword 匹配登录名/姓名/操作/路径/详情；from/to 为闭区间时间过滤；按时间倒序。</summary>
    Task<(int Total, IReadOnlyList<AuditLog> Items)> GetPagedAsync(
        string? keyword, bool? success, DateTime? from, DateTime? to, int page, int pageSize);

    Task AddAsync(AuditLog log);
}