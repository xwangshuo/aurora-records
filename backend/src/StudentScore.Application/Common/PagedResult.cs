namespace StudentScore.Application.Common;

/// <summary>分页结果。</summary>
public sealed class PagedResult<T>
{
    public int Total { get; set; }

    public IReadOnlyList<T> Items { get; set; } = [];

    public static PagedResult<T> Of(int total, IReadOnlyList<T> items) =>
        new() { Total = total, Items = items };
}