namespace StudentScore.Application.Dtos.Search;

/// <summary>全局搜索单条结果。</summary>
public sealed class SearchItemDto
{
    /// <summary>结果唯一标识，如 student:2026001（序列化为 id）。</summary>
    public string ID { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Subtitle { get; set; } = string.Empty;

    public string? Meta { get; set; }

    /// <summary>点击后跳转的前端路由路径。</summary>
    public string Route { get; set; } = string.Empty;

    /// <summary>点击后附加的查询参数。</summary>
    public Dictionary<string, string>? Query { get; set; }
}

/// <summary>全局搜索结果分组。</summary>
public sealed class SearchGroupDto
{
    public string Key { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    /// <summary>该分组命中总数（可能大于 Items.Count）。</summary>
    public int Total { get; set; }

    public List<SearchItemDto> Items { get; set; } = [];
}

/// <summary>全局搜索响应。</summary>
public sealed class SearchResponseDto
{
    public string Keyword { get; set; } = string.Empty;

    /// <summary>本次返回的结果条目总数。</summary>
    public int Total { get; set; }

    public List<SearchGroupDto> Groups { get; set; } = [];
}