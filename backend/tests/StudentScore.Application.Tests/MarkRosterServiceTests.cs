using StudentScore.Application.Dtos.Marks;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>
/// 课程成绩花名册服务单元测试：覆盖导入逐行校验（名单校验、整数/范围校验、重复学号、空成绩跳过、
/// 错误截断）、写库事务与通知、导出排序与绩点状态口径。
/// </summary>
public class MarkRosterServiceTests
{
    private const string CourseId = "10000001";

    private readonly InMemoryCourseRepository _courses = new();
    private readonly InMemoryStudentRepository _students = new();
    private readonly InMemoryMarkRepository _marks;
    private readonly FakeRosterReader _reader = new();
    private readonly FakeRosterExporter _exporter = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeScoreNotificationPublisher _notifier = new();   // 保留替身用于断言「导入草稿不推送通知」
    private readonly FakeCurrentUser _current = new() { RoleName = RoleNames.Admin, UserId = 1 };
    private readonly InMemoryCourseTeacherRepository _courseTeachers = new();
    private readonly MarkRosterService _service;

    public MarkRosterServiceTests()
    {
        _courses.Courses.Add(new Course { CourseID = CourseId, CourseName = "C语言程序设计", Hours = 64, Credit = 4m });
        _students.MajorNames["1001"] = "计算机科学与技术";
        _students.Students.AddRange(
        [
            new Student { Sno = "2026001", Name = "张三", Gender = "男", MajorID = "1001" },
            new Student { Sno = "2026002", Name = "李四", Gender = "女", MajorID = "1001" },
            new Student { Sno = "2026003", Name = "王五", Gender = "男", MajorID = "1001" },
        ]);
        _marks = new InMemoryMarkRepository { Courses = _courses, Students = _students };
        _marks.Marks.AddRange(
        [
            new Mark { Sno = "2026001", CourseID = CourseId },
            new Mark { Sno = "2026002", CourseID = CourseId },
            new Mark { Sno = "2026003", CourseID = CourseId },
        ]);
        // 既有测试覆盖管理员口径（草稿状态可导入）；教师任课校验见 RolePermissionTests。
        _service = new MarkRosterService(_courses, _marks, _courseTeachers, _current, _reader, _exporter, _uow);
    }

    private static RosterImportRow Row(int rowNumber, string sno, int? mark, string rawMark) => new()
    {
        RowNumber = rowNumber,
        Sno = sno,
        Mark = mark,
        RawMark = rawMark,
    };

    private int? MarkOf(string sno) =>
        _marks.Marks.First(m => m.Sno == sno && m.CourseID == CourseId).MarkValue;

    // ---------------------------------------------------------------------
    // 导入
    // ---------------------------------------------------------------------

    [Fact]
    public async Task ImportAsync_混合数据_只写入合法成绩并逐行返回错误明细()
    {
        _reader.Rows.AddRange(
        [
            Row(2, "2026001", 90, "90"),      // 合法
            Row(3, "2026002", null, "abc"),   // 非整数
            Row(4, "2026003", 101, "101"),    // 超出范围
            Row(5, "2026999", 80, "80"),      // 不在名单
            Row(6, "", 80, "80"),             // 学号为空
            Row(7, "2026001", 85, "85"),      // 重复学号
            Row(8, "2026002", null, ""),      // 空成绩 → 跳过
            Row(9, "2026003", null, "   "),   // 空白 → 跳过
        ]);

        var result = await _service.ImportAsync(CourseId, Stream.Null);

        Assert.Equal(8, result.TotalRows);
        Assert.Equal(1, result.Updated);
        Assert.Equal(2, result.Skipped);
        Assert.Equal(5, result.Errors.Count);
        Assert.Equal(
            new[]
            {
                "第3行：成绩「abc」不是 0-100 的整数",
                "第4行：成绩 101 超出 0-100 范围",
                "第5行：学号 2026999 不在该课程名单中",
                "第6行：学号为空",
                "第7行：学号 2026001 重复出现",
            },
            result.Errors.ToArray());

        // 只有合法的 2026001=90 落库，其他学生成绩未被改动
        Assert.Equal(90, MarkOf("2026001"));
        Assert.Null(MarkOf("2026002"));
        Assert.Null(MarkOf("2026003"));

        // 合法项走一次事务提交
        Assert.Equal(1, _uow.BeginCount);
        Assert.Equal(1, _uow.CommitCount);
        Assert.Equal(0, _uow.RollbackCount);

        // 导入只写入草稿成绩，不直接向学生推送；成绩发布通知在管理员审核通过（锁定）后统一发送。
        Assert.Empty(_notifier.Calls);
    }

    [Fact]
    public async Task ImportAsync_全部为空成绩_不开启事务也不发送通知()
    {
        _reader.Rows.AddRange(
        [
            Row(2, "2026001", null, ""),
            Row(3, "2026002", null, "  "),
        ]);

        var result = await _service.ImportAsync(CourseId, Stream.Null);

        Assert.Equal(2, result.TotalRows);
        Assert.Equal(0, result.Updated);
        Assert.Equal(2, result.Skipped);
        Assert.Empty(result.Errors);
        Assert.Equal(0, _uow.BeginCount);
        Assert.Equal(0, _uow.CommitCount);
        Assert.Empty(_notifier.Calls);
    }

    [Fact]
    public async Task ImportAsync_合法成绩重复出现两次_只写入第一条并提示重复()
    {
        _reader.Rows.AddRange(
        [
            Row(2, "2026001", 88, "88"),
            Row(3, "2026001", 99, "99"),
        ]);

        var result = await _service.ImportAsync(CourseId, Stream.Null);

        Assert.Equal(2, result.TotalRows);
        Assert.Equal(1, result.Updated);
        Assert.Equal(0, result.Skipped);
        Assert.Equal(new[] { "第3行：学号 2026001 重复出现" }, result.Errors.ToArray());
        Assert.Equal(88, MarkOf("2026001"));
    }

    [Fact]
    public async Task ImportAsync_错误超过20条_只返回20条明细并附一条汇总说明()
    {
        for (var i = 0; i < 25; i++)
        {
            _reader.Rows.Add(Row(2 + i, "2026999", 80, "80"));
        }

        var result = await _service.ImportAsync(CourseId, Stream.Null);

        Assert.Equal(25, result.TotalRows);
        Assert.Equal(0, result.Updated);
        Assert.Equal(21, result.Errors.Count);
        Assert.Equal("第2行：学号 2026999 不在该课程名单中", result.Errors[0]);
        Assert.Equal("第21行：学号 2026999 不在该课程名单中", result.Errors[19]);
        Assert.Equal("其余 5 条错误已省略。", result.Errors[20]);
        Assert.Equal(0, _uow.BeginCount);
        Assert.Empty(_notifier.Calls);
    }

    [Fact]
    public async Task ImportAsync_课程不存在_抛业务异常()
    {
        _reader.Rows.Add(Row(2, "2026001", 90, "90"));

        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.ImportAsync("99999999", Stream.Null));

        Assert.Equal("课程不存在。", ex.Message);
        Assert.Equal(0, _uow.BeginCount);
        Assert.Empty(_notifier.Calls);
    }

    [Fact]
    public async Task ImportAsync_写库异常_回滚事务且不发送通知()
    {
        _reader.Rows.Add(Row(2, "2026001", 90, "90"));
        _marks.FailOnUpdate = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ImportAsync(CourseId, Stream.Null));

        Assert.Equal(1, _uow.BeginCount);
        Assert.Equal(0, _uow.CommitCount);
        Assert.Equal(1, _uow.RollbackCount);
        Assert.Empty(_notifier.Calls);
    }

    // ---------------------------------------------------------------------
    // 导出
    // ---------------------------------------------------------------------

    [Fact]
    public async Task ExportAsync_按学号排序_正确计算绩点与状态()
    {
        _marks.Marks.First(m => m.Sno == "2026003").MarkValue = 95;
        _marks.Marks.First(m => m.Sno == "2026002").MarkValue = 55;

        var result = await _service.ExportAsync(CourseId);

        var roster = Assert.IsType<RosterExportDto>(_exporter.Captured);
        Assert.Equal(CourseId, roster.CourseID);
        Assert.Equal("C语言程序设计", roster.CourseName);
        Assert.Equal(4m, roster.Credit);
        Assert.Equal(new[] { "2026001", "2026002", "2026003" }, roster.Rows.Select(r => r.Sno).ToArray());

        var ungraded = roster.Rows[0];
        Assert.Null(ungraded.Mark);
        Assert.Null(ungraded.GradePoint);
        Assert.Equal("未出分", ungraded.Status);

        var failed = roster.Rows[1];
        Assert.Equal(55, failed.Mark);
        Assert.Equal(0m, failed.GradePoint);
        Assert.Equal("不及格", failed.Status);

        var passed = roster.Rows[2];
        Assert.Equal(95, passed.Mark);
        Assert.Equal(4.5m, passed.GradePoint);
        Assert.Equal("及格", passed.Status);

        Assert.Equal(new byte[] { 1, 2, 3 }, result.Content);
        Assert.Equal("C语言程序设计-成绩花名册-20261218.xlsx", result.FileName);
        Assert.Contains("spreadsheetml", result.ContentType);
    }

    [Fact]
    public async Task ExportAsync_课程不存在_抛404()
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(() => _service.ExportAsync("99999999"));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("课程不存在。", ex.Message);
    }
}