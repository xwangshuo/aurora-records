using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>课程先修关系仓储实现。</summary>
public sealed class CoursePrerequisiteRepository(ISqlSugarClient db) : ICoursePrerequisiteRepository
{
    public async Task<IReadOnlyList<string>> GetPrerequisiteIdsAsync(string courseId) =>
        await db.Queryable<CoursePrerequisite>()
            .Where(x => x.CourseID == courseId)
            .OrderBy(x => x.PrerequisiteCourseID)
            .Select(x => x.PrerequisiteCourseID)
            .ToListAsync();

    public async Task<IReadOnlyList<CoursePrerequisite>> GetAllAsync() =>
        await db.Queryable<CoursePrerequisite>()
            .OrderBy(x => x.CourseID)
            .OrderBy(x => x.PrerequisiteCourseID)
            .ToListAsync();
}