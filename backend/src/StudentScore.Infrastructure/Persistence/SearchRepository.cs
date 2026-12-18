using SqlSugar;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>全局搜索只读查询实现（参数化 SQL + LIKE 通配符转义）。</summary>
public sealed class SearchRepository(ISqlSugarClient db) : ISearchRepository
{
    public async Task<IReadOnlyList<SearchStudentRow>> SearchStudentsAsync(string keyword, int max)
    {
        const string sql = """
            SELECT TOP (@max) s.Sno, s.Name, m.MajorName
            FROM dbo.Student s
            LEFT JOIN dbo.Major m ON m.MajorID = s.MajorID
            WHERE s.Sno LIKE @kw ESCAPE '\' OR s.Name LIKE @kw ESCAPE '\' OR m.MajorName LIKE @kw ESCAPE '\'
            ORDER BY s.Sno;
            """;
        return await db.Ado.SqlQueryAsync<SearchStudentRow>(
            sql,
            new SugarParameter("@max", max),
            new SugarParameter("@kw", LikePattern(keyword)));
    }

    public async Task<IReadOnlyList<SearchCourseRow>> SearchCoursesAsync(string keyword, int max)
    {
        const string sql = """
            SELECT TOP (@max) c.CourseID, c.CourseName, c.Hours, c.Credit, c.Capacity,
                   (SELECT COUNT(1) FROM dbo.Mark k WHERE k.CourseID = c.CourseID) AS EnrolledCount
            FROM dbo.Course c
            WHERE c.CourseID LIKE @kw ESCAPE '\' OR c.CourseName LIKE @kw ESCAPE '\'
            ORDER BY c.CourseID;
            """;
        return await db.Ado.SqlQueryAsync<SearchCourseRow>(
            sql,
            new SugarParameter("@max", max),
            new SugarParameter("@kw", LikePattern(keyword)));
    }

    public async Task<IReadOnlyList<SearchMajorRow>> SearchMajorsAsync(string keyword, int max)
    {
        const string sql = """
            SELECT TOP (@max) m.MajorID, m.MajorName
            FROM dbo.Major m
            WHERE m.MajorID LIKE @kw ESCAPE '\' OR m.MajorName LIKE @kw ESCAPE '\'
            ORDER BY m.MajorID;
            """;
        return await db.Ado.SqlQueryAsync<SearchMajorRow>(
            sql,
            new SugarParameter("@max", max),
            new SugarParameter("@kw", LikePattern(keyword)));
    }

    public async Task<IReadOnlyList<SearchUserRow>> SearchAccountsAsync(string keyword, int max)
    {
        const string sql = """
            SELECT TOP (@max) u.UserID, u.LoginName, u.[Name], r.RoleName,
                   CAST(u.[IsAvailable] AS bit) AS IsAvailable
            FROM dbo.[Users] u
            INNER JOIN dbo.UsersInRoles ur ON ur.UserID = u.UserID
            INNER JOIN dbo.Roles r ON r.RoleID = ur.RoleID
            WHERE r.RoleName IN (N'教师', N'系统管理员')
              AND (u.LoginName LIKE @kw ESCAPE '\' OR u.[Name] LIKE @kw ESCAPE '\')
            ORDER BY u.LoginName;
            """;
        return await db.Ado.SqlQueryAsync<SearchUserRow>(
            sql,
            new SugarParameter("@max", max),
            new SugarParameter("@kw", LikePattern(keyword)));
    }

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