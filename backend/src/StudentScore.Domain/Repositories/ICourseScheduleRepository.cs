using StudentScore.Domain.Entities;

namespace StudentScore.Domain.Repositories;

/// <summary>课程时间表聚合的仓储接口。</summary>
public interface ICourseScheduleRepository
{
    Task<IReadOnlyList<CourseSchedule>> GetByCourseAsync(string courseId);

    Task<IReadOnlyList<CourseSchedule>> GetByCourseIdsAsync(IReadOnlyCollection<string> courseIds);

    Task DeleteByCourseAsync(string courseId);

    Task AddRangeAsync(IReadOnlyList<CourseSchedule> schedules);
}