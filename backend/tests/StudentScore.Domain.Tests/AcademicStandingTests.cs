using StudentScore.Domain.Common;

namespace StudentScore.Domain.Tests;

/// <summary>
/// 学业状态判定规则单元测试：覆盖 0 分、59.9/60/74.9/75/89.9/90 等边界，
/// 挂科 1/2/3 门以及完全无成绩的场景。
/// </summary>
public class AcademicStandingTests
{
    [Theory]
    [InlineData(0, 1, 1, AcademicStandingLevel.HighRisk)] // 0 分：均分低于 60
    [InlineData(59.9, 1, 1, AcademicStandingLevel.HighRisk)] // 高风险均分线下沿
    [InlineData(60, 0, 1, AcademicStandingLevel.Attention)] // 60 分及格但低于关注线
    [InlineData(74.9, 0, 1, AcademicStandingLevel.Attention)] // 关注均分线下沿
    [InlineData(75, 0, 1, AcademicStandingLevel.Good)] // 良好下沿
    [InlineData(89.9, 0, 1, AcademicStandingLevel.Good)] // 优秀均分线下沿
    [InlineData(90, 0, 1, AcademicStandingLevel.Excellent)] // 优秀下沿
    [InlineData(100, 0, 1, AcademicStandingLevel.Excellent)] // 满分
    public void Evaluate_按均分边界判定等级(
        double averageScore, int failedCount, int gradedCount, AcademicStandingLevel expected)
    {
        var level = AcademicStanding.Evaluate((decimal)averageScore, failedCount, gradedCount);

        Assert.Equal(expected, level);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Evaluate_挂科不足三门且均分高于75为关注(int failedCount)
    {
        // 均分 88（≥75）但存在挂科，仍应提示关注。
        var level = AcademicStanding.Evaluate(88m, failedCount, 6);

        Assert.Equal(AcademicStandingLevel.Attention, level);
    }

    [Fact]
    public void Evaluate_挂科三门及以上直接高风险()
    {
        // 即使均分很高，挂科达到 3 门也判定高风险。
        var level = AcademicStanding.Evaluate(95m, AcademicStanding.RiskFailedCount, 6);

        Assert.Equal(AcademicStandingLevel.HighRisk, level);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(95, 0)]
    public void Evaluate_无成绩学生归入关注(double averageScore, int failedCount)
    {
        // gradedCount = 0 时，无论均分与挂科数如何都归入关注。
        var level = AcademicStanding.Evaluate((decimal)averageScore, failedCount, 0);

        Assert.Equal(AcademicStandingLevel.Attention, level);
    }

    [Theory]
    [InlineData(AcademicStandingLevel.Excellent, "优秀")]
    [InlineData(AcademicStandingLevel.Good, "良好")]
    [InlineData(AcademicStandingLevel.Attention, "关注")]
    [InlineData(AcademicStandingLevel.HighRisk, "高风险")]
    public void ToLabel_返回约定中文标签(AcademicStandingLevel level, string expected)
    {
        Assert.Equal(expected, AcademicStanding.ToLabel(level));
    }

    [Fact]
    public void 阈值常量与接口契约一致()
    {
        Assert.Equal(90m, AcademicStanding.ExcellentAverage);
        Assert.Equal(75m, AcademicStanding.AttentionAverage);
        Assert.Equal(60m, AcademicStanding.RiskAverage);
        Assert.Equal(3, AcademicStanding.RiskFailedCount);
    }
}