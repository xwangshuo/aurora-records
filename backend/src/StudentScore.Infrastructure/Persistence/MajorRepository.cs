using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>专业仓储实现：只做数据访问，不包含业务判断。</summary>
public sealed class MajorRepository(ISqlSugarClient db) : IMajorRepository
{
    public async Task<(int Total, IReadOnlyList<Major> Items)> GetPagedAsync(
        string? keyword, int page, int pageSize)
    {
        RefAsync<int> total = 0;
        var items = await db.Queryable<Major>()
            .WhereIF(!string.IsNullOrWhiteSpace(keyword),
                m => m.MajorID.Contains(keyword!) || m.MajorName.Contains(keyword!))
            .OrderBy(m => m.MajorID)
            .ToPageListAsync(page, pageSize, total);

        return (total.Value, items);
    }

    public async Task<IReadOnlyList<Major>> GetAllAsync() =>
        await db.Queryable<Major>().OrderBy(m => m.MajorID).ToListAsync();

    public async Task<Major?> GetByIdAsync(string majorId) =>
        await db.Queryable<Major>().Where(m => m.MajorID == majorId).FirstAsync();

    public async Task<bool> ExistsAsync(string majorId) =>
        await db.Queryable<Major>().AnyAsync(m => m.MajorID == majorId);

    public async Task AddAsync(Major major) => await db.Insertable(major).ExecuteCommandAsync();

    public async Task UpdateAsync(Major major) => await db.Updateable(major).ExecuteCommandAsync();

    public async Task DeleteAsync(string majorId) =>
        await db.Deleteable<Major>().Where(m => m.MajorID == majorId).ExecuteCommandAsync();

    public async Task<bool> HasStudentsAsync(string majorId) =>
        await db.Queryable<Student>().AnyAsync(s => s.MajorID == majorId);

    public async Task<int> CountAsync() => await db.Queryable<Major>().CountAsync();

    public async Task<string?> GetMaxIdAsync() =>
        await db.Queryable<Major>().MaxAsync(m => m.MajorID);
}