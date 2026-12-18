using System.Globalization;
using StudentScore.Application.Dtos.Settings;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Tests;

/// <summary>教务设置服务：读取解析、校验保存、选课规则状态计算单元测试。</summary>
public class SettingsServiceTests
{
    private readonly InMemorySystemSettingRepository _repo = new();
    private readonly SettingsService _service;

    public SettingsServiceTests()
    {
        _service = new SettingsService(_repo);
    }

    private static string Format(DateTime dt) =>
        dt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

    [Fact]
    public async Task GetAsync_NoSettings_ReturnsDefaults()
    {
        var dto = await _service.GetAsync();

        Assert.Equal(string.Empty, dto.Term);
        Assert.Null(dto.SelectionWindowStart);
        Assert.Null(dto.SelectionWindowEnd);
        Assert.Null(dto.MaxCredits);
        Assert.Null(dto.UpdatedAt);
    }

    [Fact]
    public async Task GetAsync_ExistingValues_ParsesTermWindowAndCredits()
    {
        var now = DateTime.Now;
        _repo.Map[SettingsService.KeyTerm] = new SystemSetting
        {
            SettingKey = SettingsService.KeyTerm,
            SettingValue = "2026-2027 学年第一学期",
            UpdatedAt = now,
        };
        _repo.Map[SettingsService.KeyWindowStart] = new SystemSetting
        {
            SettingKey = SettingsService.KeyWindowStart,
            SettingValue = Format(now.AddHours(-1)),
            UpdatedAt = now,
        };
        _repo.Map[SettingsService.KeyWindowEnd] = new SystemSetting
        {
            SettingKey = SettingsService.KeyWindowEnd,
            SettingValue = Format(now.AddHours(1)),
            UpdatedAt = now,
        };
        _repo.Map[SettingsService.KeyMaxCredits] = new SystemSetting
        {
            SettingKey = SettingsService.KeyMaxCredits,
            SettingValue = "30",
            UpdatedAt = now,
        };

        var dto = await _service.GetAsync();

        Assert.Equal("2026-2027 学年第一学期", dto.Term);
        Assert.NotNull(dto.SelectionWindowStart);
        Assert.NotNull(dto.SelectionWindowEnd);
        Assert.Equal(30m, dto.MaxCredits);
        Assert.Equal(now, dto.UpdatedAt);
    }

    [Fact]
    public async Task UpdateAsync_TermTooLong_Throws()
    {
        var request = new UpdateSettingsRequest { Term = new string('学', 51) };

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.UpdateAsync(request));
        Assert.Contains("学期名称不能超过 50 个字符", ex.Message);
    }

    [Fact]
    public async Task UpdateAsync_OnlyStartWithoutEnd_Throws()
    {
        var request = new UpdateSettingsRequest
        {
            Term = "2026-2027 学年第一学期",
            SelectionWindowStart = Format(DateTime.Now.AddHours(-1)),
            SelectionWindowEnd = null,
        };

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.UpdateAsync(request));
        Assert.Contains("同时填写", ex.Message);
    }

    [Fact]
    public async Task UpdateAsync_EndNotAfterStart_Throws()
    {
        var now = DateTime.Now;
        var request = new UpdateSettingsRequest
        {
            Term = "2026-2027 学年第一学期",
            SelectionWindowStart = Format(now),
            SelectionWindowEnd = Format(now.AddHours(-1)),
        };

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.UpdateAsync(request));
        Assert.Contains("结束时间必须晚于开始时间", ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public async Task UpdateAsync_MaxCreditsOutOfRange_Throws(decimal credits)
    {
        var request = new UpdateSettingsRequest { Term = "学期", MaxCredits = credits };

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.UpdateAsync(request));
        Assert.Contains("1~60", ex.Message);
    }

    [Fact]
    public async Task UpdateAsync_NullMaxCredits_Allowed()
    {
        var request = new UpdateSettingsRequest { Term = "2026-2027 学年第一学期", MaxCredits = null };

        await _service.UpdateAsync(request);

        var dto = await _service.GetAsync();
        Assert.Equal("2026-2027 学年第一学期", dto.Term);
        Assert.Null(dto.MaxCredits);
    }

    [Fact]
    public async Task UpdateAsync_Valid_WritesFourKeysAndRoundTrips()
    {
        var now = DateTime.Now;
        var request = new UpdateSettingsRequest
        {
            Term = "  2026-2027 学年第一学期  ",
            SelectionWindowStart = Format(now.AddHours(-1)),
            SelectionWindowEnd = Format(now.AddHours(2)),
            MaxCredits = 25.5m,
        };

        await _service.UpdateAsync(request);

        Assert.Equal(4, _repo.Map.Count);
        var dto = await _service.GetAsync();
        Assert.Equal("2026-2027 学年第一学期", dto.Term);
        Assert.NotNull(dto.SelectionWindowStart);
        Assert.NotNull(dto.SelectionWindowEnd);
        Assert.Equal(25.5m, dto.MaxCredits);
    }

    [Fact]
    public async Task BuildRulesAsync_UnconfiguredWindow_OpenAndFreeMessage()
    {
        var rules = await _service.BuildRulesAsync(0m);

        Assert.True(rules.WindowOpen);
        Assert.False(rules.WindowConfigured);
        Assert.Contains("未设置选课时间窗口", rules.Message);
        Assert.Null(rules.RemainingCredits);
    }

    [Fact]
    public async Task BuildRulesAsync_InProgressWithDeadline_Open()
    {
        var now = DateTime.Now;
        await _service.UpdateAsync(new UpdateSettingsRequest
        {
            Term = "学期",
            SelectionWindowStart = Format(now.AddHours(-1)),
            SelectionWindowEnd = Format(now.AddHours(1)),
            MaxCredits = 30m,
        });

        var rules = await _service.BuildRulesAsync(20m);

        Assert.True(rules.WindowOpen);
        Assert.True(rules.WindowConfigured);
        Assert.Contains("选课进行中", rules.Message);
        Assert.Equal(10m, rules.RemainingCredits);
    }

    [Fact]
    public async Task BuildRulesAsync_NotStarted_Closed()
    {
        var now = DateTime.Now;
        await _service.UpdateAsync(new UpdateSettingsRequest
        {
            Term = "学期",
            SelectionWindowStart = Format(now.AddHours(1)),
            SelectionWindowEnd = Format(now.AddHours(2)),
        });

        var rules = await _service.BuildRulesAsync(0m);

        Assert.False(rules.WindowOpen);
        Assert.Contains("尚未开始", rules.Message);
    }

    [Fact]
    public async Task BuildRulesAsync_ClosedPastWindow_Closed()
    {
        var now = DateTime.Now;
        await _service.UpdateAsync(new UpdateSettingsRequest
        {
            Term = "学期",
            SelectionWindowStart = Format(now.AddHours(-2)),
            SelectionWindowEnd = Format(now.AddHours(-1)),
        });

        var rules = await _service.BuildRulesAsync(0m);

        Assert.False(rules.WindowOpen);
        Assert.Contains("截止", rules.Message);
    }

    [Fact]
    public async Task BuildRulesAsync_CreditsExceedingLimit_RemainingClampedToZero()
    {
        var now = DateTime.Now;
        await _service.UpdateAsync(new UpdateSettingsRequest
        {
            Term = "学期",
            SelectionWindowStart = Format(now.AddHours(-1)),
            SelectionWindowEnd = Format(now.AddHours(1)),
            MaxCredits = 20m,
        });

        var rules = await _service.BuildRulesAsync(35m);

        Assert.Equal(0m, rules.RemainingCredits);
    }
}
