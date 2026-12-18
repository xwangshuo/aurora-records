using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>
/// 单门课程成绩统计服务单元测试：覆盖均分、及格率、最高/最低分与五个分数段的口径与边界。
/// </summary>
public class CourseStatsServiceTests
{
    private const string CourseId = "10000001";

    private readonly InMemoryCourseRepository _courses = new();
    private readonly InMemoryStudentRepository _students = new();
    private readonly InMemoryMarkRepository _marks;
    private readonly FakeCurrentUser _current = new() { RoleName = RoleNames.Admin, UserId = 1 };
    private readonly InMemoryCourseTeacherRepository _courseTeachers = new();
    private readonly CourseStatsService _service;

    public CourseStatsServiceTests()
    {
        _courses.Courses.Add(new Course { CourseID = CourseId, CourseName = "C语言程序设计", Hours = 64, Credit = 4m });
        _courses.Courses.Add(new Course { CourseID = "10000002", CourseName = "高等数学", Hours = 64, Credit = 5m });
        _marks = new InMemoryMarkRepository { Courses = _courses, Students = _students };
        _service = new CourseStatsService(_courses, _marks, _courseTeachers, _current);
    }

    /// <summary>为测试课程批量造学生与成绩（null 表示未出分）。</summary>
    private void Seed(params int?[] marks)
    {
        for (var i = 0; i < marks.Length; i++)
        {
            var sno = $"2026{i + 1:000}";
            _students.Students.Add(new Student { Sno = sno, Name = $"学生{i + 1}", MajorID = "1001" });
            _marks.Marks.Add(new Mark { Sno = sno, CourseID = CourseId, MarkValue = marks[i] });
        }
    }

    private static Dictionary<string, int> BandMap(IEnumerable<StudentScore.Application.Dtos.Dashboard.NameValueDto> bands) =>
        bands.ToDictionary(b => b.Name, b => b.Value);

    [Fact]
    public async Task GetCourseStatsAsync_有成绩_计算均分及格率最高最低与分数段()
    {
        Seed(95, 85, 75, 65, 55, 45, null, null);

        var result = await _service.GetCourseStatsAsync(CourseId);

        Assert.Equal(CourseId, result.CourseID);
        Assert.Equal("C语言程序设计", result.CourseName);
        Assert.Equal(8, result.TotalCount);
        Assert.Equal(6, result.GradedCount);
        Assert.Equal(2, result.UngradedCount);
        Assert.Equal(70m, result.AverageScore);       // (95+85+75+65+55+45)/6 = 70
        Assert.Equal(66.67m, result.PassRate);        // 4/6 = 66.67%
        Assert.Equal(95, result.MaxScore);
        Assert.Equal(45, result.MinScore);

        var bands = BandMap(result.Bands);
        Assert.Equal(new[] { "90-100", "80-89", "70-79", "60-69", "不及格" }, result.Bands.Select(b => b.Name).ToArray());
        Assert.Equal(1, bands["90-100"]);
        Assert.Equal(1, bands["80-89"]);
        Assert.Equal(1, bands["70-79"]);
        Assert.Equal(1, bands["60-69"]);
        Assert.Equal(2, bands["不及格"]);
    }

    [Fact]
    public async Task GetCourseStatsAsync_全部未出分_返回零值且五个分段均为0()
    {
        Seed(null, null, null);

        var result = await _service.GetCourseStatsAsync(CourseId);

        Assert.Equal(3, result.TotalCount);
        Assert.Equal(0, result.GradedCount);
        Assert.Equal(3, result.UngradedCount);
        Assert.Equal(0m, result.AverageScore);
        Assert.Equal(0m, result.PassRate);
        Assert.Equal(0, result.MaxScore);
        Assert.Equal(0, result.MinScore);
        Assert.Equal(new[] { "90-100", "80-89", "70-79", "60-69", "不及格" }, result.Bands.Select(b => b.Name).ToArray());
        Assert.All(result.Bands, b => Assert.Equal(0, b.Value));
    }

    [Fact]
    public async Task GetCourseStatsAsync_只有一门满分_及格率100且落在90_100分段()
    {
        Seed(100);

        var result = await _service.GetCourseStatsAsync(CourseId);

        Assert.Equal(1, result.TotalCount);
        Assert.Equal(1, result.GradedCount);
        Assert.Equal(0, result.UngradedCount);
        Assert.Equal(100m, result.AverageScore);
        Assert.Equal(100m, result.PassRate);
        Assert.Equal(100, result.MaxScore);
        Assert.Equal(100, result.MinScore);

        var bands = BandMap(result.Bands);
        Assert.Equal(1, bands["90-100"]);
        Assert.Equal(0, bands["不及格"]);
    }

    [Fact]
    public async Task GetCourseStatsAsync_60分与59分边界_按及格门数计算及格率()
    {
        Seed(60, 59, 60, 59);

        var result = await _service.GetCourseStatsAsync(CourseId);

        Assert.Equal(4, result.GradedCount);
        Assert.Equal(59.5m, result.AverageScore);
        Assert.Equal(50m, result.PassRate);
        Assert.Equal(60, result.MaxScore);
        Assert.Equal(59, result.MinScore);

        var bands = BandMap(result.Bands);
        Assert.Equal(2, bands["60-69"]);
        Assert.Equal(2, bands["不及格"]);
        Assert.Equal(0, bands["90-100"]);
    }

    [Fact]
    public async Task GetCourseStatsAsync_非整除结果_均分与及格率保留两位小数()
    {
        Seed(60, 60, 59);

        var result = await _service.GetCourseStatsAsync(CourseId);

        // 均分 (60+60+59)/3 = 59.666… → 59.67；及格 2/3 = 66.666…% → 66.67
        Assert.Equal(59.67m, result.AverageScore);
        Assert.Equal(66.67m, result.PassRate);
    }

    [Fact]
    public async Task GetCourseStatsAsync_只统计指定课程_其他课程成绩不影响结果()
    {
        Seed(80, 90);
        // 另一门课程挂科学分记录，不应计入本课程统计
        _marks.Marks.Add(new Mark { Sno = "2026001", CourseID = "10000002", MarkValue = 30 });

        var result = await _service.GetCourseStatsAsync(CourseId);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.GradedCount);
        Assert.Equal(85m, result.AverageScore);
        Assert.Equal(100m, result.PassRate);
        Assert.Equal(80, result.MinScore);
    }

    [Fact]
    public async Task GetCourseStatsAsync_课程不存在_抛404()
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.GetCourseStatsAsync("99999999"));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("课程不存在。", ex.Message);
    }
}