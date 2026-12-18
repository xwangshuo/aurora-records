using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>
/// 学生学业画像服务单元测试：覆盖画像汇总口径（与成绩单一致）、专业排名（并列同名次、无成绩为 0）、
/// 学业状态判定、分数段分布与权限边界（学生只能看本人）。
/// </summary>
public class StudentProfileServiceTests
{
    private const string C1 = "10000001"; // C语言程序设计，4 学分
    private const string C2 = "10000002"; // 高等数学，3 学分
    private const string C3 = "10000003"; // 数据结构，2 学分

    private readonly FakeCurrentUser _current = new();
    private readonly InMemoryCourseRepository _courses = new();
    private readonly InMemoryStudentRepository _students = new();
    private readonly InMemoryMarkRepository _marks;
    private readonly StudentProfileService _service;

    public StudentProfileServiceTests()
    {
        _courses.Courses.AddRange(
        [
            new Course { CourseID = C1, CourseName = "C语言程序设计", Hours = 64, Credit = 4m, GradeStatus = GradeStatuses.Locked },
            new Course { CourseID = C2, CourseName = "高等数学", Hours = 64, Credit = 3m, GradeStatus = GradeStatuses.Locked },
            new Course { CourseID = C3, CourseName = "数据结构", Hours = 48, Credit = 2m, GradeStatus = GradeStatuses.Locked },
        ]);
        _students.MajorNames["1001"] = "计算机科学与技术";
        _students.MajorNames["1002"] = "软件工程";
        _students.Students.AddRange(
        [
            new Student { Sno = "2026001", Name = "张三", Gender = "男", MajorID = "1001" },
            new Student { Sno = "2026002", Name = "李四", Gender = "女", MajorID = "1001" },
            new Student { Sno = "2026003", Name = "王五", Gender = "男", MajorID = "1001" },
            new Student { Sno = "2026004", Name = "赵六", Gender = "女", MajorID = "1002" },
        ]);
        _marks = new InMemoryMarkRepository { Courses = _courses, Students = _students };
        _marks.PlanPairs.Add(("2026001", C1));
        _marks.PlanPairs.Add(("2026001", C2));

        SetMarks("2026001", (C1, 90), (C2, 80));   // 均分 85
        SetMarks("2026002", (C1, 85), (C2, 70));   // 均分 77.5
        SetMarks("2026003", (C1, null), (C2, null)); // 无成绩
        SetMarks("2026004", (C1, 95));             // 软件工程，均分 95

        _service = new StudentProfileService(_current, _students, _marks);
    }

    private void SetMarks(string sno, params (string CourseId, int? Mark)[] rows)
    {
        _marks.Marks.RemoveAll(m => m.Sno == sno);
        foreach (var (courseId, mark) in rows)
        {
            _marks.Marks.Add(new Mark { Sno = sno, CourseID = courseId, MarkValue = mark });
        }
    }

    private void AsStudent(string sno, string name = "张三")
    {
        _current.UserId = 100;
        _current.LoginName = sno;
        _current.Name = name;
        _current.RoleName = RoleNames.Student;
        _current.Sno = sno;
    }

    // ---------------------------------------------------------------------
    // 本人画像
    // ---------------------------------------------------------------------

    [Fact]
    public async Task GetMyProfileAsync_学生本人_返回基本信息与本人学业汇总_不含专业排名()
    {
        AsStudent("2026001");

        var result = await _service.GetMyProfileAsync();

        Assert.Equal("2026001", result.Student.Sno);
        Assert.Equal("张三", result.Student.Name);
        Assert.Equal("男", result.Student.Gender);
        Assert.Equal("1001", result.Student.MajorID);
        Assert.Equal("计算机科学与技术", result.Student.MajorName);
        Assert.True(result.Student.HasAccount);

        var academic = result.Academic;
        Assert.Equal(2, academic.GradedCount);
        Assert.Equal(2, academic.PlannedCount);
        Assert.Equal(0, academic.FailedCount);
        Assert.Equal(85m, academic.AverageScore);           // (90+80)/2
        Assert.Equal(3.57m, academic.AverageGradePoint);    // (4.0×4 + 3.0×3) / 7 = 3.5714…
        Assert.Equal(7m, academic.TotalCredit);
        Assert.Equal(7m, academic.EarnedCredit);
        // 学生本人视角不再返回专业排名与专业人数（避免暴露同专业他人数据）
        Assert.Equal(0, academic.MajorRank);
        Assert.Equal(0, academic.MajorSize);
        Assert.Equal("Good", academic.Standing);
        Assert.Equal("良好", academic.StandingLabel);

        var bands = result.Bands.ToDictionary(b => b.Name, b => b.Value);
        Assert.Equal(1, bands["90-100"]);
        Assert.Equal(1, bands["80-89"]);
        Assert.Equal(0, bands["70-79"]);
        Assert.Equal(0, bands["60-69"]);
        Assert.Equal(0, bands["不及格"]);

        Assert.Equal(2, result.Courses.Count);
        var c1 = result.Courses.Single(c => c.CourseID == C1);
        Assert.Equal("C语言程序设计", c1.CourseName);
        Assert.Equal(90, c1.Mark);
        Assert.Equal(4.0m, c1.GradePoint);
        Assert.True(c1.HasMark);
        Assert.True(c1.Passed);
        Assert.True(c1.InPlan);

        var c2 = result.Courses.Single(c => c.CourseID == C2);
        Assert.Equal(80, c2.Mark);
        Assert.Equal(3.0m, c2.GradePoint);
        Assert.True(c2.Passed);
        Assert.True(c2.InPlan);
    }

    [Fact]
    public async Task GetMyProfileAsync_并列均分_共享同一名次()
    {
        // 2026001 与 2026002 均分同为 85，2026003 均分 95 排第一 → 前两人并列第 2
        SetMarks("2026002", (C1, 85), (C2, 85));
        SetMarks("2026003", (C1, 95), (C2, 95));

        var first = await _service.GetProfileAsync("2026001");
        var second = await _service.GetProfileAsync("2026002");
        var third = await _service.GetProfileAsync("2026003");

        Assert.Equal(85m, first.Academic.AverageScore);
        Assert.Equal(85m, second.Academic.AverageScore);
        Assert.Equal(95m, third.Academic.AverageScore);
        Assert.Equal(2, first.Academic.MajorRank);
        Assert.Equal(2, second.Academic.MajorRank);
        Assert.Equal(1, third.Academic.MajorRank);
        Assert.Equal(3, first.Academic.MajorSize);
    }

    [Fact]
    public async Task GetMyProfileAsync_无成绩_无排名且状态为关注()
    {
        AsStudent("2026003", "王五");

        var result = await _service.GetMyProfileAsync();

        var academic = result.Academic;
        Assert.Equal(0, academic.GradedCount);
        Assert.Equal(2, academic.PlannedCount);
        Assert.Equal(0, academic.FailedCount);
        Assert.Equal(0m, academic.AverageScore);
        Assert.Equal(0m, academic.AverageGradePoint);
        Assert.Equal(7m, academic.TotalCredit);   // 计划内 2 门课的总学分
        Assert.Equal(0m, academic.EarnedCredit);
        Assert.Equal(0, academic.MajorRank);
        Assert.Equal(0, academic.MajorSize);
        Assert.Equal("Attention", academic.Standing);
        Assert.Equal("关注", academic.StandingLabel);

        Assert.All(result.Bands, b => Assert.Equal(0, b.Value));
        Assert.Equal(2, result.Courses.Count);
        Assert.All(result.Courses, c =>
        {
            Assert.Null(c.Mark);
            Assert.Null(c.GradePoint);
            Assert.False(c.HasMark);
            Assert.False(c.Passed);
        });
    }

    [Fact]
    public async Task GetMyProfileAsync_含挂科_统计挂科门数并判定关注()
    {
        // 2026003：50 分挂科 + 70 分及格 → 均分 60、挂科 1 门 → 关注；已获学分只计及格课程（3 学分）
        SetMarks("2026003", (C1, 50), (C2, 70));
        AsStudent("2026003", "王五");

        var result = await _service.GetMyProfileAsync();

        var academic = result.Academic;
        Assert.Equal(2, academic.GradedCount);
        Assert.Equal(1, academic.FailedCount);
        Assert.Equal(60m, academic.AverageScore);
        Assert.Equal(3m, academic.EarnedCredit);
        Assert.Equal(7m, academic.TotalCredit);
        Assert.Equal("Attention", academic.Standing);
        Assert.Equal("关注", academic.StandingLabel);

        var failed = result.Courses.Single(c => c.CourseID == C1);
        Assert.Equal(50, failed.Mark);
        Assert.Equal(0m, failed.GradePoint);
        Assert.False(failed.Passed);

        var passed = result.Courses.Single(c => c.CourseID == C2);
        Assert.Equal(70, passed.Mark);
        Assert.Equal(2.0m, passed.GradePoint);
        Assert.True(passed.Passed);

        var bands = result.Bands.ToDictionary(b => b.Name, b => b.Value);
        Assert.Equal(1, bands["70-79"]);
        Assert.Equal(1, bands["不及格"]);
    }

    [Fact]
    public async Task GetMyProfileAsync_非学生账号_抛403()
    {
        _current.RoleName = RoleNames.Teacher;
        _current.Sno = null;

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.GetMyProfileAsync());

        Assert.Equal(403, ex.StatusCode);
        Assert.Contains("仅学生账号", ex.Message);
    }

    // ---------------------------------------------------------------------
    // 管理员查看指定学生
    // ---------------------------------------------------------------------

    [Fact]
    public async Task GetMyProfileAsync_不读取同专业他人学业汇总_响应中不含他人信息()
    {
        AsStudent("2026001");

        var result = await _service.GetMyProfileAsync();

        // 学生本人视角完全不读取全校/同专业学业汇总（不触碰他人成绩），排名与专业人数固定为 0
        Assert.Equal(0, _marks.StudentAcademicsCalls);
        Assert.Equal(0, result.Academic.MajorRank);
        Assert.Equal(0, result.Academic.MajorSize);
        Assert.Equal(85m, result.Academic.AverageScore); // 仍只由本人两门成绩推导

        var json = System.Text.Json.JsonSerializer.Serialize(result);
        Assert.DoesNotContain("2026002", json); // 同专业他人学号
        Assert.DoesNotContain("李四", json);     // 同专业他人姓名
        Assert.DoesNotContain("赵六", json);     // 其他专业学生
        Assert.DoesNotContain("95", json);       // 其他专业学生均分/成绩
        Assert.DoesNotContain("77.5", json);     // 同专业他人均分

        // 管理员查看同一学生画像时仍读取汇总并保留同专业排名
        var adminView = await _service.GetProfileAsync("2026001");
        Assert.Equal(1, _marks.StudentAcademicsCalls);
        Assert.Equal(1, adminView.Academic.MajorRank);
        Assert.Equal(3, adminView.Academic.MajorSize);
    }

    [Fact]
    public async Task GetProfileAsync_学生不存在_抛404()
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.GetProfileAsync("9999999"));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("学生不存在。", ex.Message);
    }

    [Fact]
    public async Task GetProfileAsync_管理员查看其他专业学生_返回该生数据与优秀状态()
    {
        var result = await _service.GetProfileAsync("2026004");

        Assert.Equal("2026004", result.Student.Sno);
        Assert.Equal("赵六", result.Student.Name);
        Assert.Equal("1002", result.Student.MajorID);
        Assert.Equal("软件工程", result.Student.MajorName);

        var academic = result.Academic;
        Assert.Equal(1, academic.GradedCount);
        Assert.Equal(95m, academic.AverageScore);
        Assert.Equal(4.5m, academic.AverageGradePoint);
        Assert.Equal(1, academic.MajorRank);
        Assert.Equal(1, academic.MajorSize);
        Assert.Equal("Excellent", academic.Standing);
        Assert.Equal("优秀", academic.StandingLabel);
    }
}