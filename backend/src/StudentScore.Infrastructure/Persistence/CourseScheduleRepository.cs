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

        // 显式转为 List<string>：SqlSugar 的 IN 表达式只识别 List/数组，传 HashSet 会被当成单个参数值导致转换异常。
        var idList = courseIds.ToList();
        return await db.Queryable<CourseSchedule>()
            .In(schedule => schedule.CourseID, idList)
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