using StudentScore.Application.Abstractions;
using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>单门课程成绩统计服务：均分、及格率、最高/最低分与分数段分布。教师仅可查看本人任课课程。</summary>
public sealed class CourseStatsService(
    ICourseRepository courses,
    IMarkRepository marks,
    ICourseTeacherRepository courseTeachers,
    ICurrentUser currentUser)
{
    public async Task<CourseStatsDto> GetCourseStatsAsync(string courseId)
    {
        var course = await courses.GetByIdAsync(courseId)
            ?? throw new BusinessException("课程不存在。", 404);
        await CourseAccess.EnsureCanManageAsync(courseTeachers, currentUser, course.CourseID);

        var rows = await marks.GetStudentsByCourseAsync(courseId);
        var scores = rows.Where(row => row.Mark.HasValue).Select(row => row.Mark!.Value).ToList();

        var passed = scores.Count(GradeRules.IsPassed);
        return new CourseStatsDto
        {
            CourseID = course.CourseID,
            CourseName = course.CourseName,
            TotalCount = rows.Count,
            GradedCount = scores.Count,
            UngradedCount = rows.Count - scores.Count,
            AverageScore = scores.Count == 0 ? 0m : Math.Round(scores.Average(score => (decimal)score), 2),
            PassRate = scores.Count == 0 ? 0m : Math.Round(passed * 100m / scores.Count, 2),
            MaxScore = scores.Count == 0 ? 0 : scores.Max(),
            MinScore = scores.Count == 0 ? 0 : scores.Min(),
            Bands = ScoreBands.Build(scores),
        };
    }
}