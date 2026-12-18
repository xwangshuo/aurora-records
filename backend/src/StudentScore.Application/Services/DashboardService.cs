using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Dashboard;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>
/// 首页看板与成绩分析服务。仅管理员与教师可见（学生请使用本人档案/成绩单接口）。
/// 数据范围：管理员=全校；教师=本人任课课程（「我的教学班」）。
/// </summary>
public sealed class DashboardService(
    ICurrentUser currentUser,
    ICourseTeacherRepository courseTeachers,
    IMajorRepository majors,
    ICourseRepository courses,
    IStudentRepository students,
    IMarkRepository marks,
    IUserRepository users)
{
    public async Task<DashboardOverviewDto> GetOverviewAsync()
    {
        EnsureStaff();

        if (CourseAccess.IsTeacher(currentUser))
        {
            return await GetTeacherOverviewAsync();
        }

        // 注意：SqlSugar 的同一个连接不保证并发安全，这里顺序查询而不是 Task.WhenAll。
        var majorCount = await majors.CountAsync();
        var courseCount = await courses.CountAsync();
        var studentCount = await students.CountAsync();
        var teacherCount = await users.CountByRoleAsync(RoleNames.Teacher);
        var selectionCount = await marks.CountAsync();
        var gradedCount = await marks.CountGradedAsync();
        var averageScore = await marks.GetAverageScoreAsync();

        return new DashboardOverviewDto
        {
            MajorCount = majorCount,
            CourseCount = courseCount,
            StudentCount = studentCount,
            TeacherCount = teacherCount,
            SelectionCount = selectionCount,
            GradedCount = gradedCount,
            AverageScore = Math.Round(averageScore, 2),
        };
    }

    public async Task<DashboardChartsDto> GetChartsAsync()
    {
        EnsureStaff();

        if (CourseAccess.IsTeacher(currentUser))
        {
            return await GetTeacherChartsAsync();
        }

        var studentsByMajor = await students.CountByMajorAsync();
        var selectionsByCourse = await marks.GetSelectionsByCourseAsync();
        var averageByMajor = await marks.GetMajorAveragesAsync();
        var distribution = await marks.GetDistributionAsync();

        return new DashboardChartsDto
        {
            StudentsByMajor = studentsByMajor.Select(row => new NameValueDto(row.Name, row.Value)).ToList(),
            SelectionsByCourse = selectionsByCourse.Select(row => new NameValueDto(row.Name, row.Value)).ToList(),
            AverageByMajor = averageByMajor
                .Select(row => new NameValueDecimalDto(row.Name, Math.Round(row.Value, 2)))
                .ToList(),
            ScoreDistribution = BuildDistributionDto(distribution.Excellent, distribution.Good, distribution.Medium, distribution.Pass, distribution.Fail),
        };
    }

    public async Task<List<CourseAnalysisDto>> GetCourseAnalysisAsync()
    {
        EnsureStaff();

        var rows = await marks.GetCourseAnalysisAsync();
        var scope = await CourseAccess.GetScopedCourseIdsAsync(courseTeachers, currentUser);
        if (scope is not null)
        {
            var allowed = scope.ToHashSet(StringComparer.OrdinalIgnoreCase);
            rows = rows.Where(row => allowed.Contains(row.CourseID)).ToList();
        }

        return rows.Select(row => new CourseAnalysisDto
        {
            CourseID = row.CourseID,
            CourseName = row.CourseName,
            Average = Math.Round(row.Average, 2),
            PassRate = Math.Round(row.PassRate, 2),
            Max = row.Max,
            Min = row.Min,
            Total = row.Total,
        }).ToList();
    }

    public async Task<DashboardInsightsDto> GetInsightsAsync()
    {
        EnsureStaff();

        var isTeacher = CourseAccess.IsTeacher(currentUser);
        IReadOnlyList<string>? scope = isTeacher
            ? (await CourseAccess.GetScopedCourseIdsAsync(courseTeachers, currentUser) ?? [])
            : null;

        // 顺序 await：SqlSugar 的同一个连接不保证并发安全。
        var academicRows = scope is null
            ? await marks.GetStudentAcademicsAsync()
            : await marks.GetStudentAcademicsByCoursesAsync(scope);
        var courseRows = await marks.GetCourseProgressAsync();
        if (scope is not null)
        {
            var allowed = scope.ToHashSet(StringComparer.OrdinalIgnoreCase);
            courseRows = courseRows.Where(row => allowed.Contains(row.CourseID)).ToList();
        }

        // 优秀学生：管理员口径为已出分 ≥ 3 门；教师教学班范围较小，已出分 ≥ 1 门即可上榜。
        var minGraded = isTeacher ? 1 : 3;
        var topStudents = academicRows
            .Where(row => row.GradedCount >= minGraded)
            .OrderByDescending(row => row.AverageScore)
            .ThenBy(row => row.Sno, StringComparer.Ordinal)
            .Take(6)
            .Select(row => new TopStudentDto
            {
                Sno = row.Sno,
                Name = row.Name,
                MajorName = row.MajorName,
                AverageScore = Math.Round(row.AverageScore, 2),
                GradedCount = row.GradedCount,
            })
            .ToList();

        // 学业预警：有成绩且（挂科≥1 或均分<60），按挂科数降序、均分升序取前 8。
        var atRiskStudents = academicRows
            .Where(row => row.GradedCount > 0
                && (row.FailedCount >= 1 || row.AverageScore < AcademicStanding.RiskAverage))
            .OrderByDescending(row => row.FailedCount)
            .ThenBy(row => row.AverageScore)
            .ThenBy(row => row.Sno, StringComparer.Ordinal)
            .Take(8)
            .Select(row =>
            {
                var level = AcademicStanding.Evaluate(row.AverageScore, row.FailedCount, row.GradedCount);
                return new AtRiskStudentDto
                {
                    Sno = row.Sno,
                    Name = row.Name,
                    MajorName = row.MajorName,
                    FailedCount = row.FailedCount,
                    AverageScore = Math.Round(row.AverageScore, 2),
                    Standing = level.ToString(),
                    StandingLabel = AcademicStanding.ToLabel(level),
                };
            })
            .ToList();

        // 专业统计与学业状态分布是全校口径，仅管理员返回；教师视角不暴露其他专业数据。
        var majorStats = new List<MajorStatsDto>();
        var standingSummary = new List<NameValueDto>();
        if (!isTeacher)
        {
            var majorRows = await majors.GetAllAsync();
            var academicByMajor = academicRows
                .ToLookup(row => row.MajorID ?? string.Empty, StringComparer.OrdinalIgnoreCase);
            majorStats = majorRows
                .Select(major =>
                {
                    var members = academicByMajor[major.MajorID].ToList();
                    var graded = members.Where(row => row.GradedCount > 0).ToList();
                    // 及格率口径：已出分成绩中 ≥60 分的成绩占比（与课程分析、录入页口径一致）。
                    var gradedTotal = graded.Sum(row => row.GradedCount);
                    var passedGrades = graded.Sum(row => row.GradedCount - row.FailedCount);
                    return new MajorStatsDto
                    {
                        MajorID = major.MajorID,
                        MajorName = major.MajorName,
                        StudentCount = members.Count,
                        AverageScore = graded.Count == 0 ? 0m : Math.Round(graded.Average(row => row.AverageScore), 2),
                        PassRate = gradedTotal == 0 ? 0m : Math.Round(passedGrades * 100m / gradedTotal, 2),
                    };
                })
                .OrderBy(row => row.MajorID, StringComparer.Ordinal)
                .ToList();

            // 学业状态分布：名称与顺序固定，无成绩学生由 Evaluate 归入「关注」。
            var standingCounts = academicRows
                .Select(row => AcademicStanding.Evaluate(row.AverageScore, row.FailedCount, row.GradedCount))
                .GroupBy(level => level)
                .ToDictionary(group => group.Key, group => group.Count());
            AcademicStandingLevel[] standingOrder =
            [
                AcademicStandingLevel.Excellent,
                AcademicStandingLevel.Good,
                AcademicStandingLevel.Attention,
                AcademicStandingLevel.HighRisk,
            ];
            standingSummary = standingOrder
                .Select(level => new NameValueDto(AcademicStanding.ToLabel(level), standingCounts.GetValueOrDefault(level)))
                .ToList();
        }

        // 待录成绩课程：未出分人数大于 0，按未出分人数降序（教师仅本人任课课程）。
        var ungradedCourses = courseRows
            .Select(row => new UngradedCourseDto
            {
                CourseID = row.CourseID,
                CourseName = row.CourseName,
                TotalCount = row.TotalCount,
                GradedCount = row.GradedCount,
                UngradedCount = row.TotalCount - row.GradedCount,
            })
            .Where(row => row.UngradedCount > 0)
            .OrderByDescending(row => row.UngradedCount)
            .ThenBy(row => row.CourseID, StringComparer.Ordinal)
            .ToList();

        return new DashboardInsightsDto
        {
            TopStudents = topStudents,
            AtRiskStudents = atRiskStudents,
            MajorStats = majorStats,
            UngradedCourses = ungradedCourses,
            StandingSummary = standingSummary,
        };
    }

    private void EnsureStaff()
    {
        if (!CourseAccess.IsAdmin(currentUser) && !CourseAccess.IsTeacher(currentUser))
        {
            throw new BusinessException("仅管理员与教师可以查看看板数据。", 403);
        }
    }

    private async Task<DashboardOverviewDto> GetTeacherOverviewAsync()
    {
        var scope = await CourseAccess.GetScopedCourseIdsAsync(courseTeachers, currentUser) ?? [];
        var scopeSet = scope.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ownCourses = (await courses.GetAllAsync())
            .Where(c => scopeSet.Contains(c.CourseID))
            .ToList();

        var studentSnos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var majorNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int selectionCount = 0, gradedCount = 0;
        decimal scoreSum = 0m;

        foreach (var course in ownCourses)
        {
            var rows = await marks.GetStudentsByCourseAsync(course.CourseID);
            selectionCount += rows.Count;
            foreach (var row in rows)
            {
                studentSnos.Add(row.Sno);
                if (!string.IsNullOrWhiteSpace(row.MajorName)) majorNames.Add(row.MajorName!);
                if (row.Mark.HasValue)
                {
                    gradedCount++;
                    scoreSum += row.Mark.Value;
                }
            }
        }

        return new DashboardOverviewDto
        {
            MajorCount = majorNames.Count,
            CourseCount = ownCourses.Count,
            StudentCount = studentSnos.Count,
            TeacherCount = 0,
            SelectionCount = selectionCount,
            GradedCount = gradedCount,
            AverageScore = gradedCount == 0 ? 0m : Math.Round(scoreSum / gradedCount, 2),
        };
    }

    private async Task<DashboardChartsDto> GetTeacherChartsAsync()
    {
        var scope = await CourseAccess.GetScopedCourseIdsAsync(courseTeachers, currentUser) ?? [];
        var scopeSet = scope.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ownCourses = (await courses.GetAllAsync())
            .Where(c => scopeSet.Contains(c.CourseID))
            .ToList();

        var selections = new List<NameValueDto>();
        var majorCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int excellent = 0, good = 0, medium = 0, pass = 0, fail = 0;

        foreach (var course in ownCourses)
        {
            var rows = await marks.GetStudentsByCourseAsync(course.CourseID);
            selections.Add(new NameValueDto(course.CourseName, rows.Count));

            var seenStudent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                if (seenStudent.Add(row.Sno) && !string.IsNullOrWhiteSpace(row.MajorName))
                {
                    majorCounts[row.MajorName!] = majorCounts.GetValueOrDefault(row.MajorName!) + 1;
                }

                if (!row.Mark.HasValue) continue;
                var score = row.Mark.Value;
                if (score >= 90) excellent++;
                else if (score >= 80) good++;
                else if (score >= 70) medium++;
                else if (score >= 60) pass++;
                else fail++;
            }
        }

        return new DashboardChartsDto
        {
            StudentsByMajor = majorCounts
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new NameValueDto(kv.Key, kv.Value))
                .ToList(),
            SelectionsByCourse = selections
                .OrderByDescending(x => x.Value)
                .ThenBy(x => x.Name, StringComparer.Ordinal)
                .ToList(),
            AverageByMajor = [],
            ScoreDistribution = BuildDistributionDto(excellent, good, medium, pass, fail),
        };
    }

    private static List<NameValueDto> BuildDistributionDto(int excellent, int good, int medium, int pass, int fail) =>
    [
        new NameValueDto("优秀", excellent),
        new NameValueDto("良好", good),
        new NameValueDto("中等", medium),
        new NameValueDto("及格", pass),
        new NameValueDto("不及格", fail),
    ];
}