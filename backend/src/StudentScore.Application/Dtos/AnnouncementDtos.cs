using StudentScore.Application.Common;

namespace StudentScore.Application.Dtos.Announcements;

/// <summary>教务公告 DTO（同时用于列表、详情与管理视图）。</summary>
public sealed class AnnouncementDto
{
    public long ID { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    /// <summary>目标角色；null 表示全体。</summary>
    public string? TargetRole { get; set; }

    /// <summary>纯文本摘要（正文压缩空白后截断）。</summary>
    public string Summary { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public bool Pinned { get; set; }

    /// <summary>Draft / Published / Withdrawn。</summary>
    public string Status { get; set; } = string.Empty;

    public string PublisherName { get; set; } = string.Empty;

    public DateTime? PublishedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

/// <summary>新建 / 编辑公告请求。</summary>
public sealed class AnnouncementRequest
{
    public string Title { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string? TargetRole { get; set; }

    public string Content { get; set; } = string.Empty;

    public bool Pinned { get; set; }

    /// <summary>仅新建时生效：true 表示保存后立即发布。</summary>
    public bool PublishNow { get; set; }
}

/// <summary>公告分页查询参数。</summary>
public sealed class AnnouncementQuery : PageQuery
{
    public string? Category { get; set; }

    public string? Status { get; set; }
}