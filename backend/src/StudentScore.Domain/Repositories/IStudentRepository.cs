using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;

namespace StudentScore.Domain.Repositories;

/// <summary>学生聚合的仓储接口。</summary>
public interface IStudentRepository
{
    Task<(int Total, IReadOnlyList<StudentDetailRow> Items)> GetPagedAsync(
        string? keyword, string? majorId, string? gender, int page, int pageSize);

    Task<StudentDetailRow?> GetDetailAsync(string sno);

    Task<Student?> GetBySnoAsync(string sno);

    Task<bool> ExistsAsync(string sno);

    Task<IReadOnlyList<Student>> GetByMajorAsync(string majorId);

    Task AddAsync(Student student);

    Task UpdateAsync(Student student);

    Task DeleteAsync(string sno);

    Task<int> CountAsync();

    Task<string?> GetMaxSnoAsync();

    Task<IReadOnlyList<NameValueRow>> CountByMajorAsync();
}