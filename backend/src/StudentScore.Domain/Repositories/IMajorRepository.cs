using StudentScore.Domain.Entities;

namespace StudentScore.Domain.Repositories;

/// <summary>专业聚合的仓储接口。接口只使用领域类型，不出现任何 ORM 类型。</summary>
public interface IMajorRepository
{
    Task<(int Total, IReadOnlyList<Major> Items)> GetPagedAsync(string? keyword, int page, int pageSize);

    Task<IReadOnlyList<Major>> GetAllAsync();

    Task<Major?> GetByIdAsync(string majorId);

    Task<bool> ExistsAsync(string majorId);

    Task AddAsync(Major major);

    Task UpdateAsync(Major major);

    Task DeleteAsync(string majorId);

    Task<bool> HasStudentsAsync(string majorId);

    Task<int> CountAsync();

    Task<string?> GetMaxIdAsync();
}