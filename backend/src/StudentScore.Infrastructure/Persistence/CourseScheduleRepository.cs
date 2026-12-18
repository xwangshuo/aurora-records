using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>课程时间表仓储：只做数据存取，业务校验留在应用层。</summary>
public sealed class CourseScheduleRepository(ISqlSugarClient db) : ICourseScheduleRepository
{
    public async Task<IReadOnlyList<CourseSchedule>> GetByCourseAsync(string courseId) =>
        await db.Queryable<CourseSchedule>()
            .Where(schedule => schedule.CourseID == courseId)
            .OrderBy(schedule => schedule.Weekday)
            .OrderBy(schedule => schedule.StartSection)
            .ToListAsync();

    public async Task<IReadOnlyList<CourseSchedule>> GetByCourseIdsAsync(
        IReadOnlyCollection<string> courseIds)
    {
        if (courseIds.Count == 0)
        {
            return [];
        }

        return await db.Queryable<CourseSchedule>()
            .In(schedule => schedule.CourseID, courseIds)
            .OrderBy(schedule => schedule.Weekday)
            .OrderBy(schedule => schedule.StartSection)
            .ToListAsync();
    }

    public async Task DeleteByCourseAsync(string courseId) =>
        await db.Deleteable<CourseSchedule>()
            .Where(schedule => schedule.CourseID == courseId)
            .ExecuteCommandAsync();

    public async Task AddRangeAsync(IReadOnlyList<CourseSchedule> schedules)
    {
        if (schedules.Count == 0)
        {
            return;
        }

        await db.Insertable(schedules.ToList()).ExecuteCommandAsync();
    }
}