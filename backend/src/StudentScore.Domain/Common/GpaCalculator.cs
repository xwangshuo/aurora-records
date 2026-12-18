namespace StudentScore.Domain.Common;

/// <summary>单门课程的成绩与学分输入。</summary>
public readonly record struct CourseScore(int? Score, decimal Credit);

/// <summary>成绩单汇总结果。</summary>
public sealed record GpaResult(
    int TotalCourses,
    int GradedCourses,
    decimal TotalCredit,
    decimal EarnedCredit,
    decimal AverageScore,
    decimal AverageGradePoint);

/// <summary>
/// GPA 计算器：加权平均分、加权平均绩点、总学分与已获得学分。
/// </summary>
public static class GpaCalculator
{
    public static GpaResult Calculate(IEnumerable<CourseScore> courses)
    {
        ArgumentNullException.ThrowIfNull(courses);

        var list = courses.ToList();
        var graded = list.Where(c => c.Score.HasValue).ToList();

        var totalCredit = list.Sum(c => c.Credit);
        var earnedCredit = list.Where(c => c.Score.HasValue && GradeRules.IsPassed(c.Score!.Value))
            .Sum(c => c.Credit);

        decimal averageScore = 0;
        decimal averageGpa = 0;

        if (graded.Count > 0)
        {
            averageScore = Math.Round(graded.Average(c => (decimal)c.Score!.Value), 2);

            var weightedCredit = graded.Sum(c => c.Credit);
            if (weightedCredit > 0)
            {
                var weightedPoint = graded.Sum(c =>
                    GradeRules.ToGradePoint(c.Score!.Value) * c.Credit);
                averageGpa = Math.Round(weightedPoint / weightedCredit, 2);
            }
        }

        return new GpaResult(
            list.Count,
            graded.Count,
            Math.Round(totalCredit, 2),
            Math.Round(earnedCredit, 2),
            averageScore,
            averageGpa);
    }
}