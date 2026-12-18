using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>培养计划（专业-课程关系）仓储实现。</summary>
public sealed class MajorPlanRepository(ISqlSugarClient db) : IMajorPlanRepository
{
    /// <summary>计划课程列表；StudentCount 统计该专业实际已建立选课记录的学生人数。</summary>
    public async Task<IReadOnlyList<CourseEnrollmentRow>> GetCoursesAsync(string majorId)
    {
        const string sql = """
            SELECT c.CourseID, c.CourseName, c.Hours, c.Credit,
                   ISNULL((
                       SELECT COUNT(1)
                       FROM Mark k
                       WHERE k.CourseID = p.CourseID
                         AND k.Sno IN (SELECT s.Sno FROM Student s WHERE s.MajorID = p.MajorID)
                   ), 0) AS StudentCount
            FROM MajorCourse p
            INNER JOIN Course c ON c.CourseID = p.CourseID
            WHERE p.MajorID = @majorId
            ORDER BY c.CourseID;
            """;

        return await db.Ado.SqlQueryAsync<CourseEnrollmentRow>(sql, new SugarParameter("@majorId", majorId));
    }

    public async Task<bool> ExistsAsync(string majorId, string courseId) =>
        await db.Queryable<MajorCourse>()
            .AnyAsync(p => p.MajorID == majorId && p.CourseID == courseId);

    public async Task AddAsync(string majorId, string courseId) =>
        await db.Insertable(new MajorCourse { MajorID = majorId, CourseID = courseId })
            .ExecuteCommandAsync();

    public async Task<int> RemoveAsync(string majorId, string courseId) =>
        await db.Deleteable<MajorCourse>()
            .Where(p => p.MajorID == majorId && p.CourseID == courseId)
            .ExecuteCommandAsync();

    public async Task<IReadOnlyList<string>> GetCourseIdsAsync(string majorId) =>
        await db.Queryable<MajorCourse>()
            .Where(p => p.MajorID == majorId)
            .Select(p => p.CourseID)
            .ToListAsync();
}