using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Auth;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Tests;

/// <summary>内存版用户仓储，用于服务层单元测试，不依赖数据库。</summary>
internal sealed class InMemoryUserRepository : IUserRepository
{
    public List<Users> Users { get; } = [];
    public Dictionary<long, long> UserRoles { get; } = [];
    public List<Roles> Roles { get; } = [];

    public Task<Users?> GetByLoginNameAsync(string loginName) =>
        Task.FromResult(Users.FirstOrDefault(u => u.LoginName == loginName));

    public Task<Users?> GetByIdAsync(long userId) =>
        Task.FromResult(Users.FirstOrDefault(u => u.UserID == userId));

    public Task AddAsync(Users user)
    {
        Users.Add(user);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Users user) => Task.CompletedTask;

    public Task DeleteAsync(long userId)
    {
        Users.RemoveAll(u => u.UserID == userId);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsLoginNameAsync(string loginName) =>
        Task.FromResult(Users.Any(u => u.LoginName == loginName));

    public Task<long> GetRoleIdAsync(string roleName) =>
        Task.FromResult(Roles.FirstOrDefault(r => r.RoleName == roleName)?.RoleID ?? 0);

    public Task<string?> GetRoleNameAsync(long userId)
    {
        if (!UserRoles.TryGetValue(userId, out var roleId))
        {
            return Task.FromResult<string?>(null);
        }

        return Task.FromResult(Roles.FirstOrDefault(r => r.RoleID == roleId)?.RoleName);
    }

    public Task AddUserRoleAsync(long userId, long roleId)
    {
        UserRoles[userId] = roleId;
        return Task.CompletedTask;
    }

    public Task DeleteUserRolesAsync(long userId)
    {
        UserRoles.Remove(userId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UserRow>> GetByRoleAsync(string roleName) =>
        Task.FromResult<IReadOnlyList<UserRow>>([]);

    public Task<int> CountByRoleAsync(string roleName) => Task.FromResult(0);

    public Task<string?> GetMaxTeacherLoginNameAsync() => Task.FromResult<string?>(null);
}

/// <summary>伪造当前登录用户。</summary>
internal sealed class FakeCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => UserId.HasValue;
    public long? UserId { get; set; }
    public string? LoginName { get; set; }
    public string? Name { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string? Sno { get; set; }
}

/// <summary>伪造 JWT 生成器：返回可预期的固定字符串，便于断言。</summary>
internal sealed class FakeJwtTokenGenerator : IJwtTokenGenerator
{
    public string GenerateToken(LoginResponse user) => $"token-for-{user.LoginName}";
}

/// <summary>记录调用次数的工作单元替身：用于断言事务边界（开始/提交/回滚）。</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int BeginCount { get; private set; }

    public int CommitCount { get; private set; }

    public int RollbackCount { get; private set; }

    public bool InTransaction { get; private set; }

    public Task BeginTransactionAsync()
    {
        BeginCount++;
        InTransaction = true;
        return Task.CompletedTask;
    }

    public Task CommitAsync()
    {
        CommitCount++;
        InTransaction = false;
        return Task.CompletedTask;
    }

    public Task RollbackAsync()
    {
        RollbackCount++;
        InTransaction = false;
        return Task.CompletedTask;
    }
}

/// <summary>内存版课程仓储。</summary>
internal sealed class InMemoryCourseRepository : ICourseRepository
{
    public List<Course> Courses { get; } = [];

    /// <summary>标记哪些课程已有选课记录（对应 HasMarksAsync）。</summary>
    public HashSet<string> CoursesWithMarks { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task<(int Total, IReadOnlyList<Course> Items)> GetPagedAsync(string? keyword, int page, int pageSize)
    {
        var query = Courses.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(c => c.CourseID.Contains(keyword) || c.CourseName.Contains(keyword));
        }

        var ordered = query.OrderBy(c => c.CourseID).ToList();
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult<(int, IReadOnlyList<Course>)>((ordered.Count, items));
    }

    public Task<IReadOnlyList<Course>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<Course>>(Courses.OrderBy(c => c.CourseID).ToList());

    public Task<Course?> GetByIdAsync(string courseId) =>
        Task.FromResult(Courses.FirstOrDefault(c => c.CourseID == courseId));

    public Task<bool> ExistsAsync(string courseId) =>
        Task.FromResult(Courses.Any(c => c.CourseID == courseId));

    public Task AddAsync(Course course)
    {
        Courses.Add(course);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Course course) => Task.CompletedTask;

    public Task DeleteAsync(string courseId)
    {
        Courses.RemoveAll(c => c.CourseID == courseId);
        return Task.CompletedTask;
    }

    public Task<bool> HasMarksAsync(string courseId) => Task.FromResult(CoursesWithMarks.Contains(courseId));

    public Task<int> CountAsync() => Task.FromResult(Courses.Count);

    public Task<string?> GetMaxIdAsync() =>
        Task.FromResult(Courses.Count == 0 ? null : Courses.Max(c => c.CourseID));

    public Task<bool> UpdateGradeStatusAsync(string courseId, string gradeStatus)
    {
        var course = Courses.FirstOrDefault(c => c.CourseID == courseId);
        if (course is null) return Task.FromResult(false);
        course.GradeStatus = gradeStatus;
        return Task.FromResult(true);
    }
}

/// <summary>内存版任课关系仓储。</summary>
internal sealed class InMemoryCourseTeacherRepository : ICourseTeacherRepository
{
    public List<CourseTeacher> Links { get; } = [];

    public InMemoryUserRepository? Users { get; set; }

    public IReadOnlyList<long> TeacherIdsOf(string courseId) =>
        Links.Where(l => l.CourseID == courseId).Select(l => l.TeacherUserID).OrderBy(x => x).ToList();

    public void Bind(string courseId, params long[] teacherUserIds)
    {
        foreach (var uid in teacherUserIds)
        {
            if (!Links.Any(l => l.CourseID == courseId && l.TeacherUserID == uid))
            {
                Links.Add(new CourseTeacher { CourseID = courseId, TeacherUserID = uid });
            }
        }
    }

    public Task<IReadOnlyList<long>> GetTeacherIdsByCourseAsync(string courseId) =>
        Task.FromResult<IReadOnlyList<long>>(TeacherIdsOf(courseId));

    public Task<IReadOnlyList<string>> GetCourseIdsByTeacherAsync(long teacherUserId) =>
        Task.FromResult<IReadOnlyList<string>>(
            Links.Where(l => l.TeacherUserID == teacherUserId).Select(l => l.CourseID).OrderBy(x => x).ToList());

    public Task<bool> ExistsAsync(string courseId, long teacherUserId) =>
        Task.FromResult(Links.Any(l => l.CourseID == courseId && l.TeacherUserID == teacherUserId));

    public Task<IReadOnlyList<CourseTeacherRow>> GetAllWithUserAsync()
    {
        var rows = Links.Select(l =>
        {
            var user = Users?.Users.FirstOrDefault(u => u.UserID == l.TeacherUserID);
            return new CourseTeacherRow
            {
                CourseID = l.CourseID,
                UserID = l.TeacherUserID,
                LoginName = user?.LoginName ?? string.Empty,
                Name = user?.Name ?? string.Empty,
            };
        }).ToList();
        return Task.FromResult<IReadOnlyList<CourseTeacherRow>>(rows);
    }

    public Task ReplaceAsync(string courseId, IReadOnlyList<long> teacherUserIds)
    {
        Links.RemoveAll(l => l.CourseID == courseId);
        foreach (var uid in teacherUserIds.Distinct())
        {
            Links.Add(new CourseTeacher { CourseID = courseId, TeacherUserID = uid });
        }

        return Task.CompletedTask;
    }

    public Task DeleteByCourseAsync(string courseId)
    {
        Links.RemoveAll(l => l.CourseID == courseId);
        return Task.CompletedTask;
    }
}

/// <summary>内存版课程先修关系仓储。</summary>
internal sealed class InMemoryCoursePrerequisiteRepository : ICoursePrerequisiteRepository
{
    public List<CoursePrerequisite> Items { get; } = [];

    public void Add(string courseId, string prerequisiteId) =>
        Items.Add(new CoursePrerequisite { CourseID = courseId, PrerequisiteCourseID = prerequisiteId });

    public Task<IReadOnlyList<string>> GetPrerequisiteIdsAsync(string courseId) =>
        Task.FromResult<IReadOnlyList<string>>(
            Items.Where(x => x.CourseID == courseId).Select(x => x.PrerequisiteCourseID).OrderBy(x => x).ToList());

    public Task<IReadOnlyList<CoursePrerequisite>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<CoursePrerequisite>>(Items.ToList());
}

/// <summary>内存版专业仓储（仅实现学生服务测试用到的方法）。</summary>
internal sealed class InMemoryMajorRepository : IMajorRepository
{
    public List<Major> Majors { get; } = [];

    public Task<bool> ExistsAsync(string majorId) =>
        Task.FromResult(Majors.Any(m => m.MajorID == majorId));

    public Task<Major?> GetByIdAsync(string majorId) =>
        Task.FromResult(Majors.FirstOrDefault(m => m.MajorID == majorId));

    public Task<(int Total, IReadOnlyList<Major> Items)> GetPagedAsync(string? keyword, int page, int pageSize) =>
        throw new NotSupportedException("本内存替身未实现 GetPagedAsync。");

    public Task<IReadOnlyList<Major>> GetAllAsync() =>
        throw new NotSupportedException("本内存替身未实现 GetAllAsync。");

    public Task AddAsync(Major major) =>
        throw new NotSupportedException("本内存替身未实现 AddAsync。");

    public Task UpdateAsync(Major major) =>
        throw new NotSupportedException("本内存替身未实现 UpdateAsync。");

    public Task DeleteAsync(string majorId) =>
        throw new NotSupportedException("本内存替身未实现 DeleteAsync。");

    public Task<bool> HasStudentsAsync(string majorId) =>
        throw new NotSupportedException("本内存替身未实现 HasStudentsAsync。");

    public Task<int> CountAsync() =>
        throw new NotSupportedException("本内存替身未实现 CountAsync。");

    public Task<string?> GetMaxIdAsync() =>
        throw new NotSupportedException("本内存替身未实现 GetMaxIdAsync。");
}

/// <summary>内存版学生仓储（仅实现服务测试用到的方法）。</summary>
internal sealed class InMemoryStudentRepository : IStudentRepository
{
    public List<Student> Students { get; } = [];

    public Dictionary<string, string> MajorNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task<(int Total, IReadOnlyList<StudentDetailRow> Items)> GetPagedAsync(
        string? keyword, string? majorId, string? gender, int page, int pageSize)
    {
        var query = Students.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(s => s.Sno.Contains(keyword) || s.Name.Contains(keyword));
        }

        if (!string.IsNullOrWhiteSpace(majorId))
        {
            query = query.Where(s => s.MajorID == majorId);
        }

        if (!string.IsNullOrWhiteSpace(gender))
        {
            query = query.Where(s => s.Gender == gender);
        }

        var all = query.OrderBy(s => s.Sno).Select(ToDetailRow).ToList();
        var items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult<(int, IReadOnlyList<StudentDetailRow>)>((all.Count, items));
    }

    public Task<StudentDetailRow?> GetDetailAsync(string sno)
    {
        var student = Students.FirstOrDefault(s => s.Sno == sno);
        return Task.FromResult(student is null ? null : ToDetailRow(student));
    }

    public Task<Student?> GetBySnoAsync(string sno) =>
        Task.FromResult(Students.FirstOrDefault(s => s.Sno == sno));

    public Task<bool> ExistsAsync(string sno) =>
        Task.FromResult(Students.Any(s => s.Sno == sno));

    public Task<IReadOnlyList<Student>> GetByMajorAsync(string majorId) =>
        Task.FromResult<IReadOnlyList<Student>>(Students.Where(s => s.MajorID == majorId).ToList());

    public Task AddAsync(Student student)
    {
        Students.Add(student);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Student student) => Task.CompletedTask;

    public Task DeleteAsync(string sno)
    {
        Students.RemoveAll(s => s.Sno == sno);
        return Task.CompletedTask;
    }

    public Task<int> CountAsync() => Task.FromResult(Students.Count);

    public Task<string?> GetMaxSnoAsync() =>
        Task.FromResult(Students.Count == 0 ? null : Students.Max(s => s.Sno));

    public Task<IReadOnlyList<NameValueRow>> CountByMajorAsync()
    {
        var rows = Students
            .GroupBy(s => s.MajorID)
            .Select(g => new NameValueRow
            {
                Name = MajorNames.GetValueOrDefault(g.Key) ?? g.Key,
                Value = g.Count(),
            })
            .ToList();
        return Task.FromResult<IReadOnlyList<NameValueRow>>(rows);
    }

    private StudentDetailRow ToDetailRow(Student student) => new()
    {
        Sno = student.Sno,
        Name = student.Name,
        Gender = student.Gender,
        Birthday = student.Birthday,
        MajorID = student.MajorID,
        MajorName = MajorNames.GetValueOrDefault(student.MajorID),
        HasAccount = true,
        MarkCount = 0,
    };
}

/// <summary>内存版课程时间表仓储。</summary>
internal sealed class InMemoryCourseScheduleRepository : ICourseScheduleRepository
{
    public List<CourseSchedule> Schedules { get; } = [];

    /// <summary>置为 true 时，AddRangeAsync 抛出异常，用于验证事务回滚分支。</summary>
    public bool FailOnAdd { get; set; }

    public int DeleteByCourseCount { get; private set; }

    public int AddRangeCount { get; private set; }

    private int _nextId = 1;

    public Task<IReadOnlyList<CourseSchedule>> GetByCourseAsync(string courseId) =>
        Task.FromResult<IReadOnlyList<CourseSchedule>>(
            Schedules
                .Where(s => s.CourseID == courseId)
                .OrderBy(s => s.Weekday)
                .ThenBy(s => s.StartSection)
                .Select(Clone)
                .ToList());

    public Task<IReadOnlyList<CourseSchedule>> GetByCourseIdsAsync(IReadOnlyCollection<string> courseIds)
    {
        var set = courseIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Task.FromResult<IReadOnlyList<CourseSchedule>>(
            Schedules.Where(s => set.Contains(s.CourseID)).Select(Clone).ToList());
    }

    public Task DeleteByCourseAsync(string courseId)
    {
        DeleteByCourseCount++;
        Schedules.RemoveAll(s => s.CourseID == courseId);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IReadOnlyList<CourseSchedule> schedules)
    {
        AddRangeCount++;
        if (FailOnAdd)
        {
            throw new InvalidOperationException("模拟写库失败");
        }

        foreach (var schedule in schedules)
        {
            var copy = Clone(schedule);
            copy.ScheduleID = _nextId++;
            Schedules.Add(copy);
        }

        return Task.CompletedTask;
    }

    private static CourseSchedule Clone(CourseSchedule source) => new()
    {
        ScheduleID = source.ScheduleID,
        CourseID = source.CourseID,
        Weekday = source.Weekday,
        StartSection = source.StartSection,
        EndSection = source.EndSection,
        Classroom = source.Classroom,
        WeekRange = source.WeekRange,
    };
}

/// <summary>
/// 内存版成绩（选课）仓储：把 Sno + CourseID 的 Mark 行存在内存里，
/// 并借助内存版课程/学生仓储拼装服务层需要的读模型。
/// 仅实现本测试工程用到的方法，未用到的查询抛出 NotSupportedException。
/// </summary>
internal sealed class InMemoryMarkRepository : IMarkRepository
{
    public List<Mark> Marks { get; } = [];

    public InMemoryCourseRepository? Courses { get; set; }

    public InMemoryStudentRepository? Students { get; set; }

    /// <summary>记录哪些（学号, 课程）来自培养计划，用于读模型的 InPlan 标记。</summary>
    public HashSet<(string Sno, string CourseId)> PlanPairs { get; } = [];

    /// <summary>专业培养计划（专业 → 课程编号列表），供 AddPlanForStudentAsync 使用。</summary>
    public Dictionary<string, List<string>> PlanByMajor { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>置为 true 时，UpdateScoreAsync 抛出异常，用于验证事务回滚分支。</summary>
    public bool FailOnUpdate { get; set; }

    public Task<IReadOnlyList<StudentCourseRow>> GetByStudentAsync(string sno)
    {
        var rows = Marks
            .Where(m => m.Sno == sno)
            .Select(m =>
            {
                var course = FindCourse(m.CourseID);
                return new StudentCourseRow
                {
                    CourseID = m.CourseID,
                    CourseName = course?.CourseName ?? string.Empty,
                    Hours = course?.Hours,
                    Credit = course?.Credit,
                    Mark = m.MarkValue,
                    HasMark = m.MarkValue.HasValue,
                    // 内存替身：未配置课程时按已发布处理（与既有测试兼容）；新测试可显式设置 Draft/Submitted 验证脱敏。
                    GradeStatus = course?.GradeStatus ?? "Locked",
                    InPlan = PlanPairs.Contains((sno, m.CourseID)),
                };
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<StudentCourseRow>>(rows);
    }

    public Task<IReadOnlyList<CourseStudentRow>> GetStudentsByCourseAsync(string courseId)
    {
        var rows = Marks
            .Where(m => m.CourseID == courseId)
            .Select(m =>
            {
                var student = FindStudent(m.Sno);
                return new CourseStudentRow
                {
                    Sno = m.Sno,
                    Name = student?.Name ?? string.Empty,
                    Gender = student?.Gender,
                    MajorName = student is null ? null : Students!.MajorNames.GetValueOrDefault(student.MajorID),
                    Mark = m.MarkValue,
                };
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<CourseStudentRow>>(rows);
    }

    public Task UpdateScoreAsync(string sno, string courseId, int? mark)
    {
        if (FailOnUpdate)
        {
            throw new InvalidOperationException("模拟写库失败");
        }

        var row = Marks.FirstOrDefault(m => m.Sno == sno && m.CourseID == courseId)
            ?? throw new InvalidOperationException($"学生「{sno}」在课程「{courseId}」中没有选课记录。");

        row.MarkValue = mark;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StudentAcademicRow>> GetStudentAcademicsAsync()
    {
        var rows = new List<StudentAcademicRow>();
        foreach (var student in Students?.Students ?? [])
        {
            var mine = Marks.Where(m => m.Sno == student.Sno).ToList();
            var graded = mine.Where(m => m.MarkValue.HasValue).ToList();

            rows.Add(new StudentAcademicRow
            {
                Sno = student.Sno,
                Name = student.Name,
                Gender = student.Gender,
                MajorID = student.MajorID,
                MajorName = Students!.MajorNames.GetValueOrDefault(student.MajorID),
                GradedCount = graded.Count,
                FailedCount = graded.Count(m => !GradeRules.IsPassed(m.MarkValue!.Value)),
                AverageScore = graded.Count == 0
                    ? 0m
                    : Math.Round(graded.Average(m => (decimal)m.MarkValue!.Value), 2),
                EarnedCredit = graded
                    .Where(m => GradeRules.IsPassed(m.MarkValue!.Value))
                    .Sum(m => FindCourse(m.CourseID)?.Credit ?? 0m),
                TotalCredit = mine.Sum(m => FindCourse(m.CourseID)?.Credit ?? 0m),
            });
        }

        return Task.FromResult<IReadOnlyList<StudentAcademicRow>>(rows);
    }

    public Task<IReadOnlyList<StudentAcademicRow>> GetStudentAcademicsByCoursesAsync(IReadOnlyList<string> courseIds)
    {
        if (courseIds.Count == 0) return Task.FromResult<IReadOnlyList<StudentAcademicRow>>([]);
        var allowed = courseIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows = new List<StudentAcademicRow>();
        foreach (var student in Students?.Students ?? [])
        {
            var mine = Marks.Where(m => m.Sno == student.Sno && allowed.Contains(m.CourseID)).ToList();
            if (mine.Count == 0) continue;

            var graded = mine.Where(m => m.MarkValue.HasValue).ToList();
            rows.Add(new StudentAcademicRow
            {
                Sno = student.Sno,
                Name = student.Name,
                Gender = student.Gender,
                MajorID = student.MajorID,
                MajorName = Students!.MajorNames.GetValueOrDefault(student.MajorID),
                GradedCount = graded.Count,
                FailedCount = graded.Count(m => !GradeRules.IsPassed(m.MarkValue!.Value)),
                AverageScore = graded.Count == 0
                    ? 0m
                    : Math.Round(graded.Average(m => (decimal)m.MarkValue!.Value), 2),
                EarnedCredit = graded
                    .Where(m => GradeRules.IsPassed(m.MarkValue!.Value))
                    .Sum(m => FindCourse(m.CourseID)?.Credit ?? 0m),
                TotalCredit = mine.Sum(m => FindCourse(m.CourseID)?.Credit ?? 0m),
            });
        }

        return Task.FromResult<IReadOnlyList<StudentAcademicRow>>(rows);
    }

    public Task<bool> ExistsAsync(string sno, string courseId) =>
        Task.FromResult(Marks.Any(m => m.Sno == sno && m.CourseID == courseId));

    public Task AddAsync(string sno, string courseId)
    {
        if (!Marks.Any(m => m.Sno == sno && m.CourseID == courseId))
        {
            Marks.Add(new Mark { Sno = sno, CourseID = courseId });
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(string sno, string courseId)
    {
        Marks.RemoveAll(m => m.Sno == sno && m.CourseID == courseId);
        return Task.CompletedTask;
    }

    public Task DeleteByStudentAsync(string sno)
    {
        Marks.RemoveAll(m => m.Sno == sno);
        return Task.CompletedTask;
    }

    public Task<int?> GetScoreAsync(string sno, string courseId) =>
        Task.FromResult(Marks.FirstOrDefault(m => m.Sno == sno && m.CourseID == courseId)?.MarkValue);

    public Task<int> AddMissingForMajorAsync(string majorId, string courseId)
    {
        var added = 0;
        foreach (var student in Students?.Students.Where(s => s.MajorID == majorId) ?? [])
        {
            if (Marks.All(m => !(m.Sno == student.Sno && m.CourseID == courseId)))
            {
                Marks.Add(new Mark { Sno = student.Sno, CourseID = courseId });
                PlanPairs.Add((student.Sno, courseId));
                added++;
            }
        }

        return Task.FromResult(added);
    }

    public Task<int> AddPlanForStudentAsync(string majorId, string sno)
    {
        var added = 0;
        foreach (var courseId in PlanByMajor.GetValueOrDefault(majorId) ?? [])
        {
            if (Marks.All(m => !(m.Sno == sno && m.CourseID == courseId)))
            {
                Marks.Add(new Mark { Sno = sno, CourseID = courseId });
                PlanPairs.Add((sno, courseId));
                added++;
            }
        }

        return Task.FromResult(added);
    }

    public Task<int> RemovePlanForStudentAsync(string oldMajorId, string sno)
    {
        var oldPlanCourses = PlanByMajor.GetValueOrDefault(oldMajorId) ?? [];
        var removed = Marks.RemoveAll(m =>
            m.Sno == sno && m.MarkValue is null && oldPlanCourses.Contains(m.CourseID));
        foreach (var courseId in oldPlanCourses)
        {
            PlanPairs.Remove((sno, courseId));
        }

        return Task.FromResult(removed);
    }

    public Task<int> DeleteNoScoreAsync(string majorId, string courseId)
    {
        var majorStudents = (Students?.Students.Where(s => s.MajorID == majorId) ?? [])
            .Select(s => s.Sno)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removed = Marks.RemoveAll(m =>
            m.CourseID == courseId && m.MarkValue is null && majorStudents.Contains(m.Sno));
        return Task.FromResult(removed);
    }

    public Task<IReadOnlyList<StudentMarkRow>> GetStudentsByMajorCourseAsync(string majorId, string courseId)
    {
        var rows = Marks
            .Where(m => m.CourseID == courseId)
            .Select(m => (Mark: m, Student: FindStudent(m.Sno)))
            .Where(x => x.Student is not null && x.Student.MajorID == majorId)
            .Select(x => new StudentMarkRow
            {
                Sno = x.Mark.Sno,
                Name = x.Student!.Name,
                Gender = x.Student.Gender,
                MajorName = Students!.MajorNames.GetValueOrDefault(x.Student.MajorID),
                Mark = x.Mark.MarkValue,
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<StudentMarkRow>>(rows);
    }

    public Task<int> CountAsync() => Task.FromResult(Marks.Count);

    public Task<int> CountGradedAsync() =>
        Task.FromResult(Marks.Count(m => m.MarkValue.HasValue));

    public Task<decimal> GetAverageScoreAsync()
    {
        var graded = Marks.Where(m => m.MarkValue.HasValue).Select(m => (decimal)m.MarkValue!.Value).ToList();
        return Task.FromResult(graded.Count == 0 ? 0m : Math.Round(graded.Average(), 2));
    }

    public Task<IReadOnlyList<AvailableCourseRow>> GetAvailableCoursesAsync(string sno)
    {
        var mine = Marks.Where(m => m.Sno == sno).Select(m => m.CourseID)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var student = FindStudent(sno);
        var plan = student is not null && PlanByMajor.TryGetValue(student.MajorID, out var list)
            ? list.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];
        var rows = (Courses?.Courses ?? [])
            .Where(c => !mine.Contains(c.CourseID))
            .Select(c => new AvailableCourseRow
            {
                CourseID = c.CourseID,
                CourseName = c.CourseName,
                Hours = c.Hours,
                Credit = c.Credit,
                InPlan = plan.Contains(c.CourseID),
            })
            .ToList();
        return Task.FromResult<IReadOnlyList<AvailableCourseRow>>(rows);
    }

    public Task<IReadOnlyList<CourseProgressRow>> GetCourseProgressAsync()
    {
        var rows = (Courses?.Courses ?? [])
            .Select(c =>
            {
                var courseMarks = Marks.Where(m => m.CourseID == c.CourseID).ToList();
                return new CourseProgressRow
                {
                    CourseID = c.CourseID,
                    CourseName = c.CourseName,
                    TotalCount = courseMarks.Count,
                    GradedCount = courseMarks.Count(m => m.MarkValue.HasValue),
                };
            })
            .ToList();
        return Task.FromResult<IReadOnlyList<CourseProgressRow>>(rows);
    }

    public Task<IReadOnlyList<CourseEnrollmentRow>> GetCourseEnrollmentsAsync(string majorId) =>
        throw new NotSupportedException("本内存替身未实现 GetCourseEnrollmentsAsync。");

    public Task<ScoreDistributionRow> GetDistributionAsync() =>
        throw new NotSupportedException("本内存替身未实现 GetDistributionAsync。");

    public Task<IReadOnlyList<NameValueDecimalRow>> GetMajorAveragesAsync() =>
        throw new NotSupportedException("本内存替身未实现 GetMajorAveragesAsync。");

    public Task<IReadOnlyList<NameValueRow>> GetSelectionsByCourseAsync() =>
        throw new NotSupportedException("本内存替身未实现 GetSelectionsByCourseAsync。");

    public Task<IReadOnlyList<CourseAnalysisRow>> GetCourseAnalysisAsync() =>
        throw new NotSupportedException("本内存替身未实现 GetCourseAnalysisAsync。");

    private Course? FindCourse(string courseId) =>
        Courses?.Courses.FirstOrDefault(c => c.CourseID == courseId);

    private Student? FindStudent(string sno) =>
        Students?.Students.FirstOrDefault(s => s.Sno == sno);
}

/// <summary>记录推送调用的成绩通知发布器替身。</summary>
internal sealed class FakeScoreNotificationPublisher : IScoreNotificationPublisher
{
    public List<(string CourseId, string CourseName, IReadOnlyCollection<string> StudentNos)> Calls { get; } = [];

    public Task PublishScoresAsync(string courseId, string courseName, IReadOnlyCollection<string> studentNos)
    {
        Calls.Add((courseId, courseName, studentNos));
        return Task.CompletedTask;
    }
}

/// <summary>花名册读取器替身：直接返回测试预置的行，不解析真实的 xlsx 流。</summary>
internal sealed class FakeRosterReader : IMarkRosterReader
{
    public List<RosterImportRow> Rows { get; } = [];

    public IReadOnlyList<RosterImportRow> Read(Stream stream) => Rows;
}

/// <summary>花名册导出器替身：记录服务层传入的导出数据并返回固定字节。</summary>
internal sealed class FakeRosterExporter : IRosterExporter
{
    public RosterExportDto? Captured { get; private set; }

    public byte[] Export(RosterExportDto roster)
    {
        Captured = roster;
        return [1, 2, 3];
    }

    public string GetContentType() => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public string GetFileName(RosterExportDto roster) => $"{roster.CourseName}-成绩花名册-20261218.xlsx";
}
/* ===================== 教务升级（公告 / 设置 / 审计 / 搜索）内存替身 ===================== */

/// <summary>内存版公告仓储：行为与 SqlSugar 实现对等的可见性/排序/分页语义。</summary>
internal sealed class InMemoryAnnouncementRepository : IAnnouncementRepository
{
    public List<Announcement> Items { get; } = [];

    public long NextId { get; set; } = 1;

    private static bool Matches(Announcement a, string? keyword, string? category)
    {
        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(a.Category, category.Trim(), StringComparison.Ordinal))
            return false;
        if (string.IsNullOrWhiteSpace(keyword)) return true;
        var kw = keyword.Trim();
        return a.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)
            || a.Category.Contains(kw, StringComparison.OrdinalIgnoreCase);
    }

    public Task<(int Total, IReadOnlyList<Announcement> Items)> GetVisiblePagedAsync(
        string? keyword, string? category, string visibleRole, int page, int pageSize)
    {
        var query = Items
            .Where(a => a.Status == "Published")
            .Where(a => a.TargetRole is null || a.TargetRole == visibleRole)
            .Where(a => Matches(a, keyword, category))
            .OrderByDescending(a => a.IsPinned)
            .ThenByDescending(a => a.PublishedAt ?? DateTime.MinValue)
            .ThenByDescending(a => a.AnnouncementID)
            .ToList();
        var slice = query.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult<(int, IReadOnlyList<Announcement>)>((query.Count, slice));
    }

    public Task<(int Total, IReadOnlyList<Announcement> Items)> GetManagePagedAsync(
        string? keyword, string? category, string? status, int page, int pageSize)
    {
        var query = Items
            .Where(a => Matches(a, keyword, category))
            .Where(a => string.IsNullOrWhiteSpace(status) || a.Status == status.Trim())
            .OrderByDescending(a => a.IsPinned)
            .ThenByDescending(a => a.PublishedAt ?? a.UpdatedAt)
            .ThenByDescending(a => a.AnnouncementID)
            .ToList();
        var slice = query.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult<(int, IReadOnlyList<Announcement>)>((query.Count, slice));
    }

    public Task<IReadOnlyList<Announcement>> GetLatestVisibleAsync(string visibleRole, int limit)
    {
        var rows = Items
            .Where(a => a.Status == "Published")
            .Where(a => a.TargetRole is null || a.TargetRole == visibleRole)
            .OrderByDescending(a => a.IsPinned)
            .ThenByDescending(a => a.PublishedAt ?? DateTime.MinValue)
            .ThenByDescending(a => a.AnnouncementID)
            .Take(limit)
            .ToList();
        return Task.FromResult<IReadOnlyList<Announcement>>(rows);
    }

    public Task<IReadOnlyList<Announcement>> SearchVisibleAsync(string keyword, string visibleRole, int max)
    {
        var rows = Items
            .Where(a => a.Status == "Published")
            .Where(a => a.TargetRole is null || a.TargetRole == visibleRole)
            .Where(a => Matches(a, keyword, null))
            .OrderByDescending(a => a.IsPinned)
            .ThenByDescending(a => a.PublishedAt ?? DateTime.MinValue)
            .Take(max)
            .ToList();
        return Task.FromResult<IReadOnlyList<Announcement>>(rows);
    }

    public Task<IReadOnlyList<Announcement>> SearchAllAsync(string keyword, int max)
    {
        var rows = Items
            .Where(a => Matches(a, keyword, null))
            .OrderByDescending(a => a.IsPinned)
            .ThenByDescending(a => a.PublishedAt ?? a.UpdatedAt)
            .Take(max)
            .ToList();
        return Task.FromResult<IReadOnlyList<Announcement>>(rows);
    }

    public Task<Announcement?> GetByIdAsync(long id) =>
        Task.FromResult(Items.FirstOrDefault(a => a.AnnouncementID == id));

    public Task<long> AddAsync(Announcement entity)
    {
        entity.AnnouncementID = NextId++;
        Items.Add(entity);
        return Task.FromResult(entity.AnnouncementID);
    }

    public Task UpdateAsync(Announcement entity)
    {
        var index = Items.FindIndex(a => a.AnnouncementID == entity.AnnouncementID);
        if (index >= 0) Items[index] = entity;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(long id)
    {
        Items.RemoveAll(a => a.AnnouncementID == id);
        return Task.CompletedTask;
    }
}

/// <summary>内存版系统设置仓储。</summary>
internal sealed class InMemorySystemSettingRepository : ISystemSettingRepository
{
    public Dictionary<string, SystemSetting> Map { get; } = new(StringComparer.Ordinal);

    public Task<IReadOnlyList<SystemSetting>> GetAllAsync() =>
        Task.FromResult<IReadOnlyList<SystemSetting>>(Map.Values.OrderBy(s => s.SettingKey).ToList());

    public Task UpsertManyAsync(IReadOnlyCollection<SystemSetting> items)
    {
        foreach (var item in items)
        {
            Map[item.SettingKey] = new SystemSetting
            {
                SettingKey = item.SettingKey,
                SettingValue = item.SettingValue,
                UpdatedAt = item.UpdatedAt,
            };
        }
        return Task.CompletedTask;
    }
}

/// <summary>内存版操作日志仓储。</summary>
internal sealed class InMemoryAuditLogRepository : IAuditLogRepository
{
    public List<AuditLog> Items { get; } = [];

    public long NextId { get; set; } = 1;

    public Task<(int Total, IReadOnlyList<AuditLog> Items)> GetPagedAsync(
        string? keyword, bool? success, DateTime? from, DateTime? to, int page, int pageSize)
    {
        IEnumerable<AuditLog> query = Items;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim();
            query = query.Where(l =>
                l.LoginName.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || l.Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || l.Action.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || l.Path.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || l.Detail.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }
        if (success.HasValue) query = query.Where(l => l.Success == success.Value);
        if (from.HasValue) query = query.Where(l => l.CreatedAt >= from.Value);
        if (to.HasValue) query = query.Where(l => l.CreatedAt <= to.Value);

        var ordered = query.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.LogID).ToList();
        var slice = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult<(int, IReadOnlyList<AuditLog>)>((ordered.Count, slice));
    }

    public Task AddAsync(AuditLog log)
    {
        log.LogID = NextId++;
        Items.Add(log);
        return Task.CompletedTask;
    }
}

/// <summary>公告推送发布器替身：记录每次推送调用。</summary>
internal sealed class FakeAnnouncementPublisher : IAnnouncementPublisher
{
    public List<(long Id, string Title, string Category, string Summary, string? TargetRole, DateTime PublishedAt)> Calls { get; } = [];

    public Task PublishAsync(long id, string title, string category, string summary, string? targetRole, DateTime publishedAt)
    {
        Calls.Add((id, title, category, summary, targetRole, publishedAt));
        return Task.CompletedTask;
    }
}

/// <summary>内存版全局搜索仓储。</summary>
internal sealed class InMemorySearchRepository : ISearchRepository
{
    public List<SearchStudentRow> Students { get; } = [];

    public List<SearchCourseRow> Courses { get; } = [];

    public List<SearchMajorRow> Majors { get; } = [];

    public List<SearchUserRow> Accounts { get; } = [];

    public Task<IReadOnlyList<SearchStudentRow>> SearchStudentsAsync(string keyword, int max) =>
        Task.FromResult<IReadOnlyList<SearchStudentRow>>(Students
            .Where(s => Contains(s.Sno, keyword) || Contains(s.Name, keyword) || Contains(s.MajorName, keyword))
            .Take(max).ToList());

    public Task<IReadOnlyList<SearchCourseRow>> SearchCoursesAsync(string keyword, int max) =>
        Task.FromResult<IReadOnlyList<SearchCourseRow>>(Courses
            .Where(c => Contains(c.CourseID, keyword) || Contains(c.CourseName, keyword))
            .Take(max).ToList());

    public Task<IReadOnlyList<SearchMajorRow>> SearchMajorsAsync(string keyword, int max) =>
        Task.FromResult<IReadOnlyList<SearchMajorRow>>(Majors
            .Where(m => Contains(m.MajorID, keyword) || Contains(m.MajorName, keyword))
            .Take(max).ToList());

    public Task<IReadOnlyList<SearchUserRow>> SearchAccountsAsync(string keyword, int max) =>
        Task.FromResult<IReadOnlyList<SearchUserRow>>(Accounts
            .Where(u => Contains(u.LoginName, keyword) || Contains(u.Name, keyword))
            .Take(max).ToList());

    private static bool Contains(string? source, string keyword) =>
        source is not null && source.Contains(keyword, StringComparison.OrdinalIgnoreCase);
}
