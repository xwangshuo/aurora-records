using StudentScore.Domain.ReadModels;

namespace StudentScore.Domain.Repositories;

/// <summary>专业培养计划（MajorCourse 关系表）的仓储接口。</summary>
public interface IMajorPlanRepository
{
    Task<IReadOnlyList<CourseEnrollmentRow>> GetCoursesAsync(string majorId);

    Task<bool> ExistsAsync(string majorId, string courseId);

    Task AddAsync(string majorId, string courseId);

    Task<int> RemoveAsync(string majorId, string courseId);

    Task<IReadOnlyList<string>> GetCourseIdsAsync(string majorId);
}