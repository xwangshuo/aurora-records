using System.Globalization;
using StudentScore.Application.Dtos.Selections;
using StudentScore.Application.Dtos.Settings;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>教务设置服务：当前学期、选课时间窗口、选课学分上限的读取与校验保存。</summary>
public sealed class SettingsService(ISystemSettingRepository settings)
{
    /// <summary>当前学期（如 2026-2027 学年第一学期）。</summary>
    public const string KeyTerm = "academic.term";

    /// <summary>选课窗口开始时间（yyyy-MM-ddTHH:mm:ss）。</summary>
    public const string KeyWindowStart = "selection.window.start";

    /// <summary>选课窗口结束时间（yyyy-MM-ddTHH:mm:ss）。</summary>
    public const string KeyWindowEnd = "selection.window.end";

    /// <summary>选课学分上限（decimal 字符串；null 表示不限）。</summary>
    public const string KeyMaxCredits = "selection.maxCredits";

    /// <summary>读取当前教务设置；缺失项按缺省值返回。</summary>
    public async Task<SystemSettingsDto> GetAsync()
    {
        var rows = await settings.GetAllAsync();
        var map = rows.ToDictionary(r => r.SettingKey, StringComparer.OrdinalIgnoreCase);

        string? Get(string key) => map.TryGetValue(key, out var row) ? row.SettingValue : null;

        DateTime? ParseDateTime(string? value) =>
            !string.IsNullOrWhiteSpace(value)
            && DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                ? dt
                : null;

        decimal? ParseDecimal(string? value) =>
            !string.IsNullOrWhiteSpace(value)
            && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)
                ? d
                : null;

        return new SystemSettingsDto
        {
            Term = Get(KeyTerm) ?? string.Empty,
            SelectionWindowStart = ParseDateTime(Get(KeyWindowStart)),
            SelectionWindowEnd = ParseDateTime(Get(KeyWindowEnd)),
            MaxCredits = ParseDecimal(Get(KeyMaxCredits)),
            UpdatedAt = rows.Count == 0 ? null : rows.Max(r => r.UpdatedAt),
        };
    }

    /// <summary>校验并保存教务设置；校验失败抛 <see cref="BusinessException"/>。</summary>
    public async Task UpdateAsync(UpdateSettingsRequest request)
    {
        var term = request.Term?.Trim() ?? string.Empty;
        if (term.Length > 50)
        {
            throw new BusinessException("学期名称不能超过 50 个字符。");
        }

        DateTime? start = ParseWindowTime(request.SelectionWindowStart, "选课时间格式不正确。");
        DateTime? end = ParseWindowTime(request.SelectionWindowEnd, "选课时间格式不正确。");

        if (start.HasValue != end.HasValue)
        {
            throw new BusinessException("选课开始时间与结束时间需同时填写，或都留空表示不限制。");
        }

        if (start.HasValue && end.HasValue && end.Value <= start.Value)
        {
            throw new BusinessException("选课结束时间必须晚于开始时间。");
        }

        if (request.MaxCredits.HasValue && (request.MaxCredits.Value < 1 || request.MaxCredits.Value > 60))
        {
            throw new BusinessException("选课学分上限需在 1~60 之间，或留空表示不限制。");
        }

        var now = DateTime.Now;
        var items = new[]
        {
            new SystemSetting { SettingKey = KeyTerm, SettingValue = term, UpdatedAt = now },
            new SystemSetting
            {
                SettingKey = KeyWindowStart,
                SettingValue = start?.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                UpdatedAt = now,
            },
            new SystemSetting
            {
                SettingKey = KeyWindowEnd,
                SettingValue = end?.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                UpdatedAt = now,
            },
            new SystemSetting
            {
                SettingKey = KeyMaxCredits,
                SettingValue = request.MaxCredits?.ToString("0.##", CultureInfo.InvariantCulture),
                UpdatedAt = now,
            },
        };

        await settings.UpsertManyAsync(items);
    }

    /// <summary>
    /// 按当前设置与服务器时间生成选课规则状态。未配置窗口时视为开放选课。
    /// </summary>
    public async Task<SelectionRulesDto> BuildRulesAsync(decimal selectedCredits)
    {
        var current = await GetAsync();
        var now = DateTime.Now;

        bool configured = current.SelectionWindowStart.HasValue || current.SelectionWindowEnd.HasValue;
        bool open = (!current.SelectionWindowStart.HasValue || now >= current.SelectionWindowStart.Value)
            && (!current.SelectionWindowEnd.HasValue || now <= current.SelectionWindowEnd.Value);

        string message;
        if (!configured)
        {
            message = "未设置选课时间窗口，当前可自由选课与退选。";
        }
        else if (open)
        {
            message = current.SelectionWindowEnd.HasValue
                ? $"选课进行中，截止 {current.SelectionWindowEnd:yyyy-MM-dd HH:mm}。"
                : "选课进行中。";
        }
        else if (current.SelectionWindowStart.HasValue && now < current.SelectionWindowStart.Value)
        {
            message = $"选课尚未开始，开放时间 {current.SelectionWindowStart:yyyy-MM-dd HH:mm}。";
        }
        else
        {
            message = $"选课已于 {current.SelectionWindowEnd:yyyy-MM-dd HH:mm} 截止，当前仅可查看。";
        }

        return new SelectionRulesDto
        {
            WindowOpen = open,
            WindowConfigured = configured,
            StartsAt = current.SelectionWindowStart,
            EndsAt = current.SelectionWindowEnd,
            MaxCredits = current.MaxCredits,
            SelectedCredits = selectedCredits,
            RemainingCredits = current.MaxCredits.HasValue
                ? Math.Max(0m, current.MaxCredits.Value - selectedCredits)
                : null,
            ServerTime = now,
            Message = message,
        };
    }

    private static DateTime? ParseWindowTime(string? value, string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            throw new BusinessException(errorMessage);
        }

        return dt;
    }
}
