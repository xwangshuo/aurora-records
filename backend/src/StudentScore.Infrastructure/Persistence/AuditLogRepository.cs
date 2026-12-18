using System.Text;
using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>操作日志仓储实现（参数化 SQL，时间倒序分页）。</summary>
public sealed class AuditLogRepository(ISqlSugarClient db) : IAuditLogRepository
{
    private const string Columns =
        "LogID, CreatedAt, UserID, LoginName, [Name], RoleName, Method, Path, Action, Detail, StatusCode, Success, Ip, DurationMs";

    public async Task<(int Total, IReadOnlyList<AuditLog> Items)> GetPagedAsync(
        string? keyword, bool? success, DateTime? from, DateTime? to, int page, int pageSize)
    {
        var where = new StringBuilder(" WHERE 1 = 1");
        var parameters = new List<SugarParameter>();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var pattern = LikePattern(keyword);
            where.Append(
                " AND (LoginName LIKE @kw ESCAPE '\\' OR [Name] LIKE @kw ESCAPE '\\' OR Action LIKE @kw ESCAPE '\\'"
                + " OR Path LIKE @kw ESCAPE '\\' OR Detail LIKE @kw ESCAPE '\\')");
            parameters.Add(new SugarParameter("@kw", pattern));
        }

        if (success.HasValue)
        {
            where.Append(" AND Success = @success");
            parameters.Add(new SugarParameter("@success", success.Value));
        }

        if (from.HasValue)
        {
            where.Append(" AND CreatedAt >= @from");
            parameters.Add(new SugarParameter("@from", from.Value));
        }

        if (to.HasValue)
        {
            where.Append(" AND CreatedAt <= @to");
            parameters.Add(new SugarParameter("@to", to.Value));
        }

        var countParams = parameters.Select(p => new SugarParameter(p.ParameterName, p.Value)).ToArray();
        var scalar = await db.Ado.GetScalarAsync("SELECT COUNT(1) FROM dbo.AuditLog" + where, countParams);
        var total = scalar is null or DBNull ? 0 : Convert.ToInt32(scalar);

        var pageSql = $"""
            SELECT {Columns}
            FROM dbo.AuditLog
            {where}
            ORDER BY CreatedAt DESC, LogID DESC
            OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY;
            """;
        var pageParams = parameters.Select(p => new SugarParameter(p.ParameterName, p.Value)).ToList();
        pageParams.Add(new SugarParameter("@offset", (page - 1) * pageSize));
        pageParams.Add(new SugarParameter("@size", pageSize));

        var items = await db.Ado.SqlQueryAsync<AuditLog>(pageSql, pageParams.ToArray());
        return (total, items);
    }

    public async Task AddAsync(AuditLog log) =>
        await db.Insertable(log).ExecuteCommandAsync();

    private static string LikePattern(string keyword)
    {
        var escaped = keyword.Trim()
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_")
            .Replace("[", "\\[")
            .Replace("]", "\\]");
        return $"%{escaped}%";
    }
}