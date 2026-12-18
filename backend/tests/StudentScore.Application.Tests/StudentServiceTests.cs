using StudentScore.Application.Dtos.Students;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>
/// 学生管理服务单元测试：重点覆盖转专业时原专业计划课程的清理口径——
/// 无成绩计划行随专业迁移、已出成绩记录保留、专业未变时不清理任何计划行。
/// </summary>
public class StudentServiceTests
{
    private const string M1 = "1001";
    private const string M2 = "1002";
    private const string C1 = "10000001";
    private const string C2 = "10000002";
    private const string C3 = "10000003";
    private const string Sno = "2026001";

    private readonly InMemoryMajorRepository _majors = new();
    private readonly InMemoryCourseRepository _courses = new();
    private readonly InMemoryStudentRepository _students = new();
    private readonly InMemoryMarkRepository _marks;
    private readonly InMemoryUserRepository _users = new();
    private readonly FakeCurrentUser _current = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly StudentService _service;

    public StudentServiceTests()
    {
        _majors.Majors.AddRange(
        [
            new Major { MajorID = M1, MajorName = "计算机科学与技术" },
            new Major { MajorID = M2, MajorName = "软件工程" },
        ]);
        _courses.Courses.AddRange(
        [
            new Course { CourseID = C1, CourseName = "C语言程序设计", Hours = 64, Credit = 4m },
            new Course { CourseID = C2, CourseName = "高等数学", Hours = 64, Credit = 3m },
            new Course { CourseID = C3, CourseName = "数据结构", Hours = 48, Credit = 2m },
        ]);
        _marks = new InMemoryMarkRepository { Courses = _courses, Students = _students };
        _marks.PlanByMajor[M1] = [C1, C2];
        _marks.PlanByMajor[M2] = [C3];

        _students.Students.Add(new Student
        {
            Sno = Sno,
            Name = "王小明",
            Gender = "男",
            MajorID = M1,
        });

        _service = new StudentService(_students, _marks, _majors, _users, _current, _uow);
    }

    private void SeedMarks(params (string CourseId, int? Mark)[] rows)
    {
        _marks.Marks.RemoveAll(m => m.Sno == Sno);
        foreach (var (courseId, mark) in rows)
        {
            _marks.Marks.Add(new Mark { Sno = Sno, CourseID = courseId, MarkValue = mark });
        }
    }

    [Fact]
    public async Task UpdateAsync_转专业_移除原专业无成绩计划行并补入新专业计划()
    {
        // 原专业计划：C1 无成绩、C2 已出成绩；迁移到 M2 后 C1 应被移除，C3 应被补入。
        SeedMarks((C1, null), (C2, 75));

        await _service.UpdateAsync(Sno, new UpdateStudentRequest
        {
            Name = "王小明",
            Gender = "男",
            MajorID = M2,
        });

        var mine = _marks.Marks.Where(m => m.Sno == Sno).ToList();
        Assert.DoesNotContain(mine, m => m.CourseID == C1);
        Assert.Contains(mine, m => m.CourseID == C2 && m.MarkValue == 75);
        Assert.Contains(mine, m => m.CourseID == C3 && m.MarkValue is null);
        Assert.Equal(2, mine.Count);

        // 整次更新在一个事务内完成并提交。
        Assert.Equal(1, _uow.BeginCount);
        Assert.Equal(1, _uow.CommitCount);
        Assert.Equal(0, _uow.RollbackCount);
    }

    [Fact]
    public async Task UpdateAsync_转专业_原专业已出成绩记录保留不被移除()
    {
        // C2 已出 75 分；迁移后该记录仍在，成绩不被清空。
        SeedMarks((C1, null), (C2, 75));

        await _service.UpdateAsync(Sno, new UpdateStudentRequest
        {
            Name = "王小明",
            Gender = "男",
            MajorID = M2,
        });

        var retained = _marks.Marks.FirstOrDefault(m => m.Sno == Sno && m.CourseID == C2);
        Assert.NotNull(retained);
        Assert.Equal(75, retained.MarkValue);
    }

    [Fact]
    public async Task UpdateAsync_专业未变_不移除任何计划行()
    {
        SeedMarks((C1, null), (C2, 75));

        await _service.UpdateAsync(Sno, new UpdateStudentRequest
        {
            Name = "王小明",
            Gender = "男",
            MajorID = M1,
        });

        var mine = _marks.Marks.Where(m => m.Sno == Sno).ToList();
        Assert.Contains(mine, m => m.CourseID == C1 && m.MarkValue is null);
        Assert.Contains(mine, m => m.CourseID == C2 && m.MarkValue == 75);
        Assert.DoesNotContain(mine, m => m.CourseID == C3);
        Assert.Equal(2, mine.Count);
    }
}
