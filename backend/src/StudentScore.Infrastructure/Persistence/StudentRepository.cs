using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>学生仓储实现。</summary>
public sealed class StudentRepository(ISqlSugarClient db) : IStudentRepository
{
    private const string SelectStudentSql = """
        SELECT s.Sno, s.Name, s.Gender, s.Birthday, s.MajorID, m.MajorName,
               CAST(CASE WHEN u.UserID IS NULL THEN 0 ELSE 1 END AS bit) AS HasAccount,
               (SELECT COUNT(1) FROM Mark k WHERE k.Sno = s.Sno) AS MarkCount
        FROM Student s
        LEFT JOIN Major m ON m.MajorID = s.MajorID
        LEFT JOIN Users u ON u.LoginName = s.Sno
        """;

    public async Task<(int Total, IReadOnlyList<StudentDetailRow> Items)> GetPagedAsync(
        string? keyword, string? majorId, string? gender, int page, int pageSize)
    {
        var filters = new List<string>();
        var parameters = new List<SugarParameter>();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filters.Add("(s.Sno LIKE @keyword OR s.Name LIKE @keyword)");
            parameters.Add(new SugarParameter("@keyword", $"%{keyword.Trim()}%"));
        }

        if (!string.IsNullOrWhiteSpace(majorId))
        {
            filters.Add("s.MajorID = @majorId");
            parameters.Add(new SugarParameter("@majorId", majorId));
        }

        if (!string.IsNullOrWhiteSpace(gender))
        {
            filters.Add("s.Gender = @gender");
            parameters.Add(new SugarParameter("@gender", gender));
        }

        var whereSql = filters.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", filters);

        var countSql = $"SELECT COUNT(1) FROM Student s{whereSql};";
        var total = Convert.ToInt32(await db.Ado.GetScalarAsync(countSql, parameters.ToArray()));

        var listSql = $"""
            {SelectStudentSql}{whereSql}
            ORDER BY s.Sno
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;
            """;
        parameters.Add(new SugarParameter("@offset", (page - 1) * pageSize));
        parameters.Add(new SugarParameter("@pageSize", pageSize));

        var items = await db.Ado.SqlQueryAsync<StudentDetailRow>(listSql, parameters.ToArray());
        return (total, items);
    }

    public async Task<StudentDetailRow?> GetDetailAsync(string sno)
    {
        var sql = $"{SelectStudentSql} WHERE s.Sno = @sno;";
        var rows = await db.Ado.SqlQueryAsync<StudentDetailRow>(
            sql, new SugarParameter("@sno", sno));
        return rows.FirstOrDefault();
    }

    public async Task<Student?> GetBySnoAsync(string sno) =>
        await db.Queryable<Student>().Where(s => s.Sno == sno).FirstAsync();

    public async Task<bool> ExistsAsync(string sno) =>
        await db.Queryable<Student>().AnyAsync(s => s.Sno == sno);

    public async Task<IReadOnlyList<Student>> GetByMajorAsync(string majorId) =>
        await db.Queryable<Student>().Where(s => s.MajorID == majorId).OrderBy(s => s.Sno).ToListAsync();

    public async Task AddAsync(Student student) => await db.Insertable(student).ExecuteCommandAsync();

    public async Task UpdateAsync(Student student) => await db.Updateable(student).ExecuteCommandAsync();

    public async Task DeleteAsync(string sno) =>
        await db.Deleteable<Student>().Where(s => s.Sno == sno).ExecuteCommandAsync();

    public async Task<int> CountAsync() => await db.Queryable<Student>().CountAsync();

    public async Task<string?> GetMaxSnoAsync() =>
        await db.Queryable<Student>().MaxAsync(s => s.Sno);

    public async Task<IReadOnlyList<NameValueRow>> CountByMajorAsync()
    {
        const string sql = """
            SELECT m.MajorName AS Name, COUNT(s.Sno) AS Value
            FROM Student s
            INNER JOIN Major m ON m.MajorID = s.MajorID
            GROUP BY m.MajorName
            ORDER BY m.MajorName;
            """;
        return await db.Ado.SqlQueryAsync<NameValueRow>(sql);
    }
}