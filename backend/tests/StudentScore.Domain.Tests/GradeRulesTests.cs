using StudentScore.Domain.Common;

namespace StudentScore.Domain.Tests;

/// <summary>
/// 成绩领域规则单元测试：校验区间、及格线、绩点换算。
/// </summary>
public class GradeRulesTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(59, true)]
    [InlineData(60, true)]
    [InlineData(100, true)]
    [InlineData(-1, false)]
    [InlineData(101, false)]
    public void IsValidScore_仅接受0到100(int score, bool expected)
    {
        Assert.Equal(expected, GradeRules.IsValidScore(score));
    }

    [Theory]
    [InlineData(100, 5.0)]
    [InlineData(95, 4.5)]
    [InlineData(60, 1.0)]
    [InlineData(59, 0)]
    [InlineData(50, 0)]
    [InlineData(0, 0)]
    public void ToGradePoint_按公式换算且不及格为零(int score, double expected)
    {
        Assert.Equal((decimal)expected, GradeRules.ToGradePoint(score));
    }

    [Fact]
    public void ToGradePoint_非法成绩抛出业务异常()
    {
        var exception = Assert.Throws<BusinessException>(() => GradeRules.ToGradePoint(101));
        Assert.Contains("超出", exception.Message);
    }

    [Theory]
    [InlineData(60, true)]
    [InlineData(59, false)]
    public void IsPassed_以60分为及格线(int score, bool expected)
    {
        Assert.Equal(expected, GradeRules.IsPassed(score));
    }
}