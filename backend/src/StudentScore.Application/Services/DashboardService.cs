using StudentScore.Application.Dtos.Dashboard;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>首页看板与成绩分析服务。</summary>
public sealed class DashboardService(
    IMajorRepository majors,
    ICourseRepository courses,
    IStudentRepository students,
    IMarkRepository marks,
    IUserRepository users)
{
    public async Task<DashboardOverviewDto> GetOverviewAsync()
    {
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
            ScoreDistribution =
            [
                new NameValueDto("优秀", distribution.Excellent),
                new NameValueDto("良好", distribution.Good),
                new NameValueDto("中等", distribution.Medium),
                new NameValueDto("及格", distribution.Pass),
                new NameValueDto("不及格", distribution.Fail),
            ],
        };
    }

    public async Task<List<CourseAnalysisDto>> GetCourseAnalysisAsync()
    {
        var rows = await marks.GetCourseAnalysisAsync();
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
        // 顺序 await：SqlSugar 的同一个连接不保证并发安全。
        var academicRows = await marks.GetStudentAcademicsAsync();
        var majorRows = await majors.GetAllAsync();
        var courseRows = await marks.GetCourseProgressAsync();

        // 优秀学生：至少 3 门已出分，按均分降序取前 6；并列时按学号升序，保证结果稳定。
        var topStudents = academicRows
            .Where(row => row.GradedCount >= 3)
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

        // 专业统计：以专业表为准（含无学生专业），均分与及格率只统计已出分学生。
        var academicByMajor = academicRows
            .ToLookup(row => row.MajorID ?? string.Empty, StringComparer.OrdinalIgnoreCase);
        var majorStats = majorRows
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

        // 待录成绩课程：未出分人数大于 0，按未出分人数降序。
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
        var standingSummary = standingOrder
            .Select(level => new NameValueDto(AcademicStanding.ToLabel(level), standingCounts.GetValueOrDefault(level)))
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
}