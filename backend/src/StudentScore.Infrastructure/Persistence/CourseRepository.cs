using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>课程仓储实现。</summary>
public sealed class CourseRepository(ISqlSugarClient db) : ICourseRepository
{
    public async Task<(int Total, IReadOnlyList<Course> Items)> GetPagedAsync(
        string? keyword, int page, int pageSize)
    {
        RefAsync<int> total = 0;
        var items = await db.Queryable<Course>()
            .WhereIF(!string.IsNullOrWhiteSpace(keyword),
                c => c.CourseID.Contains(keyword!) || c.CourseName.Contains(keyword!))
            .OrderBy(c => c.CourseID)
            .ToPageListAsync(page, pageSize, total);

        return (total.Value, items);
    }

    public async Task<IReadOnlyList<Course>> GetAllAsync() =>
        await db.Queryable<Course>().OrderBy(c => c.CourseID).ToListAsync();

    public async Task<Course?> GetByIdAsync(string courseId) =>
        await db.Queryable<Course>().Where(c => c.CourseID == courseId).FirstAsync();

    public async Task<bool> ExistsAsync(string courseId) =>
        await db.Queryable<Course>().AnyAsync(c => c.CourseID == courseId);

    public async Task AddAsync(Course course) => await db.Insertable(course).ExecuteCommandAsync();

    public async Task UpdateAsync(Course course) => await db.Updateable(course).ExecuteCommandAsync();

    public async Task DeleteAsync(string courseId) =>
        await db.Deleteable<Course>().Where(c => c.CourseID == courseId).ExecuteCommandAsync();

    public async Task<bool> HasMarksAsync(string courseId) =>
        await db.Queryable<Mark>().AnyAsync(k => k.CourseID == courseId);

    public async Task<int> CountAsync() => await db.Queryable<Course>().CountAsync();

    public async Task<string?> GetMaxIdAsync() =>
        await db.Queryable<Course>().MaxAsync(c => c.CourseID);

    public async Task<bool> UpdateGradeStatusAsync(string courseId, string gradeStatus)
    {
        var affected = await db.Updateable<Course>()
            .SetColumns(c => c.GradeStatus == gradeStatus)
            .Where(c => c.CourseID == courseId)
            .ExecuteCommandAsync();
        return affected > 0;
    }
}