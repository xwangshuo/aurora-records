using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>系统设置仓储实现：按 SettingKey 存在则更新、不存在则插入。</summary>
public sealed class SystemSettingRepository(ISqlSugarClient db) : ISystemSettingRepository
{
    public async Task<IReadOnlyList<SystemSetting>> GetAllAsync() =>
        await db.Queryable<SystemSetting>().OrderBy(s => s.SettingKey).ToListAsync();

    public async Task UpsertManyAsync(IReadOnlyCollection<SystemSetting> items)
    {
        const string sql = """
            UPDATE dbo.SystemSetting
            SET SettingValue = @value, UpdatedAt = @now
            WHERE SettingKey = @key;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.SystemSetting (SettingKey, SettingValue, UpdatedAt)
                VALUES (@key, @value, @now);
            """;

        foreach (var item in items)
        {
            await db.Ado.ExecuteCommandAsync(
                sql,
                new SugarParameter("@key", item.SettingKey),
                new SugarParameter("@value", (object?)item.SettingValue ?? DBNull.Value),
                new SugarParameter("@now", item.UpdatedAt));
        }
    }
}