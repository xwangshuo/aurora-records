namespace StudentScore.Domain.Common;

/// <summary>学业状态等级：看板预警与学业画像共用的领域枚举。</summary>
public enum AcademicStandingLevel
{
    /// <summary>优秀：加权均分不低于 90 且无挂科。</summary>
    Excellent,

    /// <summary>良好：均分处于 [75, 90) 且无挂科。</summary>
    Good,

    /// <summary>关注：存在挂科或均分低于 75；无成绩学生也归入此档。</summary>
    Attention,

    /// <summary>高风险：挂科 3 门及以上，或加权均分低于 60。</summary>
    HighRisk,
}

/// <summary>
/// 学业状态判定规则。纯领域逻辑，不依赖数据库与 ASP.NET，可独立单元测试。
/// 判定语义与前端约定保持一致：无成绩 → 关注；挂科多或均分过低 → 高风险。
/// </summary>
public static class AcademicStanding
{
    /// <summary>优秀均分线。</summary>
    public const decimal ExcellentAverage = 90m;

    /// <summary>关注均分线（低于该值进入关注；无成绩同样进入关注）。</summary>
    public const decimal AttentionAverage = 75m;

    /// <summary>高风险均分线（低于该值直接判定高风险）。</summary>
    public const decimal RiskAverage = 60m;

    /// <summary>高风险挂科门数阈值（达到即高风险）。</summary>
    public const int RiskFailedCount = 3;

    /// <summary>
    /// 依据加权均分、挂科门数与已出分门数判定学业状态。
    /// 判定顺序：无成绩 → 关注；挂科 ≥ 3 门或均分 &lt; 60 → 高风险；
    /// 挂科 ≥ 1 门或均分 &lt; 75 → 关注；均分 ≥ 90 且无挂科 → 优秀；其余 → 良好。
    /// </summary>
    /// <param name="averageScore">加权平均分（无成绩时传 0）。</param>
    /// <param name="failedCount">挂科门数（成绩低于 60 的课程数）。</param>
    /// <param name="gradedCount">已出分门数。</param>
    public static AcademicStandingLevel Evaluate(decimal averageScore, int failedCount, int gradedCount)
    {
        // 尚未出分时无法评估学业水平，统一按“关注”提示辅导员跟进。
        if (gradedCount <= 0)
        {
            return AcademicStandingLevel.Attention;
        }

        if (failedCount >= RiskFailedCount || averageScore < RiskAverage)
        {
            return AcademicStandingLevel.HighRisk;
        }

        if (failedCount >= 1 || averageScore < AttentionAverage)
        {
            return AcademicStandingLevel.Attention;
        }

        if (averageScore >= ExcellentAverage && failedCount == 0)
        {
            return AcademicStandingLevel.Excellent;
        }

        return AcademicStandingLevel.Good;
    }

    /// <summary>等级的中文标签，供接口与界面直接展示。</summary>
    public static string ToLabel(AcademicStandingLevel level) => level switch
    {
        AcademicStandingLevel.Excellent => "优秀",
        AcademicStandingLevel.Good => "良好",
        AcademicStandingLevel.Attention => "关注",
        AcademicStandingLevel.HighRisk => "高风险",
        _ => "关注",
    };
}