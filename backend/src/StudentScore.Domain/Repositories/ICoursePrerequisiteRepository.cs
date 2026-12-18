using StudentScore.Domain.Entities;

namespace StudentScore.Domain.Repositories;

/// <summary>课程先修关系仓储接口。</summary>
public interface ICoursePrerequisiteRepository
{
    /// <summary>某门课程的先修课程编号列表。</summary>
    Task<IReadOnlyList<string>> GetPrerequisiteIdsAsync(string courseId);

    /// <summary>全部先修关系（用于可选课程列表一次性判定）。</summary>
    Task<IReadOnlyList<CoursePrerequisite>> GetAllAsync();
}