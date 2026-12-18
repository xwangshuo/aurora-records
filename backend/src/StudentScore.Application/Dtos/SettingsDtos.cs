namespace StudentScore.Application.Dtos.Settings;

/// <summary>教务设置 DTO（当前学期、选课时间窗口、选课学分上限）。</summary>
public sealed class SystemSettingsDto
{
    public string Term { get; set; } = string.Empty;

    public DateTime? SelectionWindowStart { get; set; }

    public DateTime? SelectionWindowEnd { get; set; }

    public decimal? MaxCredits { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>保存教务设置请求；时间字段为字符串（空串 / null 表示不限制），便于前端直接传 YYYY-MM-DDTHH:mm:ss。</summary>
public sealed class UpdateSettingsRequest
{
    public string? Term { get; set; }

    public string? SelectionWindowStart { get; set; }

    public string? SelectionWindowEnd { get; set; }

    public decimal? MaxCredits { get; set; }
}