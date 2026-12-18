namespace StudentScore.Domain.Common;

/// <summary>
/// 成绩与绩点的领域规则（纯逻辑，可脱离数据库单元测试）。
/// </summary>
public static class GradeRules
{
    public const int MinScore = 0;
    public const int MaxScore = 100;
    public const int PassScore = 60;

    /// <summary>成绩是否在合法区间 [0,100]。</summary>
    public static bool IsValidScore(int score) => score is >= MinScore and <= MaxScore;

    /// <summary>成绩是否及格。</summary>
    public static bool IsPassed(int score) => score >= PassScore;

    /// <summary>
    /// 百分制成绩换算 5 分制绩点：绩点 = (成绩 - 50) / 10，60 分 → 1.0，100 分 → 5.0，低于 60 分为 0。
    /// </summary>
    public static decimal ToGradePoint(int score)
    {
        if (!IsValidScore(score))
        {
            throw new BusinessException($"成绩 {score} 超出 0~100 的合法范围。");
        }

        return IsPassed(score) ? Math.Round((score - 50m) / 10m, 1) : 0m;
    }
}