using StudentScore.Domain.Entities;

namespace StudentScore.Domain.Repositories;

/// <summary>系统设置（键值对）仓储接口。</summary>
public interface ISystemSettingRepository
{
    Task<IReadOnlyList<SystemSetting>> GetAllAsync();

    /// <summary>按 SettingKey 批量插入或更新（存在则 UPDATE，不存在则 INSERT）。</summary>
    Task UpsertManyAsync(IReadOnlyCollection<SystemSetting> items);
}