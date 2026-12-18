using StudentScore.Application.Dtos.Audit;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>操作日志服务：记录规范化、详情截断、查询过滤与分页单元测试。</summary>
public class AuditServiceTests
{
    private readonly InMemoryAuditLogRepository _repo = new();
    private readonly AuditService _service;

    public AuditServiceTests()
    {
        _service = new AuditService(_repo);
    }

    private async Task<AuditLog> AddLogAsync(
        string action,
        string detail,
        bool success,
        DateTime createdAt,
        string loginName = "admin")
    {
        var log = new AuditLog
        {
            Action = action,
            Detail = detail,
            Success = success,
            CreatedAt = createdAt,
            LoginName = loginName,
            Method = "POST",
            Path = "/api/x",
            StatusCode = success ? 200 : 500,
        };
        await _repo.AddAsync(log);
        return log;
    }

    [Fact]
    public async Task RecordAsync_DefaultCreatedAt_SetsNow()
    {
        var log = new AuditLog { Method = "POST", Path = "/api/x", Action = "新增课程" };

        await _service.RecordAsync(log);

        Assert.NotEqual(default, log.CreatedAt);
        Assert.True((DateTime.Now - log.CreatedAt).TotalSeconds < 5);
    }

    [Fact]
    public async Task RecordAsync_DetailOver300_TruncatedToWithin300()
    {
        var detail = new string('详', 350);
        var log = new AuditLog { Method = "POST", Path = "/api/x", Action = "保存成绩", Detail = detail };

        await _service.RecordAsync(log);

        Assert.True(log.Detail.Length <= 300);
        Assert.Contains("…", log.Detail);
    }

    [Fact]
    public async Task RecordAsync_MissingActionOrPath_Skipped()
    {
        await _service.RecordAsync(new AuditLog { Method = "", Path = "/api/x", Action = "新增课程" });
        await _service.RecordAsync(new AuditLog { Method = "POST", Path = "", Action = "新增课程" });
        await _service.RecordAsync(new AuditLog { Method = "POST", Path = "/api/x", Action = "" });

        Assert.Empty(_repo.Items);
    }

    [Fact]
    public async Task QueryAsync_FiltersKeywordSuccessAndDate_MapsIdToLogId()
    {
        var baseTime = DateTime.Now.AddDays(-1);
        var published = await AddLogAsync("发布公告", "公告正文", true, baseTime, "admin");
        await AddLogAsync("保存成绩", "成绩录入", false, baseTime, "teacher");

        var byKeyword = await _service.QueryAsync(new AuditLogQuery { Keyword = "发布公告" });
        Assert.Equal(1, byKeyword.Total);
        Assert.Equal(published.LogID, byKeyword.Items[0].ID);
        Assert.Equal("发布公告", byKeyword.Items[0].Action);

        var bySuccess = await _service.QueryAsync(new AuditLogQuery { Success = true });
        Assert.Equal(1, bySuccess.Total);
        Assert.Equal(published.LogID, bySuccess.Items[0].ID);

        var byRange = await _service.QueryAsync(new AuditLogQuery
        {
            From = baseTime.AddMinutes(-1),
            To = baseTime.AddMinutes(1),
        });
        Assert.Equal(2, byRange.Total);
    }

    [Fact]
    public async Task QueryAsync_FromGreaterThanTo_Throws()
    {
        var query = new AuditLogQuery
        {
            From = DateTime.Now.AddDays(1),
            To = DateTime.Now,
        };

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.QueryAsync(query));
        Assert.Contains("开始时间不能晚于结束时间", ex.Message);
    }

    [Fact]
    public async Task QueryAsync_PageSizeClampedAndPaginationCorrect()
    {
        var baseTime = DateTime.Now.AddDays(-1);
        for (var i = 0; i < 25; i++)
        {
            await AddLogAsync($"动作{i}", "详情", true, baseTime.AddSeconds(i));
        }

        var first = await _service.QueryAsync(new AuditLogQuery { Page = 1, PageSize = 10 });
        Assert.Equal(25, first.Total);
        Assert.Equal(10, first.Items.Count);

        var third = await _service.QueryAsync(new AuditLogQuery { Page = 3, PageSize = 10 });
        Assert.Equal(5, third.Items.Count);

        var oversized = await _service.QueryAsync(new AuditLogQuery { Page = 1, PageSize = 500 });
        Assert.Equal(25, oversized.Items.Count);
    }
}
