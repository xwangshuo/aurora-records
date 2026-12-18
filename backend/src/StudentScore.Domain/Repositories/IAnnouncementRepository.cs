using StudentScore.Domain.Entities;

namespace StudentScore.Domain.Repositories;

/// <summary>教务公告仓储接口。</summary>
public interface IAnnouncementRepository
{
    /// <summary>某角色可见的已发布公告（TargetRole 为 NULL 或等于 visibleRole），置顶优先、发布时间倒序。</summary>
    Task<(int Total, IReadOnlyList<Announcement> Items)> GetVisiblePagedAsync(
        string? keyword, string? category, string visibleRole, int page, int pageSize);

    /// <summary>管理视图：全部状态（可筛选状态），置顶优先、发布时间/更新时间倒序。</summary>
    Task<(int Total, IReadOnlyList<Announcement> Items)> GetManagePagedAsync(
        string? keyword, string? category, string? status, int page, int pageSize);

    /// <summary>最新已发布且角色可见的公告。</summary>
    Task<IReadOnlyList<Announcement>> GetLatestVisibleAsync(string visibleRole, int limit);

    /// <summary>全局搜索用：已发布且角色可见的公告（标题 / 分类匹配）。</summary>
    Task<IReadOnlyList<Announcement>> SearchVisibleAsync(string keyword, string visibleRole, int max);

    /// <summary>全局搜索用（管理员）：全部公告（标题 / 分类匹配）。</summary>
    Task<IReadOnlyList<Announcement>> SearchAllAsync(string keyword, int max);

    Task<Announcement?> GetByIdAsync(long id);

    /// <summary>新增并返回自增主键。</summary>
    Task<long> AddAsync(Announcement entity);

    Task UpdateAsync(Announcement entity);

    Task DeleteAsync(long id);
}