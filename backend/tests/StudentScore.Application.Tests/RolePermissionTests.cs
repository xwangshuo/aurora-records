using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Auth;
using StudentScore.Application.Dtos.Courses;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Application.Dtos.Selections;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>
/// 角色权限加固（v9）单元测试：任课关系校验、成绩录入/提交/审核/锁定流程、
/// 看板数据范围、教师课表与搜索范围、选课先修规则、未锁定成绩脱敏、登录失败锁定。
/// </summary>
public class RolePermissionTests
{
    private const string C1 = "10000001"; // C语言程序设计
    private const string C2 = "10000002"; // 数据结构
    private const string C3 = "10000003"; // 数据库原理
    private const long TeacherA = 7;
    private const long TeacherB = 8;

    // =====================================================================
    // 成绩录入 / 提交审核 / 审核锁定
    // =====================================================================

    private sealed class MarkFixture
    {
        public FakeCurrentUser Current { get; } = new();
        public InMemoryCourseRepository Courses { get; } = new();
        public InMemoryCourseTeacherRepository CourseTeachers { get; } = new();
        public InMemoryStudentRepository Students { get; } = new();
        public InMemoryMarkRepository Marks { get; }
        public FakeUnitOfWork Uow { get; } = new();
        public FakeScoreNotificationPublisher Notifier { get; } = new();
        public MarkService Service { get; }

        public MarkFixture()
        {
            Courses.Courses.AddRange(
            [
                new Course { CourseID = C1, CourseName = "C语言程序设计", Hours = 64, Credit = 4m, GradeStatus = GradeStatuses.Draft },
                new Course { CourseID = C2, CourseName = "数据结构", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Draft },
                new Course { CourseID = C3, CourseName = "数据库原理", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Draft },
            ]);
            Students.MajorNames["1001"] = "计算机科学与技术";
            Students.Students.AddRange(
            [
                new Student { Sno = "2026001", Name = "张三", Gender = "男", MajorID = "1001" },
                new Student { Sno = "2026002", Name = "李四", Gender = "女", MajorID = "1001" },
            ]);
            Marks = new InMemoryMarkRepository { Courses = Courses, Students = Students };
            Marks.Marks.AddRange(
            [
                new Mark { Sno = "2026001", CourseID = C1 },
                new Mark { Sno = "2026002", CourseID = C1 },
                new Mark { Sno = "2026001", CourseID = C2 },
                new Mark { Sno = "2026001", CourseID = C3, MarkValue = 40 },
            ]);
            Current.RoleName = RoleNames.Teacher;
            Current.UserId = TeacherA;
            CourseTeachers.Bind(C1, TeacherA);
            CourseTeachers.Bind(C2, TeacherA);
            CourseTeachers.Bind(C3, TeacherB); // 由另一位教师任教
            Service = new MarkService(Courses, Marks, CourseTeachers, Current, Uow, Notifier);
        }
    }

    private static List<SaveMarkItem> Items(params (string Sno, int? Mark)[] items) =>
        items.Select(x => new SaveMarkItem { Sno = x.Sno, Mark = x.Mark }).ToList();

    [Fact]
    public async Task 教师_课程进度仅返回本人任课课程()
    {
        var fx = new MarkFixture();

        var list = await fx.Service.GetCourseProgressAsync();

        Assert.Equal(new[] { C1, C2 }, list.Select(x => x.CourseID).ToArray());
        Assert.All(list, x => Assert.Equal("草稿", x.GradeStatusLabel));
    }

    [Fact]
    public async Task 学生_课程进度为空列表()
    {
        var fx = new MarkFixture();
        fx.Current.RoleName = RoleNames.Student;
        fx.Current.UserId = 9;
        fx.Current.Sno = "2026001";

        var list = await fx.Service.GetCourseProgressAsync();

        Assert.Empty(list);
    }

    [Fact]
    public async Task 教师_查看非任课课程名单_抛403()
    {
        var fx = new MarkFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.GetStudentsAsync(C3));

        Assert.Equal(403, ex.StatusCode);
        Assert.Equal("您不是该课程的任课教师，无权操作该课程。", ex.Message);
    }

    [Fact]
    public async Task 管理员_可查看任意课程名单()
    {
        var fx = new MarkFixture();
        fx.Current.RoleName = RoleNames.Admin;
        fx.Current.UserId = 1;

        var rows = await fx.Service.GetStudentsAsync(C3);

        Assert.Single(rows);
        Assert.Equal("2026001", rows[0].Sno);
    }

    [Fact]
    public async Task 教师_保存非任课课程成绩_抛403且不写库()
    {
        var fx = new MarkFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SaveAsync(new SaveMarksRequest
        {
            CourseID = C3,
            Items = Items(("2026001", 90)),
        }));

        Assert.Equal(403, ex.StatusCode);
        Assert.Equal(40, fx.Marks.Marks.First(m => m.CourseID == C3).MarkValue);
        Assert.Equal(0, fx.Uow.BeginCount);
    }

    [Fact]
    public async Task 教师_草稿状态保存成绩成功_不推送通知()
    {
        var fx = new MarkFixture();

        var count = await fx.Service.SaveAsync(new SaveMarksRequest
        {
            CourseID = C1,
            Items = Items(("2026001", 88), ("2026002", null)),
        });

        Assert.Equal(2, count);
        Assert.Equal(88, fx.Marks.Marks.First(m => m.Sno == "2026001" && m.CourseID == C1).MarkValue);
        Assert.Equal(1, fx.Uow.CommitCount);
        Assert.Empty(fx.Notifier.Calls); // 草稿不通知学生
        Assert.Equal(GradeStatuses.Draft, fx.Courses.Courses[0].GradeStatus);
    }

    [Fact]
    public async Task 教师_待审核状态保存成绩被拒()
    {
        var fx = new MarkFixture();
        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Submitted;

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SaveAsync(new SaveMarksRequest
        {
            CourseID = C1,
            Items = Items(("2026001", 90)),
        }));

        Assert.Contains("已提交审核", ex.Message);
        Assert.Null(fx.Marks.Marks.First(m => m.Sno == "2026001" && m.CourseID == C1).MarkValue);
    }

    [Fact]
    public async Task 教师_锁定状态保存成绩被拒()
    {
        var fx = new MarkFixture();
        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Locked;

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SaveAsync(new SaveMarksRequest
        {
            CourseID = C1,
            Items = Items(("2026001", 90)),
        }));

        Assert.Equal("成绩已锁定，不能修改；如需调整请联系教务处退回重审。", ex.Message);
    }

    [Fact]
    public async Task 管理员_锁定状态不能直接保存_提示先退回重审()
    {
        var fx = new MarkFixture();
        fx.Current.RoleName = RoleNames.Admin;
        fx.Current.UserId = 1;
        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Locked;

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SaveAsync(new SaveMarksRequest
        {
            CourseID = C1,
            Items = Items(("2026001", 90)),
        }));

        Assert.Contains("退回重审", ex.Message);
    }

    [Fact]
    public async Task 管理员_待审核状态可保存成绩()
    {
        var fx = new MarkFixture();
        fx.Current.RoleName = RoleNames.Admin;
        fx.Current.UserId = 1;
        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Submitted;

        var count = await fx.Service.SaveAsync(new SaveMarksRequest
        {
            CourseID = C1,
            Items = Items(("2026001", 77)),
        });

        Assert.Equal(1, count);
        Assert.Equal(77, fx.Marks.Marks.First(m => m.Sno == "2026001" && m.CourseID == C1).MarkValue);
    }

    [Fact]
    public async Task 提交审核_无成绩被拒_有成绩后变待审核()
    {
        var fx = new MarkFixture();

        // 课程 10000003 由他人任教，用来做非任课校验；这里用 C1。
        var emptyEx = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SubmitAsync(C1));
        Assert.Equal("请先录入至少一名学生的成绩后再提交审核。", emptyEx.Message);

        await fx.Service.SaveAsync(new SaveMarksRequest { CourseID = C1, Items = Items(("2026001", 88)) });
        var result = await fx.Service.SubmitAsync(C1);

        Assert.Equal(GradeStatuses.Submitted, result.GradeStatus);
        Assert.Equal("待审核", result.GradeStatusLabel);
        Assert.Equal(GradeStatuses.Submitted, fx.Courses.Courses[0].GradeStatus);
    }

    [Fact]
    public async Task 提交审核_非任课教师抛403()
    {
        var fx = new MarkFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SubmitAsync(C3));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task 提交审核_重复提交与已锁定均被拒()
    {
        var fx = new MarkFixture();
        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Submitted;
        var e1 = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SubmitAsync(C1));
        Assert.Contains("无需重复提交", e1.Message);

        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Locked;
        var e2 = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SubmitAsync(C1));
        Assert.Contains("退回重审", e2.Message);
    }

    [Fact]
    public async Task 审核通过_教师调用抛403()
    {
        var fx = new MarkFixture();
        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Submitted;

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.ApproveAsync(C1));

        Assert.Equal(403, ex.StatusCode);
        Assert.Equal("仅教务管理员可以审核或退回成绩。", ex.Message);
    }

    [Fact]
    public async Task 审核通过_管理员由待审核变锁定_并通知已出分学生()
    {
        var fx = new MarkFixture();
        fx.Current.RoleName = RoleNames.Admin;
        fx.Current.UserId = 1;
        fx.Marks.Marks.First(m => m.Sno == "2026001" && m.CourseID == C1).MarkValue = 88;
        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Submitted;

        var result = await fx.Service.ApproveAsync(C1);

        Assert.Equal(GradeStatuses.Locked, result.GradeStatus);
        Assert.Equal("已锁定", result.GradeStatusLabel);
        Assert.Equal(GradeStatuses.Locked, fx.Courses.Courses[0].GradeStatus);
        var call = Assert.Single(fx.Notifier.Calls);
        Assert.Equal(C1, call.CourseId);
        Assert.Equal("C语言程序设计", call.CourseName);
        Assert.Equal(new[] { "2026001" }, call.StudentNos.ToArray());
    }

    [Fact]
    public async Task 审核通过_非待审核状态被拒()
    {
        var fx = new MarkFixture();
        fx.Current.RoleName = RoleNames.Admin;
        fx.Current.UserId = 1;

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.ApproveAsync(C1));

        Assert.Equal("仅「待审核」状态的课程可以审核通过。", ex.Message);
        Assert.Equal(GradeStatuses.Draft, fx.Courses.Courses[0].GradeStatus);
    }

    [Fact]
    public async Task 退回重审_教师被拒_管理员解锁后可再次修改()
    {
        var fx = new MarkFixture();
        fx.Courses.Courses[0].GradeStatus = GradeStatuses.Locked;

        var e1 = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.RejectAsync(C1));
        Assert.Equal(403, e1.StatusCode);

        fx.Current.RoleName = RoleNames.Admin;
        fx.Current.UserId = 1;
        var result = await fx.Service.RejectAsync(C1);
        Assert.Equal(GradeStatuses.Draft, result.GradeStatus);
        Assert.Equal(GradeStatuses.Draft, fx.Courses.Courses[0].GradeStatus);

        // 草稿状态管理员无需退回
        var e2 = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.RejectAsync(C1));
        Assert.Contains("无需退回", e2.Message);

        // 退回后任课教师可重新保存
        fx.Current.RoleName = RoleNames.Teacher;
        fx.Current.UserId = TeacherA;
        var count = await fx.Service.SaveAsync(new SaveMarksRequest
        {
            CourseID = C1,
            Items = Items(("2026002", 92)),
        });
        Assert.Equal(1, count);
        Assert.Equal(92, fx.Marks.Marks.First(m => m.Sno == "2026002" && m.CourseID == C1).MarkValue);
    }

    [Fact]
    public async Task 学生_调用成绩管理方法被拒()
    {
        var fx = new MarkFixture();
        fx.Current.RoleName = RoleNames.Student;
        fx.Current.UserId = 9;
        fx.Current.Sno = "2026001";

        var e1 = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.GetStudentsAsync(C1));
        Assert.Equal(403, e1.StatusCode);

        var e2 = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SaveAsync(new SaveMarksRequest
        {
            CourseID = C1,
            Items = Items(("2026001", 100)),
        }));
        Assert.Equal(403, e2.StatusCode);

        var e3 = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.ApproveAsync(C1));
        Assert.Equal(403, e3.StatusCode);
    }

    // =====================================================================
    // 看板数据范围（管理员/教师/学生）
    // =====================================================================

    private sealed class DashboardFixture
    {
        public FakeCurrentUser Current { get; } = new();
        public InMemoryMajorRepository Majors { get; } = new();
        public InMemoryCourseRepository Courses { get; } = new();
        public InMemoryCourseTeacherRepository CourseTeachers { get; } = new();
        public InMemoryStudentRepository Students { get; } = new();
        public InMemoryMarkRepository Marks { get; }
        public InMemoryUserRepository Users { get; } = new();
        public DashboardService Service { get; }

        public DashboardFixture()
        {
            Courses.Courses.AddRange(
            [
                new Course { CourseID = C1, CourseName = "C语言程序设计", Hours = 64, Credit = 4m, GradeStatus = GradeStatuses.Locked },
                new Course { CourseID = C2, CourseName = "数据结构", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Locked },
                new Course { CourseID = C3, CourseName = "数据库原理", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Locked },
            ]);
            Students.MajorNames["1001"] = "计算机科学与技术";
            Students.MajorNames["1002"] = "软件工程";
            Students.Students.AddRange(
            [
                new Student { Sno = "2026001", Name = "张三", Gender = "男", MajorID = "1001" },
                new Student { Sno = "2026002", Name = "李四", Gender = "女", MajorID = "1002" },
                new Student { Sno = "2026003", Name = "王五", Gender = "男", MajorID = "1001" },
            ]);
            Marks = new InMemoryMarkRepository { Courses = Courses, Students = Students };
            Marks.Marks.AddRange(
            [
                new Mark { Sno = "2026001", CourseID = C1, MarkValue = 88 },
                new Mark { Sno = "2026002", CourseID = C1, MarkValue = 50 },
                new Mark { Sno = "2026003", CourseID = C1 },
                // 非本人课程：不应进入教师口径
                new Mark { Sno = "2026001", CourseID = C2, MarkValue = 95 },
                new Mark { Sno = "2026003", CourseID = C2, MarkValue = 40 },
                new Mark { Sno = "2026002", CourseID = C3, MarkValue = 70 },
            ]);
            Current.RoleName = RoleNames.Teacher;
            Current.UserId = TeacherA;
            CourseTeachers.Bind(C1, TeacherA);
            Service = new DashboardService(Current, CourseTeachers, Majors, Courses, Students, Marks, Users);
        }
    }

    [Fact]
    public async Task 看板_学生调用全部接口均抛403()
    {
        var fx = new DashboardFixture();
        fx.Current.RoleName = RoleNames.Student;
        fx.Current.UserId = 9;
        fx.Current.Sno = "2026001";

        foreach (var act in new Func<Task>[]
        {
            () => fx.Service.GetOverviewAsync(),
            () => fx.Service.GetChartsAsync(),
            () => fx.Service.GetCourseAnalysisAsync(),
            () => fx.Service.GetInsightsAsync(),
        })
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(act);
            Assert.Equal(403, ex.StatusCode);
            Assert.Equal("仅管理员与教师可以查看看板数据。", ex.Message);
        }
    }

    [Fact]
    public async Task 看板_教师总览仅统计本人任课课程()
    {
        var fx = new DashboardFixture();

        var overview = await fx.Service.GetOverviewAsync();

        Assert.Equal(1, overview.CourseCount);       // 仅 C1，不含 C2/C3
        Assert.Equal(3, overview.StudentCount);      // C1 的 3 名学生
        Assert.Equal(3, overview.SelectionCount);
        Assert.Equal(2, overview.GradedCount);
        Assert.Equal(69m, overview.AverageScore);    // (88+50)/2
        Assert.Equal(2, overview.MajorCount);        // 计科 + 软工
        Assert.Equal(0, overview.TeacherCount);
    }

    [Fact]
    public async Task 看板_教师图表仅含本人课程_不含专业均分()
    {
        var fx = new DashboardFixture();

        var charts = await fx.Service.GetChartsAsync();

        var only = Assert.Single(charts.SelectionsByCourse);
        Assert.Equal("C语言程序设计", only.Name);
        Assert.Equal(3, only.Value);
        Assert.Empty(charts.AverageByMajor);
        var dist = charts.ScoreDistribution.ToDictionary(x => x.Name, x => x.Value);
        Assert.Equal(1, dist["良好"]);   // 88
        Assert.Equal(1, dist["不及格"]); // 50
        Assert.Equal(2, dist.Values.Sum()); // 分布仅统计已出分成绩，未出分不计入任何桶
    }

    [Fact]
    public async Task 看板_教师洞察不含全校专业统计_仅本人课程待录与上榜()
    {
        var fx = new DashboardFixture();

        var insights = await fx.Service.GetInsightsAsync();

        Assert.Empty(insights.MajorStats);
        Assert.Empty(insights.StandingSummary);
        var ungraded = Assert.Single(insights.UngradedCourses);
        Assert.Equal(C1, ungraded.CourseID);
        Assert.Equal(1, ungraded.UngradedCount);
        // 教师口径：仅 C1 成绩（2026001=88 良、2026002=50 挂科），不应出现 C2 的 95/40。
        Assert.Contains(insights.TopStudents, s => s.Sno == "2026001" && s.AverageScore == 88m);
        Assert.DoesNotContain(insights.TopStudents, s => s.Sno == "2026003"); // C2 的 40 不在范围
        var risk = Assert.Single(insights.AtRiskStudents);
        Assert.Equal("2026002", risk.Sno);
        Assert.Equal(1, risk.FailedCount);
    }

    // =====================================================================
    // 选课先修规则
    // =====================================================================

    private sealed class SelectionFixture
    {
        public FakeCurrentUser Current { get; } = new() { RoleName = RoleNames.Student, Sno = "2026001", UserId = 9 };
        public InMemoryCourseRepository Courses { get; } = new();
        public InMemoryCourseTeacherRepository CourseTeachers { get; } = new();
        public InMemoryCoursePrerequisiteRepository Prerequisites { get; } = new();
        public InMemoryMarkRepository Marks { get; }
        public InMemoryCourseScheduleRepository Schedules { get; } = new();
        public InMemorySystemSettingRepository SettingsRepo { get; } = new();
        public SettingsService Settings { get; }
        public CourseSelectionService Service { get; }

        public SelectionFixture()
        {
            Courses.Courses.AddRange(
            [
                new Course { CourseID = C1, CourseName = "C语言程序设计", Hours = 64, Credit = 4m, GradeStatus = GradeStatuses.Locked },
                new Course { CourseID = C2, CourseName = "数据结构", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Draft },
                new Course { CourseID = C3, CourseName = "数据库原理", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Draft },
            ]);
            Prerequisites.Add(C2, C1); // 数据结构 须先修 C语言程序设计
            Marks = new InMemoryMarkRepository { Courses = Courses };
            Marks.Marks.AddRange(
            [
                new Mark { Sno = "2026001", CourseID = C1, MarkValue = 55 }, // 先修不及格
            ]);
            Settings = new SettingsService(SettingsRepo);
            Service = new CourseSelectionService(Current, Courses, Marks, Schedules, Prerequisites, Settings);
        }
    }

    [Fact]
    public async Task 选课_先修课程未通过_拒绝并给出课程名()
    {
        var fx = new SelectionFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SelectAsync(new SelectCourseRequest { CourseID = C2 }));

        Assert.Equal("先修课程未通过：选修「数据结构」须先修读并通过《C语言程序设计》。", ex.Message);
        Assert.False(await fx.Marks.ExistsAsync("2026001", C2));
    }

    [Fact]
    public async Task 选课_先修成绩未锁定不算通过()
    {
        var fx = new SelectionFixture();
        fx.Courses.Courses.First(c => c.CourseID == C1).GradeStatus = GradeStatuses.Draft; // 未审核发布
        fx.Marks.Marks.First(m => m.CourseID == C1).MarkValue = 85; // 已及格，但课程仍为草稿

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.SelectAsync(new SelectCourseRequest { CourseID = C2 }));

        Assert.Contains("先修课程未通过", ex.Message);
    }

    [Fact]
    public async Task 选课_先修已锁定且及格_可选修()
    {
        var fx = new SelectionFixture();
        fx.Marks.Marks.First(m => m.CourseID == C1).MarkValue = 85; // C1 为 Locked

        await fx.Service.SelectAsync(new SelectCourseRequest { CourseID = C2 });

        Assert.True(await fx.Marks.ExistsAsync("2026001", C2));
    }

    [Fact]
    public async Task 可选课程列表_标记先修未通过课程()
    {
        var fx = new SelectionFixture();

        var list = await fx.Service.GetAvailableCoursesAsync();

        var ds = list.First(x => x.CourseID == C2);
        Assert.True(ds.PrerequisiteBlocked);
        Assert.Equal("《C语言程序设计》", ds.PrerequisiteMessage);

        var db = list.First(x => x.CourseID == C3); // 无先修
        Assert.False(db.PrerequisiteBlocked);
        Assert.Null(db.PrerequisiteMessage);
    }

    // =====================================================================
    // 课程管理：任课教师校验
    // =====================================================================

    private sealed class CourseFixture
    {
        public InMemoryCourseRepository Courses { get; } = new();
        public InMemoryCourseTeacherRepository CourseTeachers { get; } = new();
        public InMemoryUserRepository Users { get; } = new();
        public CourseService Service { get; }

        public CourseFixture()
        {
            Users.Roles.AddRange(
            [
                new Roles { RoleID = 1, RoleName = RoleNames.Admin },
                new Roles { RoleID = 2, RoleName = RoleNames.Teacher },
                new Roles { RoleID = 3, RoleName = RoleNames.Student },
            ]);
            Users.Users.AddRange(
            [
                new Users { UserID = 1, LoginName = "admin", Name = "管理员", IsAvailable = true },
                new Users { UserID = 2, LoginName = "1001", Name = "张建国", IsAvailable = true },
                new Users { UserID = 3, LoginName = "2026001", Name = "张三", IsAvailable = true },
            ]);
            Users.UserRoles[1] = 1;
            Users.UserRoles[2] = 2;
            Users.UserRoles[3] = 3;
            CourseTeachers.Users = Users;
            Service = new CourseService(Courses, CourseTeachers, Users);
        }
    }

    [Fact]
    public async Task 课程_新建时指定任课教师_写入映射并在列表展示()
    {
        var fx = new CourseFixture();

        var id = await fx.Service.CreateAsync(new CreateCourseRequest
        {
            CourseID = "10000008",
            CourseName = "编译原理",
            Hours = 48,
            Credit = 3m,
            TeacherIds = [2, 2], // 重复项应去重
        });

        Assert.Equal("10000008", id);
        Assert.Equal(new long[] { 2 }, fx.CourseTeachers.TeacherIdsOf(id));
        var dto = (await fx.Service.GetPagedAsync(1, 10, null)).Items.Single(c => c.CourseID == id);
        Assert.Equal(GradeStatuses.Draft, dto.GradeStatus);
        var t = Assert.Single(dto.Teachers);
        Assert.Equal("张建国", t.Name);
        Assert.Equal("1001", t.LoginName);
    }

    [Fact]
    public async Task 课程_指定非教师账号为任课教师_被拒()
    {
        var fx = new CourseFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => fx.Service.CreateAsync(new CreateCourseRequest
        {
            CourseID = "10000009",
            CourseName = "编译原理",
            Hours = 48,
            Credit = 3m,
            TeacherIds = [3], // 学生账号
        }));

        Assert.Equal("所选任课教师不存在或不是教师账号。", ex.Message);
        Assert.False(await fx.Courses.ExistsAsync("10000009"));
    }

    [Fact]
    public async Task 课程_更新时替换任课教师_未传则保持不动()
    {
        var fx = new CourseFixture();
        fx.Courses.Courses.Add(new Course { CourseID = "10000008", CourseName = "编译原理", Hours = 48, Credit = 3m });
        fx.CourseTeachers.Bind("10000008", 2);

        await fx.Service.UpdateAsync("10000008", new UpdateCourseRequest
        {
            CourseName = "编译原理（新）",
            Hours = 64,
            Credit = 4m,
            TeacherIds = [2],
        });
        Assert.Equal(new long[] { 2 }, fx.CourseTeachers.TeacherIdsOf("10000008"));

        await fx.Service.UpdateAsync("10000008", new UpdateCourseRequest
        {
            CourseName = "编译原理（新）",
            Hours = 64,
            Credit = 4m,
            TeacherIds = [],
        });
        Assert.Empty(fx.CourseTeachers.TeacherIdsOf("10000008"));
    }

    // =====================================================================
    // 学生端脱敏：未锁定成绩不显示
    // =====================================================================

    [Fact]
    public async Task 成绩单_仅展示已锁定成绩_草稿与待审核按未出分处理()
    {
        var current = new FakeCurrentUser { RoleName = RoleNames.Student, Sno = "2026001", UserId = 9 };
        var courses = new InMemoryCourseRepository();
        courses.Courses.AddRange(
        [
            new Course { CourseID = C1, CourseName = "C语言程序设计", Hours = 64, Credit = 4m, GradeStatus = GradeStatuses.Locked },
            new Course { CourseID = C2, CourseName = "数据结构", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Draft },
            new Course { CourseID = C3, CourseName = "数据库原理", Hours = 48, Credit = 3m, GradeStatus = GradeStatuses.Submitted },
        ]);
        var students = new InMemoryStudentRepository();
        students.MajorNames["1001"] = "计算机科学与技术";
        students.Students.Add(new Student { Sno = "2026001", Name = "张三", Gender = "男", MajorID = "1001" });
        var marks = new InMemoryMarkRepository { Courses = courses, Students = students };
        marks.Marks.AddRange(
        [
            new Mark { Sno = "2026001", CourseID = C1, MarkValue = 88 },
            new Mark { Sno = "2026001", CourseID = C2, MarkValue = 95 },
            new Mark { Sno = "2026001", CourseID = C3, MarkValue = 40 },
        ]);
        var service = new TranscriptService(current, students, marks, new StubTranscriptExporter());

        var transcript = await service.GetMyTranscriptAsync();

        Assert.Equal(88, transcript.Items.Single(i => i.CourseID == C1).Mark);
        Assert.Null(transcript.Items.Single(i => i.CourseID == C2).Mark);
        Assert.Null(transcript.Items.Single(i => i.CourseID == C3).Mark);
        Assert.Equal(10m, transcript.TotalCredit);   // 已选课程总学分不变
        Assert.Equal(4m, transcript.EarnedCredit);   // 仅锁定且及格的 C1 计入已获学分
    }

    [Fact]
    public async Task 学生画像_本人视角不显示未锁定成绩_管理员视角可见()
    {
        var current = new FakeCurrentUser { RoleName = RoleNames.Student, Sno = "2026001", UserId = 9 };
        var courses = new InMemoryCourseRepository();
        courses.Courses.Add(
            new Course { CourseID = C1, CourseName = "C语言程序设计", Hours = 64, Credit = 4m, GradeStatus = GradeStatuses.Draft });
        var students = new InMemoryStudentRepository();
        students.MajorNames["1001"] = "计算机科学与技术";
        students.Students.Add(new Student { Sno = "2026001", Name = "张三", Gender = "男", MajorID = "1001" });
        var marks = new InMemoryMarkRepository { Courses = courses, Students = students };
        marks.Marks.Add(new Mark { Sno = "2026001", CourseID = C1, MarkValue = 95 });
        var service = new StudentProfileService(current, students, marks);

        var mine = await service.GetMyProfileAsync();
        Assert.Null(mine.Courses.Single().Mark);
        Assert.Equal(0, mine.Academic.GradedCount);
        Assert.Equal(0m, mine.Academic.EarnedCredit);

        var adminView = await service.GetProfileAsync("2026001");
        Assert.Equal(95, adminView.Courses.Single().Mark);
        Assert.Equal(1, adminView.Academic.GradedCount);
    }

    /// <summary>本文件专用的成绩单导出替身：本组测试只校验查询结果，不做导出。</summary>
    private sealed class StubTranscriptExporter : StudentScore.Application.Abstractions.ITranscriptExporter
    {
        public byte[] Export(TranscriptDto transcript, TranscriptExportFormat format) => [];

        public string GetContentType(TranscriptExportFormat format) => "application/octet-stream";

        public string GetFileName(TranscriptDto transcript, TranscriptExportFormat format) => "transcript.bin";
    }

    // =====================================================================
    // 登录失败锁定
    // =====================================================================

    [Fact]
    public void 登录节流_10分钟内连续失败5次锁定10分钟_到期自动解锁()
    {
        var now = new DateTime(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc);
        var limiter = new LoginAttemptLimiter(() => now);

        for (var i = 0; i < 4; i++)
        {
            limiter.RecordFailure("1002");
            Assert.False(limiter.IsLocked("1002", out _));
        }

        limiter.RecordFailure("1002");
        Assert.True(limiter.IsLocked("1002", out var retry));
        Assert.Equal(600, retry);

        now = now.AddMinutes(9).AddSeconds(59);
        Assert.True(limiter.IsLocked("1002", out var left));
        Assert.Equal(1, left);

        now = now.AddSeconds(2);
        Assert.False(limiter.IsLocked("1002", out _));
    }

    [Fact]
    public void 登录节流_间隔超过失败窗口重新计数_成功后清零()
    {
        var now = new DateTime(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc);
        var limiter = new LoginAttemptLimiter(() => now);

        for (var i = 0; i < 4; i++) limiter.RecordFailure("1002");
        now = now.AddMinutes(11); // 首次失败已超出 10 分钟窗口
        limiter.RecordFailure("1002");
        Assert.False(limiter.IsLocked("1002", out _));

        limiter.Reset("1002");
        for (var i = 0; i < 4; i++)
        {
            limiter.RecordFailure("1002");
        }
        Assert.False(limiter.IsLocked("1002", out _));
    }

    [Fact]
    public void 登录节流_不同登录名互不影响且忽略大小写()
    {
        var limiter = new LoginAttemptLimiter(() => new DateTime(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc));
        for (var i = 0; i < 5; i++) limiter.RecordFailure("Admin");

        Assert.True(limiter.IsLocked("admin", out _));
        Assert.False(limiter.IsLocked("1001", out _));
    }

    [Fact]
    public async Task 登录_连续5次密码错误后第6次返回429()
    {
        var users = new InMemoryUserRepository();
        users.Roles.Add(new Roles { RoleID = 3, RoleName = RoleNames.Student });
        users.Users.Add(new Users
        {
            UserID = 5,
            LoginName = "2026001",
            Password = PasswordHasher.Hash("2026001@123"),
            Name = "王小明",
            IsAvailable = true,
        });
        users.UserRoles[5] = 3;
        var service = new AuthService(users, new FakeCurrentUser(), new FakeJwtTokenGenerator(), new LoginAttemptLimiter());

        for (var i = 0; i < 5; i++)
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => service.LoginAsync(new LoginRequest
            {
                LoginName = "2026001",
                Password = "wrong",
            }));
            Assert.Equal(401, ex.StatusCode);
        }

        // 即使密码正确，锁定期内也直接 429
        var locked = await Assert.ThrowsAsync<BusinessException>(() => service.LoginAsync(new LoginRequest
        {
            LoginName = "2026001",
            Password = "2026001@123",
        }));
        Assert.Equal(429, locked.StatusCode);
        Assert.Contains("登录失败次数过多", locked.Message);
    }
}