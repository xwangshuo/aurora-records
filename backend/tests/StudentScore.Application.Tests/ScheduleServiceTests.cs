using StudentScore.Application.Dtos.Schedules;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>
/// 课程时间表服务单元测试：覆盖按角色取课表、排课校验（星期/节次/教室/周次/重复/上限）、
/// 整体覆盖语义与事务回滚分支。使用内存替身仓储，不依赖数据库。
/// </summary>
public class ScheduleServiceTests
{
    private readonly FakeCurrentUser _current = new() { RoleName = RoleNames.Admin, UserId = 1 };
    private readonly InMemoryCourseRepository _courses = new();
    private readonly InMemoryCourseTeacherRepository _courseTeachers = new();
    private readonly InMemoryCourseScheduleRepository _schedules = new();
    private readonly InMemoryMarkRepository _marks;
    private readonly FakeUnitOfWork _uow = new();
    private readonly ScheduleService _service;

    public ScheduleServiceTests()
    {
        _marks = new InMemoryMarkRepository { Courses = _courses };
        _service = new ScheduleService(_current, _courses, _courseTeachers, _schedules, _marks, _uow);

        _courses.Courses.AddRange(
        [
            new Course { CourseID = "10000001", CourseName = "C语言程序设计", Hours = 64, Credit = 4m },
            new Course { CourseID = "10000002", CourseName = "高等数学", Hours = 64, Credit = 5m },
            new Course { CourseID = "10000003", CourseName = "数据结构", Hours = 48, Credit = 3m },
        ]);
    }

    private static ScheduleSlotInput Slot(
        int weekday = 1,
        int start = 1,
        int end = 2,
        string classroom = "教A-101",
        string weekRange = "1-16周") => new()
        {
            Weekday = weekday,
            StartSection = start,
            EndSection = end,
            Classroom = classroom,
            WeekRange = weekRange,
        };

    private static CourseSchedule Stored(
        int id,
        string courseId,
        int weekday,
        int start,
        int end,
        string classroom = "教A-201",
        string weekRange = "1-16周") => new()
        {
            ScheduleID = id,
            CourseID = courseId,
            Weekday = weekday,
            StartSection = start,
            EndSection = end,
            Classroom = classroom,
            WeekRange = weekRange,
        };

    // ---------------------------------------------------------------------
    // 读取课表
    // ---------------------------------------------------------------------

    [Fact]
    public async Task GetTimetableAsync_学生_只返回已选课程的排课并按星期节次排序()
    {
        _current.RoleName = RoleNames.Student;
        _current.Sno = "2026001";
        _marks.Marks.AddRange(
        [
            new Mark { Sno = "2026001", CourseID = "10000001" },
            new Mark { Sno = "2026001", CourseID = "10000002" },
        ]);
        _schedules.Schedules.AddRange(
        [
            Stored(1, "10000001", 3, 3, 4),
            Stored(2, "10000001", 1, 1, 2),
            Stored(3, "10000002", 2, 1, 2),
            Stored(4, "10000003", 4, 1, 2), // 未选课程，不应出现
            Stored(5, "10000001", 1, 5, 6), // 与 1-2 节同一天但开始节次更晚，应排在其后
        ]);

        var result = await _service.GetTimetableAsync();

        Assert.Equal(RoleNames.Student, result.Role);
        Assert.Equal(4, result.Slots.Count);
        Assert.DoesNotContain(result.Slots, s => s.CourseID == "10000003");
        Assert.Equal(
            new (int Weekday, int Start)[]
            {
                (1, 1), (1,5), (2, 1), (3, 3),
            },
            result.Slots.Select(s => (s.Weekday, s.StartSection)).ToArray());

        var first = result.Slots[0];
        Assert.Equal("10000001", first.CourseID);
        Assert.Equal("C语言程序设计", first.CourseName);
        Assert.Equal(4m, first.Credit);
        Assert.Equal("教A-201", first.Classroom);
        Assert.Equal("1-16周", first.WeekRange);
    }

    [Theory]
    [InlineData(RoleNames.Teacher)]
    [InlineData(RoleNames.Admin)]
    public async Task GetTimetableAsync_教师与管理员_管理员全校_教师仅本人任课课程(string role)
    {
        _current.RoleName = role;
        if (role == RoleNames.Teacher)
        {
            // 教师仅任教 10000001 与 10000003，不应看到 10000002。
            _current.UserId = 7;
            _courseTeachers.Bind("10000001", 7);
            _courseTeachers.Bind("10000003", 7);
        }

        _schedules.Schedules.AddRange(
        [
            Stored(1, "10000001", 1, 1, 2),
            Stored(2, "10000002", 2, 1, 2),
            Stored(3, "10000003", 3, 1, 2),
        ]);

        var result = await _service.GetTimetableAsync();

        Assert.Equal(role, result.Role);
        if (role == RoleNames.Teacher)
        {
            Assert.Equal(2, result.Slots.Count);
            Assert.Equal(new[] { "10000001", "10000003" }, result.Slots.Select(s => s.CourseID).ToArray());
        }
        else
        {
            Assert.Equal(3, result.Slots.Count);
            Assert.Equal(new[] { "10000001", "10000002", "10000003" }, result.Slots.Select(s => s.CourseID).ToArray());
        }
    }

    [Fact]
    public async Task GetCourseScheduleAsync_教师非任课课程_抛403()
    {
        _current.RoleName = RoleNames.Teacher;
        _current.UserId = 7;
        _courseTeachers.Bind("10000002", 7);

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.GetCourseScheduleAsync("10000001"));

        Assert.Equal(403, ex.StatusCode);
        Assert.Contains("不是该课程的任课教师", ex.Message);
    }

    [Fact]
    public async Task SaveCourseScheduleAsync_非管理员_抛403()
    {
        _current.RoleName = RoleNames.Teacher;
        _current.UserId = 7;
        _courseTeachers.Bind("10000001", 7);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SaveCourseScheduleAsync("10000001", new SaveCourseScheduleRequest { Slots = [Slot()] }));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task GetTimetableAsync_学生账号未关联学号_抛403()
    {
        _current.RoleName = RoleNames.Student;
        _current.Sno = null;

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.GetTimetableAsync());

        Assert.Equal(403, ex.StatusCode);
        Assert.Contains("未关联学号", ex.Message);
    }

    [Fact]
    public async Task GetCourseScheduleAsync_课程存在_返回课程名与全部时间段()
    {
        _schedules.Schedules.AddRange(
        [
            Stored(1, "10000001", 3, 3, 4),
            Stored(2, "10000001", 1, 1, 2),
        ]);

        var result = await _service.GetCourseScheduleAsync("10000001");

        Assert.Equal("10000001", result.CourseID);
        Assert.Equal("C语言程序设计", result.CourseName);
        Assert.Equal(2, result.Slots.Count);
        Assert.Equal((1, 1, 2), (result.Slots[0].Weekday, result.Slots[0].StartSection, result.Slots[0].EndSection));
        Assert.Equal((3, 3, 4), (result.Slots[1].Weekday, result.Slots[1].StartSection, result.Slots[1].EndSection));
    }

    [Fact]
    public async Task GetCourseScheduleAsync_课程不存在_抛404()
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.GetCourseScheduleAsync("99999999"));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("课程不存在。", ex.Message);
    }

    // ---------------------------------------------------------------------
    // 保存排课：正常路径
    // ---------------------------------------------------------------------

    [Fact]
    public async Task SaveCourseScheduleAsync_合法排课_整体覆盖并提交事务()
    {
        _current.RoleName = RoleNames.Admin;
        _schedules.Schedules.AddRange(
        [
            Stored(9, "10000001", 5, 5, 6), // 旧排课，应被整体覆盖
            Stored(10, "10000002", 1, 1, 2), // 其他课程，不应被影响
        ]);

        var result = await _service.SaveCourseScheduleAsync("10000001", new SaveCourseScheduleRequest
        {
            Slots =
            [
                Slot(1, 1, 2, " 教A-101 ", " 1-16周 "),
                Slot(3, 3, 4, "教A-101", "1-16周"),
            ],
        });

        Assert.Equal("10000001", result.CourseID);
        Assert.Equal("C语言程序设计", result.CourseName);
        Assert.Equal(2, result.Slots.Count);
        Assert.All(result.Slots, s => Assert.True(s.ScheduleID > 0));
        Assert.Equal("教A-101", result.Slots[0].Classroom);
        Assert.Equal("1-16周", result.Slots[0].WeekRange);
        Assert.Equal(new[] { (1, 1), (3, 3) }, result.Slots.Select(s => (s.Weekday, s.StartSection)).ToArray());

        // 旧排课被删除，其他课程的排课保持不变
        Assert.DoesNotContain(_schedules.Schedules, s => s.CourseID == "10000001" && s.Weekday == 5);
        Assert.Contains(_schedules.Schedules, s => s.CourseID == "10000002");
        Assert.Equal(1, _schedules.DeleteByCourseCount);
        Assert.Equal(1, _schedules.AddRangeCount);

        // 事务边界：Begin → Commit，未回滚
        Assert.Equal(1, _uow.BeginCount);
        Assert.Equal(1, _uow.CommitCount);
        Assert.Equal(0, _uow.RollbackCount);
    }

    [Fact]
    public async Task SaveCourseScheduleAsync_空数组_清空该课程全部排课()
    {
        _current.RoleName = RoleNames.Admin;
        _schedules.Schedules.AddRange(
        [
            Stored(1, "10000001", 1, 1, 2),
            Stored(2, "10000001", 3, 3, 4),
        ]);

        var result = await _service.SaveCourseScheduleAsync("10000001", new SaveCourseScheduleRequest { Slots = [] });

        Assert.Empty(result.Slots);
        Assert.DoesNotContain(_schedules.Schedules, s => s.CourseID == "10000001");
        Assert.Equal(1, _uow.CommitCount);
        Assert.Equal(0, _uow.RollbackCount);
    }

    [Fact]
    public async Task SaveCourseScheduleAsync_课程不存在_抛404()
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SaveCourseScheduleAsync("99999999", new SaveCourseScheduleRequest { Slots = [Slot()] }));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("课程不存在。", ex.Message);
        Assert.Equal(0, _uow.BeginCount);
        Assert.Equal(0, _schedules.AddRangeCount);
    }

    // ---------------------------------------------------------------------
    // 保存排课：校验规则
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(-1)]
    public async Task SaveCourseScheduleAsync_星期非法_抛业务异常(int weekday)
    {
        _current.RoleName = RoleNames.Admin;

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SaveCourseScheduleAsync("10000001", new SaveCourseScheduleRequest { Slots = [Slot(weekday: weekday)] }));

        Assert.Equal("星期必须在周一到周日之间。", ex.Message);
        Assert.Equal(0, _uow.BeginCount);
    }

    [Theory]
    [InlineData(0, 1, "节次必须在第 1 到第 12 节之间。")]
    [InlineData(1, 13, "节次必须在第 1 到第 12 节之间。")]
    [InlineData(12, 5, "结束节次不能早于开始节次。")]
    [InlineData(5, 3, "结束节次不能早于开始节次。")]
    public async Task SaveCourseScheduleAsync_节次非法_抛业务异常(int start, int end, string expectedMessage)
    {
        _current.RoleName = RoleNames.Admin;

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SaveCourseScheduleAsync("10000001", new SaveCourseScheduleRequest { Slots = [Slot(start: start, end: end)] }));

        Assert.Equal(expectedMessage, ex.Message);
        Assert.Equal(0, _uow.BeginCount);
    }

    [Theory]
    [InlineData("", "1-16周", "请填写上课教室。")]
    [InlineData("教A-101-教A-101-教A-101-教A-101-教A-101", "1-16周", "教室名称不能超过 20 个字符。")]
    [InlineData("教A-101", "", "请填写上课周次，例如 1-16周。")]
    [InlineData("教A-101", "1-16周-1-16周-1-16周-1-16周-1-16周-1-16周", "周次说明不能超过 20 个字符。")]
    public async Task SaveCourseScheduleAsync_教室或周次非法_抛业务异常(string classroom, string weekRange, string expectedMessage)
    {
        _current.RoleName = RoleNames.Admin;

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SaveCourseScheduleAsync(
                "10000001",
                new SaveCourseScheduleRequest { Slots = [Slot(classroom: classroom, weekRange: weekRange)] }));

        Assert.Equal(expectedMessage, ex.Message);
        Assert.Equal(0, _uow.BeginCount);
    }

    [Fact]
    public async Task SaveCourseScheduleAsync_同一天同一开始节次重复_抛业务异常()
    {
        _current.RoleName = RoleNames.Admin;

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SaveCourseScheduleAsync("10000001", new SaveCourseScheduleRequest
            {
                Slots = [Slot(2, 3, 4), Slot(2, 3, 5)],
            }));

        Assert.Contains("星期二", ex.Message);
        Assert.Contains("第 3 节", ex.Message);
        Assert.Contains("重复", ex.Message);
        Assert.Equal(0, _uow.BeginCount);
        Assert.Equal(0, _schedules.DeleteByCourseCount);
    }

    [Fact]
    public async Task SaveCourseScheduleAsync_超过12个时间段_抛业务异常()
    {
        _current.RoleName = RoleNames.Admin;
        var slots = Enumerable.Range(0, 13)
            .Select(i => Slot(i / 2 + 1, i % 2 * 2 + 1, i % 2 * 2 + 2))
            .ToList();

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SaveCourseScheduleAsync("10000001", new SaveCourseScheduleRequest { Slots = slots }));

        Assert.Equal("一门课程最多安排 12 个时间段。", ex.Message);
        Assert.Equal(0, _uow.BeginCount);
    }

    // ---------------------------------------------------------------------
    // 保存排课：事务回滚
    // ---------------------------------------------------------------------

    [Fact]
    public async Task SaveCourseScheduleAsync_写库异常_回滚事务并抛出()
    {
        _current.RoleName = RoleNames.Admin;
        _schedules.FailOnAdd = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.SaveCourseScheduleAsync("10000001", new SaveCourseScheduleRequest { Slots = [Slot()] }));

        Assert.Equal(1, _uow.BeginCount);
        Assert.Equal(0, _uow.CommitCount);
        Assert.Equal(1, _uow.RollbackCount);
    }
}