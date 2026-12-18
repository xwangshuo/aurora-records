using System.Text;
using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>教务公告仓储实现（参数化 SQL，防止 LIKE 通配符注入）。</summary>
public sealed class AnnouncementRepository(ISqlSugarClient db) : IAnnouncementRepository
{
    private const string Columns =
        "AnnouncementID, Title, Category, TargetRole, Content, IsPinned, Status, PublisherID, PublisherName, PublishedAt, CreatedAt, UpdatedAt";

    public async Task<(int Total, IReadOnlyList<Announcement> Items)> GetVisiblePagedAsync(
        string? keyword, string? category, string visibleRole, int page, int pageSize)
    {
        var where = new StringBuilder(" WHERE Status = N'Published' AND (TargetRole IS NULL OR TargetRole = @role)");
        var parameters = new List<SugarParameter> { new("@role", visibleRole) };

        AppendKeywordAndCategory(where, parameters, keyword, category);
        return await QueryPagedAsync(
            where.ToString(),
            parameters,
            " ORDER BY IsPinned DESC, PublishedAt DESC, AnnouncementID DESC",
            page,
            pageSize);
    }

    public async Task<(int Total, IReadOnlyList<Announcement> Items)> GetManagePagedAsync(
        string? keyword, string? category, string? status, int page, int pageSize)
    {
        var where = new StringBuilder(" WHERE 1 = 1");
        var parameters = new List<SugarParameter>();

        AppendKeywordAndCategory(where, parameters, keyword, category);

        if (!string.IsNullOrWhiteSpace(status))
        {
            where.Append(" AND Status = @status");
            parameters.Add(new SugarParameter("@status", status.Trim()));
        }

        return await QueryPagedAsync(
            where.ToString(),
            parameters,
            " ORDER BY IsPinned DESC, COALESCE(PublishedAt, UpdatedAt) DESC, AnnouncementID DESC",
            page,
            pageSize);
    }

    public async Task<IReadOnlyList<Announcement>> GetLatestVisibleAsync(string visibleRole, int limit)
    {
        var sql = $"""
            SELECT TOP (@limit) {Columns}
            FROM dbo.Announcement
            WHERE Status = N'Published' AND (TargetRole IS NULL OR TargetRole = @role)
            ORDER BY IsPinned DESC, PublishedAt DESC, AnnouncementID DESC;
            """;
        return await db.Ado.SqlQueryAsync<Announcement>(
            sql,
            new SugarParameter("@limit", limit),
            new SugarParameter("@role", visibleRole));
    }

    public async Task<IReadOnlyList<Announcement>> SearchVisibleAsync(
        string keyword, string visibleRole, int max)
    {
        var sql = $"""
            SELECT TOP (@max) {Columns}
            FROM dbo.Announcement
            WHERE Status = N'Published'
              AND (TargetRole IS NULL OR TargetRole = @role)
              AND (Title LIKE @kw ESCAPE '\' OR Category LIKE @kw ESCAPE '\')
            ORDER BY IsPinned DESC, PublishedAt DESC, AnnouncementID DESC;
            """;
        return await db.Ado.SqlQueryAsync<Announcement>(
            sql,
            new SugarParameter("@max", max),
            new SugarParameter("@role", visibleRole),
            new SugarParameter("@kw", LikePattern(keyword)));
    }

    public async Task<IReadOnlyList<Announcement>> SearchAllAsync(string keyword, int max)
    {
        var sql = $"""
            SELECT TOP (@max) {Columns}
            FROM dbo.Announcement
            WHERE Title LIKE @kw ESCAPE '\' OR Category LIKE @kw ESCAPE '\'
            ORDER BY IsPinned DESC, COALESCE(PublishedAt, UpdatedAt) DESC, AnnouncementID DESC;
            """;
        return await db.Ado.SqlQueryAsync<Announcement>(
            sql,
            new SugarParameter("@max", max),
            new SugarParameter("@kw", LikePattern(keyword)));
    }

    public async Task<Announcement?> GetByIdAsync(long id)
    {
        var sql = $"SELECT {Columns} FROM dbo.Announcement WHERE AnnouncementID = @id;";
        var rows = await db.Ado.SqlQueryAsync<Announcement>(sql, new SugarParameter("@id", id));
        return rows.FirstOrDefault();
    }

    public async Task<long> AddAsync(Announcement entity) =>
        await db.Insertable(entity).ExecuteReturnBigIdentityAsync();

    public async Task UpdateAsync(Announcement entity) =>
        await db.Updateable(entity).ExecuteCommandAsync();

    public async Task DeleteAsync(long id) =>
        await db.Deleteable<Announcement>().Where(a => a.AnnouncementID == id).ExecuteCommandAsync();

    private async Task<(int Total, IReadOnlyList<Announcement> Items)> QueryPagedAsync(
        string where, List<SugarParameter> parameters, string orderBy, int page, int pageSize)
    {
        var countSql = "SELECT COUNT(1) FROM dbo.Announcement" + where;
        var countParams = parameters.Select(p => new SugarParameter(p.ParameterName, p.Value)).ToArray();
        var scalar = await db.Ado.GetScalarAsync(countSql, countParams);
        var total = scalar is null or DBNull ? 0 : Convert.ToInt32(scalar);

        var pageSql = $"""
            SELECT {Columns}
            FROM dbo.Announcement
            {where}
            {orderBy}
            OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY;
            """;
        var pageParams = parameters.Select(p => new SugarParameter(p.ParameterName, p.Value)).ToList();
        pageParams.Add(new SugarParameter("@offset", (page - 1) * pageSize));
        pageParams.Add(new SugarParameter("@size", pageSize));

        var items = await db.Ado.SqlQueryAsync<Announcement>(pageSql, pageParams.ToArray());
        return (total, items);
    }

    private static void AppendKeywordAndCategory(
        StringBuilder where, List<SugarParameter> parameters, string? keyword, string? category)
    {
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            where.Append(" AND (Title LIKE @kw ESCAPE '\\' OR Category LIKE @kw ESCAPE '\\')");
            parameters.Add(new SugarParameter("@kw", LikePattern(keyword)));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            where.Append(" AND Category = @category");
            parameters.Add(new SugarParameter("@category", category.Trim()));
        }
    }

    /// <summary>转义 LIKE 通配符并包裹 %，配合 ESCAPE '\' 使用。</summary>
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