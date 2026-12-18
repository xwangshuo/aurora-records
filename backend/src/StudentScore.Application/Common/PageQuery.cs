namespace StudentScore.Application.Common;

/// <summary>分页查询参数基类。</summary>
public class PageQuery
{
    private int _page = 1;
    private int _pageSize = 10;

    /// <summary>页码，从 1 开始。</summary>
    public int Page
    {
        get => _page;
        set => _page = value < 1 ? 1 : value;
    }

    /// <summary>每页条数，限制在 1~100。</summary>
    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value is < 1 or > 100 ? 10 : value;
    }

    public string? Keyword { get; set; }
}