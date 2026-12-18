using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>
/// 成绩/选课仓储实现。复杂报表使用参数化 SQL，避免 ORM 表达式在聚合查询上的歧义，
/// 同时保证不会拼接用户输入（防注入）。
/// </summary>
public sealed class MarkRepository(ISqlSugarClient db) : IMarkRepository
{
    public async Task<IReadOnlyList<StudentCourseRow>> GetByStudentAsync(string sno)
    {
        const string sql = """
            SELECT k.CourseID, c.CourseName, c.Hours, c.Credit, k.Mark, c.GradeStatus,
                   CAST(CASE WHEN k.Mark IS NULL THEN 0 ELSE 1 END AS bit) AS HasMark,
                   CAST(CASE WHEN p.CourseID IS NULL THEN 0 ELSE 1 END AS bit) AS InPlan
            FROM Mark k
            INNER JOIN Course c ON c.CourseID = k.CourseID
            INNER JOIN Student s ON s.Sno = k.Sno
            LEFT JOIN MajorCourse p ON p.MajorID = s.MajorID AND p.CourseID = k.CourseID
            WHERE k.Sno = @sno
            ORDER BY c.CourseID;
            """;
        return await db.Ado.SqlQueryAsync<StudentCourseRow>(sql, new SugarParameter("@sno", sno));
    }

    public async Task<IReadOnlyList<AvailableCourseRow>> GetAvailableCoursesAsync(string sno)
    {
        const string sql = """
            SELECT c.CourseID, c.CourseName, c.Hours, c.Credit,
                   CAST(CASE WHEN p.CourseID IS NULL THEN 0 ELSE 1 END AS bit) AS InPlan
            FROM Course c
            CROSS JOIN (SELECT MajorID FROM Student WHERE Sno = @sno) s
            LEFT JOIN MajorCourse p ON p.MajorID = s.MajorID AND p.CourseID = c.CourseID
            WHERE NOT EXISTS (SELECT 1 FROM Mark k WHERE k.Sno = @sno AND k.CourseID = c.CourseID)
            ORDER BY c.CourseID;
            """;
        return await db.Ado.SqlQueryAsync<AvailableCourseRow>(sql, new SugarParameter("@sno", sno));
    }

    public async Task<bool> ExistsAsync(string sno, string courseId) =>
        await db.Queryable<Mark>().AnyAsync(k => k.Sno == sno && k.CourseID == courseId);

    public async Task AddAsync(string sno, string courseId) =>
        await db.Insertable(new Mark { Sno = sno, CourseID = courseId }).ExecuteCommandAsync();

    public async Task DeleteAsync(string sno, string courseId) =>
        await db.Deleteable<Mark>()
            .Where(k => k.Sno == sno && k.CourseID == courseId)
            .ExecuteCommandAsync();

    public async Task<int?> GetScoreAsync(string sno, string courseId)
    {
        var row = await db.Queryable<Mark>()
            .Where(k => k.Sno == sno && k.CourseID == courseId)
            .FirstAsync();
        return row?.MarkValue;
    }

    public async Task<IReadOnlyList<CourseProgressRow>> GetCourseProgressAsync()
    {
        const string sql = """
            SELECT c.CourseID, c.CourseName,
                   COUNT(k.Sno) AS TotalCount,
                   ISNULL(SUM(CASE WHEN k.Mark IS NULL THEN 0 ELSE 1 END), 0) AS GradedCount
            FROM Course c
            LEFT JOIN Mark k ON k.CourseID = c.CourseID
            GROUP BY c.CourseID, c.CourseName
            ORDER BY c.CourseID;
            """;
        return await db.Ado.SqlQueryAsync<CourseProgressRow>(sql);
    }

    public async Task<IReadOnlyList<CourseStudentRow>> GetStudentsByCourseAsync(string courseId)
    {
        const string sql = """
            SELECT k.Sno, s.Name, s.Gender, m.MajorName, k.Mark
            FROM Mark k
            INNER JOIN Student s ON s.Sno = k.Sno
            LEFT JOIN Major m ON m.MajorID = s.MajorID
            WHERE k.CourseID = @courseId
            ORDER BY k.Sno;
            """;
        return await db.Ado.SqlQueryAsync<CourseStudentRow>(
            sql, new SugarParameter("@courseId", courseId));
    }

    public async Task UpdateScoreAsync(string sno, string courseId, int? mark)
    {
        var affected = await db.Updateable<Mark>()
            .SetColumns(k => k.MarkValue == mark)
            .Where(k => k.Sno == sno && k.CourseID == courseId)
            .ExecuteCommandAsync();

        if (affected == 0)
        {
            throw new InvalidOperationException($"学生「{sno}」在课程「{courseId}」中没有选课记录。");
        }
    }

    public async Task DeleteByStudentAsync(string sno) =>
        await db.Deleteable<Mark>().Where(k => k.Sno == sno).ExecuteCommandAsync();

    public async Task<int> CountAsync() => await db.Queryable<Mark>().CountAsync();

    public async Task<int> CountGradedAsync() =>
        await db.Queryable<Mark>().Where(k => k.MarkValue != null).CountAsync();

    public async Task<decimal> GetAverageScoreAsync()
    {
        const string sql = """
            SELECT ISNULL(AVG(CAST(Mark AS decimal(10,2))), 0) FROM Mark WHERE Mark IS NOT NULL;
            """;
        var value = await db.Ado.GetScalarAsync(sql);
        return value is null or DBNull ? 0m : Convert.ToDecimal(value);
    }

    public async Task<IReadOnlyList<CourseEnrollmentRow>> GetCourseEnrollmentsAsync(string majorId)
    {
        const string sql = """
            SELECT c.CourseID, c.CourseName, c.Hours, c.Credit,
                   ISNULL((
                       SELECT COUNT(1) FROM Mark k
                       INNER JOIN Student s ON s.Sno = k.Sno
                       WHERE k.CourseID = p.CourseID AND s.MajorID = p.MajorID
                   ), 0) AS StudentCount
            FROM MajorCourse p
            INNER JOIN Course c ON c.CourseID = p.CourseID
            WHERE p.MajorID = @majorId
            ORDER BY c.CourseID;
            """;
        return await db.Ado.SqlQueryAsync<CourseEnrollmentRow>(
            sql, new SugarParameter("@majorId", majorId));
    }

    public async Task<int> AddMissingForMajorAsync(string majorId, string courseId)
    {
        const string sql = """
            INSERT INTO Mark (Sno, CourseID, Mark)
            SELECT s.Sno, @courseId, NULL
            FROM Student s
            WHERE s.MajorID = @majorId
              AND NOT EXISTS (SELECT 1 FROM Mark k WHERE k.Sno = s.Sno AND k.CourseID = @courseId);
            """;
        return await db.Ado.ExecuteCommandAsync(sql,
            new SugarParameter("@majorId", majorId),
            new SugarParameter("@courseId", courseId));
    }

    public async Task<int> AddPlanForStudentAsync(string majorId, string sno)
    {
        const string sql = """
            INSERT INTO Mark (Sno, CourseID, Mark)
            SELECT @sno, p.CourseID, NULL
            FROM MajorCourse p
            WHERE p.MajorID = @majorId
              AND NOT EXISTS (SELECT 1 FROM Mark k WHERE k.Sno = @sno AND k.CourseID = p.CourseID);
            """;
        return await db.Ado.ExecuteCommandAsync(sql,
            new SugarParameter("@majorId", majorId),
            new SugarParameter("@sno", sno));
    }

    public async Task<int> RemovePlanForStudentAsync(string oldMajorId, string sno)
    {
        const string sql = """
            DELETE k
            FROM Mark k
            WHERE k.Sno = @sno
              AND k.Mark IS NULL
              AND EXISTS (
                  SELECT 1 FROM MajorCourse p
                  WHERE p.MajorID = @oldMajorId AND p.CourseID = k.CourseID
              );
            """;
        return await db.Ado.ExecuteCommandAsync(sql,
            new SugarParameter("@oldMajorId", oldMajorId),
            new SugarParameter("@sno", sno));
    }

    public async Task<int> DeleteNoScoreAsync(string majorId, string courseId)
    {
        const string sql = """
            DELETE k
            FROM Mark k
            INNER JOIN Student s ON s.Sno = k.Sno
            WHERE k.CourseID = @courseId AND s.MajorID = @majorId AND k.Mark IS NULL;
            """;
        return await db.Ado.ExecuteCommandAsync(sql,
            new SugarParameter("@majorId", majorId),
            new SugarParameter("@courseId", courseId));
    }

    public async Task<IReadOnlyList<StudentMarkRow>> GetStudentsByMajorCourseAsync(
        string majorId, string courseId)
    {
        const string sql = """
            SELECT k.Sno, s.Name, s.Gender, m.MajorName, k.Mark
            FROM Mark k
            INNER JOIN Student s ON s.Sno = k.Sno
            LEFT JOIN Major m ON m.MajorID = s.MajorID
            WHERE s.MajorID = @majorId AND k.CourseID = @courseId
            ORDER BY k.Sno;
            """;
        return await db.Ado.SqlQueryAsync<StudentMarkRow>(sql,
            new SugarParameter("@majorId", majorId),
            new SugarParameter("@courseId", courseId));
    }

    public async Task<ScoreDistributionRow> GetDistributionAsync()
    {
        const string sql = """
            SELECT
                ISNULL(SUM(CASE WHEN Mark >= 90 THEN 1 ELSE 0 END), 0) AS Excellent,
                ISNULL(SUM(CASE WHEN Mark >= 80 AND Mark < 90 THEN 1 ELSE 0 END), 0) AS Good,
                ISNULL(SUM(CASE WHEN Mark >= 70 AND Mark < 80 THEN 1 ELSE 0 END), 0) AS Medium,
                ISNULL(SUM(CASE WHEN Mark >= 60 AND Mark < 70 THEN 1 ELSE 0 END), 0) AS Pass,
                ISNULL(SUM(CASE WHEN Mark < 60 THEN 1 ELSE 0 END), 0) AS Fail
            FROM Mark
            WHERE Mark IS NOT NULL;
            """;
        var rows = await db.Ado.SqlQueryAsync<ScoreDistributionRow>(sql);
        return rows.FirstOrDefault() ?? new ScoreDistributionRow();
    }

    public async Task<IReadOnlyList<NameValueDecimalRow>> GetMajorAveragesAsync()
    {
        const string sql = """
            SELECT m.MajorName AS Name, AVG(CAST(k.Mark AS decimal(10,2))) AS Value
            FROM Mark k
            INNER JOIN Student s ON s.Sno = k.Sno
            INNER JOIN Major m ON m.MajorID = s.MajorID
            WHERE k.Mark IS NOT NULL
            GROUP BY m.MajorName
            ORDER BY m.MajorName;
            """;
        return await db.Ado.SqlQueryAsync<NameValueDecimalRow>(sql);
    }

    public async Task<IReadOnlyList<NameValueRow>> GetSelectionsByCourseAsync()
    {
        const string sql = """
            SELECT c.CourseName AS Name, COUNT(k.Sno) AS Value
            FROM Course c
            LEFT JOIN Mark k ON k.CourseID = c.CourseID
            GROUP BY c.CourseName
            ORDER BY COUNT(k.Sno) DESC, c.CourseName;
            """;
        return await db.Ado.SqlQueryAsync<NameValueRow>(sql);
    }

    public async Task<IReadOnlyList<CourseAnalysisRow>> GetCourseAnalysisAsync()
    {
        const string sql = """
            SELECT c.CourseID, c.CourseName,
                   CAST(ISNULL(AVG(CAST(k.Mark AS decimal(10,2))), 0) AS decimal(10,2)) AS Average,
                   CAST(ISNULL(
                       SUM(CASE WHEN k.Mark >= 60 THEN 1 ELSE 0 END) * 100.0
                       / NULLIF(COUNT(k.Mark), 0), 0) AS decimal(10,2)) AS PassRate,
                   ISNULL(MAX(k.Mark), 0) AS Max,
                   ISNULL(MIN(k.Mark), 0) AS Min,
                   COUNT(k.Mark) AS Total
            FROM Course c
            LEFT JOIN Mark k ON k.CourseID = c.CourseID AND k.Mark IS NOT NULL
            GROUP BY c.CourseID, c.CourseName
            ORDER BY c.CourseID;
            """;
        return await db.Ado.SqlQueryAsync<CourseAnalysisRow>(sql);
    }

    public async Task<IReadOnlyList<StudentAcademicRow>> GetStudentAcademicsAsync()
    {
        // 一次聚合学生-选课-课程三张表：Mark 为 NULL 表示未出分，因此挂科/学分统计都要先过滤 NULL。
        // 学生不存在选课记录时 LEFT JOIN 仍保留该学生，COUNT/SUM 结果为 NULL，用 ISNULL 归零。
        const string sql = """
            SELECT s.Sno, s.Name, s.Gender, s.MajorID, ISNULL(m.MajorName, '') AS MajorName,
                   ISNULL(SUM(CASE WHEN k.Mark IS NULL THEN 0 ELSE 1 END), 0) AS GradedCount,
                   ISNULL(SUM(CASE WHEN k.Mark < 60 THEN 1 ELSE 0 END), 0) AS FailedCount,
                   CAST(ISNULL(AVG(CAST(k.Mark AS decimal(10,2))), 0) AS decimal(10,2)) AS AverageScore,
                   CAST(ISNULL(SUM(CASE WHEN k.Mark >= 60 THEN c.Credit ELSE 0 END), 0) AS decimal(10,2)) AS EarnedCredit,
                   CAST(ISNULL(SUM(c.Credit), 0) AS decimal(10,2)) AS TotalCredit
            FROM Student s
            LEFT JOIN Major m ON m.MajorID = s.MajorID
            LEFT JOIN Mark k ON k.Sno = s.Sno
            LEFT JOIN Course c ON c.CourseID = k.CourseID
            GROUP BY s.Sno, s.Name, s.Gender, s.MajorID, m.MajorName
            ORDER BY s.Sno;
            """;
        return await db.Ado.SqlQueryAsync<StudentAcademicRow>(sql);
    }

    public async Task<IReadOnlyList<StudentAcademicRow>> GetStudentAcademicsByCoursesAsync(IReadOnlyList<string> courseIds)
    {
        if (courseIds.Count == 0) return [];

        var parameters = new List<SugarParameter>();
        var names = new List<string>(courseIds.Count);
        for (var i = 0; i < courseIds.Count; i++)
        {
            var name = "@c" + i;
            names.Add(name);
            parameters.Add(new SugarParameter(name, courseIds[i]));
        }

        var sql = $"""
            SELECT s.Sno, s.Name, s.Gender, s.MajorID, ISNULL(m.MajorName, '') AS MajorName,
                   ISNULL(SUM(CASE WHEN k.Mark IS NULL THEN 0 ELSE 1 END), 0) AS GradedCount,
                   ISNULL(SUM(CASE WHEN k.Mark < 60 THEN 1 ELSE 0 END), 0) AS FailedCount,
                   CAST(ISNULL(AVG(CAST(k.Mark AS decimal(10,2))), 0) AS decimal(10,2)) AS AverageScore,
                   CAST(ISNULL(SUM(CASE WHEN k.Mark >= 60 THEN c.Credit ELSE 0 END), 0) AS decimal(10,2)) AS EarnedCredit,
                   CAST(ISNULL(SUM(c.Credit), 0) AS decimal(10,2)) AS TotalCredit
            FROM Mark k
            INNER JOIN Student s ON s.Sno = k.Sno
            INNER JOIN Course c ON c.CourseID = k.CourseID
            LEFT JOIN Major m ON m.MajorID = s.MajorID
            WHERE k.CourseID IN ({string.Join(", ", names)})
            GROUP BY s.Sno, s.Name, s.Gender, s.MajorID, m.MajorName
            ORDER BY s.Sno;
            """;
        return await db.Ado.SqlQueryAsync<StudentAcademicRow>(sql, parameters.ToArray());
    }
}