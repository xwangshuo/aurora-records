using System.Text.RegularExpressions;
using StudentScore.Application.Abstractions;
using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Announcements;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>教务公告：列表 / 管理视图 / 详情 / 新建 / 编辑 / 发布 / 撤回 / 删除。</summary>
public sealed class AnnouncementService(
    IAnnouncementRepository announcements,
    ICurrentUser currentUser,
    IAnnouncementPublisher publisher)
{
    private static readonly string[] AllowedCategories =
    [
        "教务通知", "选课安排", "考试安排", "成绩公告", "系统公告",
    ];

    private static readonly string[] AllowedTargetRoles =
    [
        RoleNames.Admin, RoleNames.Teacher, RoleNames.Student,
    ];

    /// <summary>当前用户可见的已发布公告（分页）。</summary>
    public async Task<PagedResult<AnnouncementDto>> GetVisibleAsync(AnnouncementQuery query)
    {
        var (total, items) = await announcements.GetVisiblePagedAsync(
            query.Keyword, query.Category, currentUser.RoleName, query.Page, query.PageSize);
        return PagedResult<AnnouncementDto>.Of(total, items.Select(ToDto).ToList());
    }

    /// <summary>管理视图：全部状态（可按状态筛选，分页）。</summary>
    public async Task<PagedResult<AnnouncementDto>> GetManageAsync(AnnouncementQuery query)
    {
        var (total, items) = await announcements.GetManagePagedAsync(
            query.Keyword, query.Category, query.Status, query.Page, query.PageSize);
        return PagedResult<AnnouncementDto>.Of(total, items.Select(ToDto).ToList());
    }

    /// <summary>最新已发布且角色可见的公告（置顶优先）。</summary>
    public async Task<List<AnnouncementDto>> GetLatestAsync(int limit)
    {
        limit = Math.Clamp(limit, 1, 20);
        var items = await announcements.GetLatestVisibleAsync(currentUser.RoleName, limit);
        return items.Select(ToDto).ToList();
    }

    /// <summary>公告详情；非管理员只能查看已发布且对自己可见的公告。</summary>
    public async Task<AnnouncementDto> GetDetailAsync(long id)
    {
        var entity = await announcements.GetByIdAsync(id)
            ?? throw new BusinessException("公告不存在。", 404);

        if (currentUser.RoleName != RoleNames.Admin
            && (entity.Status != "Published"
                || (entity.TargetRole is not null && entity.TargetRole != currentUser.RoleName)))
        {
            throw new BusinessException("公告不存在或已撤回。", 404);
        }

        return ToDto(entity);
    }

    /// <summary>新建公告；PublishNow 为 true 时保存后立即发布并推送。</summary>
    public async Task<long> CreateAsync(AnnouncementRequest request)
    {
        Validate(request);

        var now = DateTime.Now;
        var targetRole = NormalizeTargetRole(request.TargetRole);
        var entity = new Announcement
        {
            Title = request.Title.Trim(),
            Category = request.Category,
            TargetRole = targetRole,
            Content = request.Content,
            IsPinned = request.Pinned,
            Status = request.PublishNow ? "Published" : "Draft",
            PublisherID = currentUser.UserId,
            PublisherName = currentUser.Name ?? currentUser.LoginName ?? "系统",
            PublishedAt = request.PublishNow ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
        };

        var id = await announcements.AddAsync(entity);

        if (request.PublishNow)
        {
            await publisher.PublishAsync(
                id,
                entity.Title,
                entity.Category,
                BuildSummary(entity.Content),
                entity.TargetRole,
                entity.PublishedAt!.Value);
        }

        return id;
    }

    /// <summary>编辑公告：不改动状态与发布时间，不触发推送。</summary>
    public async Task UpdateAsync(long id, AnnouncementRequest request)
    {
        var entity = await announcements.GetByIdAsync(id)
            ?? throw new BusinessException("公告不存在。", 404);

        Validate(request);

        entity.Title = request.Title.Trim();
        entity.Category = request.Category;
        entity.TargetRole = NormalizeTargetRole(request.TargetRole);
        entity.Content = request.Content;
        entity.IsPinned = request.Pinned;
        entity.UpdatedAt = DateTime.Now;

        await announcements.UpdateAsync(entity);
    }

    /// <summary>发布公告；已是已发布则幂等返回，不重复推送。</summary>
    public async Task PublishAsync(long id)
    {
        var entity = await announcements.GetByIdAsync(id)
            ?? throw new BusinessException("公告不存在。", 404);

        if (entity.Status == "Published")
        {
            return;
        }

        var now = DateTime.Now;
        entity.Status = "Published";
        entity.PublishedAt ??= now;
        entity.UpdatedAt = now;
        await announcements.UpdateAsync(entity);

        await publisher.PublishAsync(
            id,
            entity.Title,
            entity.Category,
            BuildSummary(entity.Content),
            entity.TargetRole,
            entity.PublishedAt!.Value);
    }

    /// <summary>撤回公告：状态置为 Withdrawn。</summary>
    public async Task WithdrawAsync(long id)
    {
        var entity = await announcements.GetByIdAsync(id)
            ?? throw new BusinessException("公告不存在。", 404);

        entity.Status = "Withdrawn";
        entity.UpdatedAt = DateTime.Now;
        await announcements.UpdateAsync(entity);
    }

    /// <summary>删除公告。</summary>
    public async Task DeleteAsync(long id)
    {
        var entity = await announcements.GetByIdAsync(id)
            ?? throw new BusinessException("公告不存在。", 404);

        await announcements.DeleteAsync(entity.AnnouncementID);
    }

    private void Validate(AnnouncementRequest request)
    {
        var title = request.Title.Trim();
        if (title.Length is < 2 or > 100)
        {
            throw new BusinessException("公告标题需为 2–100 个字符。");
        }

        var content = request.Content.Trim();
        if (content.Length == 0)
        {
            throw new BusinessException("公告内容不能为空。");
        }

        if (content.Length > 20000)
        {
            throw new BusinessException("公告内容不能超过 20000 个字符。");
        }

        if (!AllowedCategories.Contains(request.Category))
        {
            throw new BusinessException("公告分类不正确。");
        }

        if (!string.IsNullOrWhiteSpace(request.TargetRole)
            && !AllowedTargetRoles.Contains(request.TargetRole))
        {
            throw new BusinessException("公告目标角色不正确。");
        }
    }

    private static string? NormalizeTargetRole(string? targetRole) =>
        string.IsNullOrWhiteSpace(targetRole) ? null : targetRole.Trim();

    /// <summary>正文压缩连续空白后取前 80 个字符，超出追加省略号。</summary>
    private static string BuildSummary(string content)
    {
        var normalized = string.Join(' ', Regex.Split(content.Trim(), @"\s+"));
        return normalized.Length <= 80
            ? normalized
            : normalized[..80] + "…";
    }

    private static AnnouncementDto ToDto(Announcement entity) => new()
    {
        ID = entity.AnnouncementID,
        Title = entity.Title,
        Category = entity.Category,
        TargetRole = entity.TargetRole,
        Summary = BuildSummary(entity.Content),
        Content = entity.Content,
        Pinned = entity.IsPinned,
        Status = entity.Status,
        PublisherName = entity.PublisherName,
        PublishedAt = entity.PublishedAt,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt,
    };
}
