using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;

namespace StudentScore.Application.Tests;

/// <summary>
/// 全局搜索服务单元测试：覆盖空关键词、各角色分组与字段映射、limit 截断与 Total 语义、未知角色。
/// 使用内存替身仓储，不依赖数据库。
/// </summary>
public class SearchServiceTests
{
    private readonly FakeCurrentUser _current = new();
    private readonly InMemorySearchRepository _search = new();
    private readonly InMemoryMarkRepository _marks;
    private readonly InMemoryCourseRepository _courses = new();
    private readonly InMemoryAnnouncementRepository _announcements = new();
    private readonly InMemoryCourseTeacherRepository _courseTeachers = new();
    private readonly SearchService _service;

    public SearchServiceTests()
    {
        _marks = new InMemoryMarkRepository { Courses = _courses };
        _service = new SearchService(_current, _search, _marks, _announcements, _courseTeachers);
    }

    private void SeedAdminRows()
    {
        _search.Students.Add(new SearchStudentRow
        {
            Sno = "2026001",
            Name = "测试学生",
            MajorName = "计算机科学与技术",
        });
        _search.Courses.Add(new SearchCourseRow
        {
            CourseID = "10000001",
            CourseName = "测试课程",
            Hours = 64,
            Credit = 3m,
            Capacity = 120,
            EnrolledCount = 30,
        });
        _search.Majors.Add(new SearchMajorRow
        {
            MajorID = "CS",
            MajorName = "测试专业",
        });
        _search.Accounts.Add(new SearchUserRow
        {
            UserID = 1,
            LoginName = "admin",
            Name = "测试账号",
            RoleName = RoleNames.Admin,
            IsAvailable = true,
        });
        _announcements.Items.Add(new Announcement
        {
            AnnouncementID = 1,
            Title = "测试公告",
            Category = "选课安排",
            PublisherName = "管理员",
            Status = "Published",
            PublishedAt = new DateTime(2026, 12, 18),
            UpdatedAt = new DateTime(2026, 12, 18),
        });
    }

    [Fact]
    public async Task SearchAsync_空关键词_返回空分组()
    {
        _current.RoleName = RoleNames.Admin;

        var result = await _service.SearchAsync("   ");

        Assert.Equal(string.Empty, result.Keyword);
        Assert.Equal(0, result.Total);
        Assert.Empty(result.Groups);
    }

    [Fact]
    public async Task SearchAsync_管理员_返回五类分组且字段映射正确()
    {
        SeedAdminRows();
        _current.RoleName = RoleNames.Admin;

        var result = await _service.SearchAsync("测试");

        var keys = result.Groups.Select(g => g.Key).ToList();
        Assert.Equal(["student", "course", "major", "account", "announcement"], keys);

        var student = result.Groups.First(g => g.Key == "student").Items[0];
        Assert.Equal("student:2026001", student.ID);
        Assert.Equal("测试学生", student.Title);
        Assert.Equal("计算机科学与技术 · 2026001", student.Subtitle);
        Assert.Equal("学生", student.Meta);
        Assert.Equal("/basic/student", student.Route);
        Assert.Equal("2026001", student.Query!["sno"]);

        var course = result.Groups.First(g => g.Key == "course").Items[0];
        Assert.Equal("course:10000001", course.ID);
        Assert.Equal("测试课程", course.Title);
        Assert.Equal("10000001 · 3 学分 · 64 学时", course.Subtitle);
        Assert.Equal("容量 120", course.Meta);
        Assert.Equal("/basic/course", course.Route);
        Assert.Equal("10000001", course.Query!["courseId"]);

        var major = result.Groups.First(g => g.Key == "major").Items[0];
        Assert.Equal("major:CS", major.ID);
        Assert.Equal("测试专业", major.Title);
        Assert.Equal("专业编号 CS", major.Subtitle);
        Assert.Equal("/basic/major", major.Route);
        Assert.Equal("测试专业", major.Query!["keyword"]);

        var account = result.Groups.First(g => g.Key == "account").Items[0];
        Assert.Equal("account:1", account.ID);
        Assert.Equal("测试账号", account.Title);
        Assert.Equal("系统管理员 · 登录名 admin", account.Subtitle);
        Assert.Equal("启用", account.Meta);
        Assert.Equal("/system/admin", account.Route);
        Assert.Equal("admin", account.Query!["keyword"]);

        var announcement = result.Groups.First(g => g.Key == "announcement").Items[0];
        Assert.Equal("announcement:1", announcement.ID);
        Assert.Equal("测试公告", announcement.Title);
        Assert.Equal("选课安排 · 管理员 · 2026-12-18", announcement.Subtitle);
        Assert.Equal("已发布", announcement.Meta);
        Assert.Equal("/notice", announcement.Route);
        Assert.Equal("1", announcement.Query!["id"]);
    }

    [Fact]
    public async Task SearchAsync_教师_只返回课程与公告且课程路由为成绩录入()
    {
        SeedAdminRows();
        _current.RoleName = RoleNames.Teacher;
        _current.UserId = 7;
        _courseTeachers.Bind("10000001", 7);   // 该教师仅任教 10000001

        var result = await _service.SearchAsync("测试");

        var keys = result.Groups.Select(g => g.Key).ToList();
        Assert.Equal(["course", "announcement"], keys);

        var course = result.Groups.First(g => g.Key == "course").Items[0];
        Assert.Equal("/score/entry", course.Route);
        Assert.Equal("10000001", course.Query!["courseId"]);

        Assert.Equal("announcement:1", result.Groups.First(g => g.Key == "announcement").Items[0].ID);
    }

    [Fact]
    public async Task SearchAsync_学生_只返回自己的课程与公告并标记计划内计划外()
    {
        _courses.Courses.AddRange(
        [
            new Course { CourseID = "10000001", CourseName = "数据结构", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Locked },
            new Course { CourseID = "10000002", CourseName = "高等数学", Hours = 64, Credit = 5m, GradeStatus = GradeStatuses.Locked },
        ]);
        _marks.Marks.AddRange(
        [
            new Mark { Sno = "2026001", CourseID = "10000001", MarkValue = 85 },
            new Mark { Sno = "2026001", CourseID = "10000002" },
            // 其他学生的课程，不应出现在本人结果中。
            new Mark { Sno = "2026002", CourseID = "10000001" },
        ]);
        _marks.PlanPairs.Add(("2026001", "10000001"));
        _announcements.Items.Add(new Announcement
        {
            AnnouncementID = 1,
            Title = "100000 学生可见公告",
            Category = "教务通知",
            PublisherName = "管理员",
            Status = "Published",
            PublishedAt = new DateTime(2026, 12, 18),
            UpdatedAt = new DateTime(2026, 12, 18),
        });

        _current.RoleName = RoleNames.Student;
        _current.Sno = "2026001";

        var result = await _service.SearchAsync("100000");

        var keys = result.Groups.Select(g => g.Key).ToList();
        Assert.Equal(["score", "announcement"], keys);

        var score = result.Groups.First(g => g.Key == "score");
        Assert.Equal(2, score.Total);

        var planned = score.Items.First(i => i.ID == "score:10000001");
        Assert.Equal("10000001 · 已出分 85 · 3 学分", planned.Subtitle);
        Assert.Equal("计划内", planned.Meta);
        Assert.Equal("/score/transcript", planned.Route);

        var optional = score.Items.First(i => i.ID == "score:10000002");
        Assert.Equal("10000002 · 待出分 · 5 学分", optional.Subtitle);
        Assert.Equal("计划外", optional.Meta);

        Assert.Equal("announcement:1", result.Groups.First(g => g.Key == "announcement").Items[0].ID);
    }

    [Fact]
    public async Task SearchAsync_limit_截断条目但分组Total保留完整命中数()
    {
        _search.Students.AddRange(
        [
            new SearchStudentRow { Sno = "2026001", Name = "学生甲", MajorName = "计算机" },
            new SearchStudentRow { Sno = "2026002", Name = "学生乙", MajorName = "计算机" },
            new SearchStudentRow { Sno = "2026003", Name = "学生丙", MajorName = "计算机" },
        ]);
        _current.RoleName = RoleNames.Admin;

        var result = await _service.SearchAsync("学生", limit: 2);

        var group = Assert.Single(result.Groups);
        Assert.Equal("student", group.Key);
        Assert.Equal(3, group.Total);
        Assert.Equal(2, group.Items.Count);
        Assert.Equal(2, result.Total);
    }

    [Fact]
    public async Task SearchAsync_未知角色_不返回分组()
    {
        SeedAdminRows();
        _current.RoleName = "访客";

        var result = await _service.SearchAsync("测试");

        Assert.Empty(result.Groups);
        Assert.Equal(0, result.Total);
    }
}
