using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>教务公告：支持草稿 / 已发布 / 已撤回，可置顶并按角色定向发布（TargetRole 为 NULL 表示全体）。</summary>
[SugarTable("Announcement")]
public class Announcement
{
    [SugarColumn(ColumnName = "AnnouncementID", IsPrimaryKey = true, IsIdentity = true)]
    public long AnnouncementID { get; set; }

    [SugarColumn(ColumnName = "Title", Length = 100)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Category", Length = 20)]
    public string Category { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "TargetRole", Length = 20, IsNullable = true)]
    public string? TargetRole { get; set; }

    [SugarColumn(ColumnName = "Content", ColumnDataType = "nvarchar(max)")]
    public string Content { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "IsPinned")]
    public bool IsPinned { get; set; }

    /// <summary>Draft / Published / Withdrawn。</summary>
    [SugarColumn(ColumnName = "Status", Length = 16)]
    public string Status { get; set; } = "Draft";

    [SugarColumn(ColumnName = "PublisherID", IsNullable = true)]
    public long? PublisherID { get; set; }

    [SugarColumn(ColumnName = "PublisherName", Length = 20)]
    public string PublisherName { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "PublishedAt", IsNullable = true)]
    public DateTime? PublishedAt { get; set; }

    [SugarColumn(ColumnName = "CreatedAt")]
    public DateTime CreatedAt { get; set; }

    [SugarColumn(ColumnName = "UpdatedAt")]
    public DateTime UpdatedAt { get; set; }
}