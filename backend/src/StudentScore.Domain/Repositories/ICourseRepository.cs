using StudentScore.Domain.Entities;

namespace StudentScore.Domain.Repositories;

/// <summary>课程聚合的仓储接口。</summary>
public interface ICourseRepository
{
    Task<(int Total, IReadOnlyList<Course> Items)> GetPagedAsync(string? keyword, int page, int pageSize);

    Task<IReadOnlyList<Course>> GetAllAsync();

    Task<Course?> GetByIdAsync(string courseId);

    Task<bool> ExistsAsync(string courseId);

    Task AddAsync(Course course);

    Task UpdateAsync(Course course);

    Task DeleteAsync(string courseId);

    Task<bool> HasMarksAsync(string courseId);

    Task<int> CountAsync();

    Task<string?> GetMaxIdAsync();

    /// <summary>更新课程成绩流程状态（Draft / Submitted / Locked）。</summary>
    Task<bool> UpdateGradeStatusAsync(string courseId, string gradeStatus);
}