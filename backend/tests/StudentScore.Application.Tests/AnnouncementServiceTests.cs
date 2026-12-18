using StudentScore.Application.Dtos.Announcements;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>
/// 教务公告服务单元测试：覆盖草稿/发布/撤回/删除、可见性与定向公告、校验文案、置顶最新列表、分页与摘要截断。
/// 使用内存替身仓储，不依赖数据库。
/// </summary>
public class AnnouncementServiceTests
{
    private readonly FakeCurrentUser _current = new();
    private readonly InMemoryAnnouncementRepository _announcements = new();
    private readonly FakeAnnouncementPublisher _publisher = new();
    private readonly AnnouncementService _service;

    public AnnouncementServiceTests()
    {
        _current.UserId = 1;
        _current.Name = "管理员";
        _current.LoginName = "admin";
        _service = new AnnouncementService(_announcements, _current, _publisher);
    }

    private static AnnouncementRequest Request(
        string title = "测试公告",
        string category = "选课安排",
        string? targetRole = null,
        string content = "这是公告正文内容。",
        bool pinned = false,
        bool publishNow = false) => new()
    {
        Title = title,
        Category = category,
        TargetRole = targetRole,
        Content = content,
        Pinned = pinned,
        PublishNow = publishNow,
    };

    [Fact]
    public async Task CreateAsync_草稿_不推送_学生列表不可见_管理视图可见()
    {
        var id = await _service.CreateAsync(Request(publishNow: false));

        Assert.Empty(_publisher.Calls);

        _current.RoleName = RoleNames.Student;
        var visible = await _service.GetVisibleAsync(new AnnouncementQuery());
        Assert.Empty(visible.Items);

        var manage = await _service.GetManageAsync(new AnnouncementQuery());
        Assert.Equal(1, manage.Total);
        Assert.Equal("Draft", manage.Items[0].Status);
        Assert.Equal(id, manage.Items[0].ID);
    }

    [Fact]
    public async Task CreateAsync_立即发布_推送一次_学生可见()
    {
        _current.RoleName = RoleNames.Student;

        var id = await _service.CreateAsync(Request(publishNow: true));

        Assert.Single(_publisher.Calls);
        var call = _publisher.Calls[0];
        Assert.Null(call.TargetRole);
        Assert.Equal("测试公告", call.Title);

        var visible = await _service.GetVisibleAsync(new AnnouncementQuery());
        Assert.Equal(1, visible.Total);

        var detail = await _service.GetDetailAsync(id);
        Assert.Equal("Published", detail.Status);
    }

    [Fact]
    public async Task UpdateAsync_草稿_不改状态_不推送()
    {
        var id = await _service.CreateAsync(Request(publishNow: false));

        await _service.UpdateAsync(id, Request(content: "更新后的正文。"));

        Assert.Empty(_publisher.Calls);
        var entity = await _announcements.GetByIdAsync(id);
        Assert.NotNull(entity);
        Assert.Equal("Draft", entity!.Status);
        Assert.Null(entity.PublishedAt);
        Assert.Equal("更新后的正文。", entity.Content);
    }

    [Fact]
    public async Task PublishAsync_已是发布_幂等_不重复推送()
    {
        var id = await _service.CreateAsync(Request(publishNow: true));

        await _service.PublishAsync(id);

        Assert.Single(_publisher.Calls);
    }

    [Fact]
    public async Task WithdrawAsync_撤回后学生列表不可见_详情抛404()
    {
        _current.RoleName = RoleNames.Student;
        var id = await _service.CreateAsync(Request(publishNow: true));

        await _service.WithdrawAsync(id);

        var visible = await _service.GetVisibleAsync(new AnnouncementQuery());
        Assert.Empty(visible.Items);

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.GetDetailAsync(id));
        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("公告不存在或已撤回。", ex.Message);
    }

    [Fact]
    public async Task DeleteAsync_删除后详情抛404()
    {
        var id = await _service.CreateAsync(Request(publishNow: true));

        await _service.DeleteAsync(id);

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.GetDetailAsync(id));
        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("公告不存在。", ex.Message);
    }

    [Theory]
    [InlineData("短", "选课安排", null, "这是公告正文内容。", "公告标题需为 2–100 个字符。")]
    [InlineData("正常标题", "选课安排", null, "   ", "公告内容不能为空。")]
    [InlineData("正常标题", "不存在分类", null, "这是公告正文内容。", "公告分类不正确。")]
    [InlineData("正常标题", "选课安排", "访客", "这是公告正文内容。", "公告目标角色不正确。")]
    public async Task Validate_各类非法输入_抛出对应文案(
        string title, string category, string? targetRole, string content, string expected)
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.CreateAsync(Request(title, category, targetRole, content)));
        Assert.Equal(expected, ex.Message);
    }

    [Fact]
    public async Task Validate_内容超过20000字_抛出对应文案()
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.CreateAsync(Request(content: new string('a', 20001))));
        Assert.Equal("公告内容不能超过 20000 个字符。", ex.Message);
    }

    [Fact]
    public async Task GetVisibleAsync_定向教师公告_学生不可见_教师可见()
    {
        var id = await _service.CreateAsync(Request(publishNow: true, targetRole: RoleNames.Teacher));

        _current.RoleName = RoleNames.Student;
        var studentVisible = await _service.GetVisibleAsync(new AnnouncementQuery());
        Assert.Empty(studentVisible.Items);
        var studentEx = await Assert.ThrowsAsync<BusinessException>(() => _service.GetDetailAsync(id));
        Assert.Equal(404, studentEx.StatusCode);

        _current.RoleName = RoleNames.Teacher;
        var teacherVisible = await _service.GetVisibleAsync(new AnnouncementQuery());
        Assert.Equal(1, teacherVisible.Total);
        var teacherDetail = await _service.GetDetailAsync(id);
        Assert.Equal(RoleNames.Teacher, teacherDetail.TargetRole);
    }

    [Fact]
    public async Task GetLatestAsync_置顶优先_只含已发布可见公告()
    {
        var now = new DateTime(2026, 12, 18, 12, 0, 0);
        _announcements.Items.AddRange(
        [
            new Announcement { Title = "草稿置顶", Category = "教务通知", Content = "正文", Status = "Draft", IsPinned = true, PublisherName = "管理员", CreatedAt = now, UpdatedAt = now },
            new Announcement { Title = "已撤回公告", Category = "教务通知", Content = "正文", Status = "Withdrawn", IsPinned = false, PublisherName = "管理员", CreatedAt = now, UpdatedAt = now },
            new Announcement { Title = "置顶公告", Category = "教务通知", Content = "正文", Status = "Published", IsPinned = true, PublisherName = "管理员", PublishedAt = now, CreatedAt = now, UpdatedAt = now },
            new Announcement { Title = "普通公告", Category = "教务通知", Content = "正文", Status = "Published", IsPinned = false, PublisherName = "管理员", PublishedAt = now.AddHours(-1), CreatedAt = now, UpdatedAt = now },
        ]);

        _current.RoleName = RoleNames.Student;
        var latest = await _service.GetLatestAsync(20);

        Assert.Equal(2, latest.Count);
        Assert.Equal("置顶公告", latest[0].Title);
        Assert.Equal("普通公告", latest[1].Title);
    }

    [Fact]
    public async Task GetVisibleAsync_分页_Total为命中总数_Items为当前页条数()
    {
        var now = new DateTime(2026, 12, 18, 12, 0, 0);
        for (var i = 1; i <= 12; i++)
        {
            _announcements.Items.Add(new Announcement
            {
                Title = $"公告 {i}",
                Category = "教务通知",
                Content = "正文",
                Status = "Published",
                PublisherName = "管理员",
                PublishedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        var page = await _service.GetVisibleAsync(new AnnouncementQuery { Page = 1, PageSize = 10 });
        Assert.Equal(12, page.Total);
        Assert.Equal(10, page.Items.Count);
    }

    [Fact]
    public async Task ToDto_摘要_压缩连续空白_超过80字截断()
    {
        _current.RoleName = RoleNames.Admin;
        var shortId = await _service.CreateAsync(Request(content: "   第一行\n\n  第二行\t第三行   "));
        var shortDto = await _service.GetDetailAsync(shortId);
        Assert.Equal("第一行 第二行 第三行", shortDto.Summary);

        var longId = await _service.CreateAsync(Request(content: new string('x', 100)));
        var longDto = await _service.GetDetailAsync(longId);
        Assert.Equal(81, longDto.Summary.Length);
        Assert.EndsWith("…", longDto.Summary);
    }
}
