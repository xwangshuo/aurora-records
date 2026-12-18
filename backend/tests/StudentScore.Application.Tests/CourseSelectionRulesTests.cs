using System.Globalization;
using StudentScore.Application.Dtos.Selections;
using StudentScore.Application.Dtos.Settings;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>选课规则单元测试：窗口开放、容量、时间冲突、周次重叠、学分上限、退选通道。</summary>
public class CourseSelectionRulesTests
{
    private const string Sno = "2026001";

    private readonly FakeCurrentUser _current = new()
    {
        RoleName = RoleNames.Student,
        Sno = Sno,
    };
    private readonly InMemoryCourseRepository _courses = new();
    private readonly InMemoryMarkRepository _marks;
    private readonly InMemoryCourseScheduleRepository _schedules = new();
    private readonly InMemoryCoursePrerequisiteRepository _prerequisites = new();
    private readonly InMemorySystemSettingRepository _settingsRepo = new();
    private readonly SettingsService _settings;
    private readonly CourseSelectionService _service;

    public CourseSelectionRulesTests()
    {
        _marks = new InMemoryMarkRepository { Courses = _courses };
        _settings = new SettingsService(_settingsRepo);
        _service = new CourseSelectionService(_current, _courses, _marks, _schedules, _prerequisites, _settings);
    }

    private static CourseSchedule Slot(int weekday, int start, int end, string weekRange = "1-16周") =>
        new()
        {
            Weekday = weekday,
            StartSection = start,
            EndSection = end,
            Classroom = "教A-101",
            WeekRange = weekRange,
        };

    private Course AddCourse(string id, string name, int? capacity, decimal credit, params CourseSchedule[] slots)
    {
        var course = new Course
        {
            CourseID = id,
            CourseName = name,
            Hours = 32,
            Credit = credit,
            Capacity = capacity,
        };
        _courses.Courses.Add(course);
        foreach (var slot in slots)
        {
            slot.CourseID = id;
            _schedules.Schedules.Add(slot);
        }

        return course;
    }

    private async Task ConfigurePastWindowAsync()
    {
        var now = DateTime.Now;
        await _settings.UpdateAsync(new UpdateSettingsRequest
        {
            Term = "2026-2027 学年第一学期",
            SelectionWindowStart = now.AddHours(-2).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            SelectionWindowEnd = now.AddHours(-1).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
        });
    }

    [Fact]
    public async Task Select_WindowClosed_RejectedAndNotAdded()
    {
        await ConfigurePastWindowAsync();
        AddCourse("C1", "课程一", null, 3m);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SelectAsync(new SelectCourseRequest { CourseID = "C1" }));

        Assert.Contains("不在选课开放时间", ex.Message);
        Assert.False(await _marks.ExistsAsync(Sno, "C1"));
    }

    [Fact]
    public async Task Select_CapacityFull_RejectedAndNotAdded()
    {
        AddCourse("C1", "课程一", 1, 3m);
        await _marks.AddAsync("2026002", "C1");

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SelectAsync(new SelectCourseRequest { CourseID = "C1" }));

        Assert.Contains("名额已满", ex.Message);
        Assert.False(await _marks.ExistsAsync(Sno, "C1"));
    }

    [Fact]
    public async Task Select_TimeConflict_RejectedAndNotAdded()
    {
        AddCourse("C1", "C语言程序设计", null, 3m, Slot(1, 1, 2));
        AddCourse("C2", "高等数学", null, 3m, Slot(1, 1, 2));
        await _marks.AddAsync(Sno, "C1");

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SelectAsync(new SelectCourseRequest { CourseID = "C2" }));

        Assert.Contains("时间冲突", ex.Message);
        Assert.Contains("已选课程「C语言程序设计」", ex.Message);
        Assert.False(await _marks.ExistsAsync(Sno, "C2"));
    }

    [Fact]
    public async Task Select_WeekRangesNotOverlap_Allowed()
    {
        AddCourse("C1", "课程一", null, 3m, Slot(1, 1, 2, "1-8周"));
        AddCourse("C2", "课程二", null, 3m, Slot(1, 1, 2, "9-16周"));
        await _marks.AddAsync(Sno, "C1");

        await _service.SelectAsync(new SelectCourseRequest { CourseID = "C2" });

        Assert.True(await _marks.ExistsAsync(Sno, "C2"));
    }

    [Fact]
    public async Task Select_CreditLimitExceeded_RejectedAndNotAdded()
    {
        await _settings.UpdateAsync(new UpdateSettingsRequest { Term = "学期", MaxCredits = 2m });
        AddCourse("C1", "课程一", null, 3m);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            _service.SelectAsync(new SelectCourseRequest { CourseID = "C1" }));

        Assert.Contains("超过上限", ex.Message);
        Assert.False(await _marks.ExistsAsync(Sno, "C1"));
    }

    [Fact]
    public async Task Select_NormalCase_SucceedsAndAdded()
    {
        AddCourse("C1", "课程一", null, 3m);

        await _service.SelectAsync(new SelectCourseRequest { CourseID = "C1" });

        Assert.True(await _marks.ExistsAsync(Sno, "C1"));
    }

    [Fact]
    public async Task Available_ReturnsCapacityEnrolledRemainingFullAndConflict()
    {
        // 我的已选课程（不计入可选列表），同时作为冲突参照。
        AddCourse("C1", "C语言程序设计", 2, 3m, Slot(1, 1, 2));
        await _marks.AddAsync(Sno, "C1");
        await _marks.AddAsync("2026002", "C1");

        // 满员候选：容量 1，已选 1。
        AddCourse("C2", "高等数学", 1, 3m, Slot(1, 1, 2));
        await _marks.AddAsync("2026003", "C2");

        // 无排课候选：不限容量。
        AddCourse("C3", "大学英语", null, 2m);

        var available = await _service.GetAvailableCoursesAsync();

        var full = available.First(c => c.CourseID == "C2");
        Assert.Equal(1, full.Capacity);
        Assert.Equal(1, full.EnrolledCount);
        Assert.Equal(0, full.Remaining);
        Assert.True(full.Full);
        Assert.NotNull(full.Conflict);
        Assert.Contains("时间冲突", full.Conflict);

        var open = available.First(c => c.CourseID == "C3");
        Assert.Null(open.Capacity);
        Assert.Equal(0, open.EnrolledCount);
        Assert.Null(open.Remaining);
        Assert.False(open.Full);
        Assert.Null(open.Conflict);
    }

    [Fact]
    public async Task Drop_WindowClosed_Rejected()
    {
        await ConfigurePastWindowAsync();
        AddCourse("C1", "课程一", null, 3m);
        await _marks.AddAsync(Sno, "C1");

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.DropAsync("C1"));

        Assert.Contains("通道已关闭", ex.Message);
        Assert.True(await _marks.ExistsAsync(Sno, "C1"));
    }

    [Fact]
    public async Task Drop_NoConfigWindowAndNoMark_Succeeds()
    {
        AddCourse("C1", "课程一", null, 3m);
        await _marks.AddAsync(Sno, "C1");

        await _service.DropAsync("C1");

        Assert.False(await _marks.ExistsAsync(Sno, "C1"));
    }

    [Fact]
    public async Task Drop_GradedCourse_Rejected()
    {
        AddCourse("C1", "课程一", null, 3m);
        await _marks.AddAsync(Sno, "C1");
        await _marks.UpdateScoreAsync(Sno, "C1", 88);

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.DropAsync("C1"));

        Assert.Contains("已录入成绩", ex.Message);
        Assert.True(await _marks.ExistsAsync(Sno, "C1"));
    }
}
