using StudentScore.Application.Dtos.Dashboard;

namespace StudentScore.Application.Common;

/// <summary>
/// 成绩分数段划分：学业画像、课程统计等接口共用同一套段名，保证前端图表口径一致。
/// </summary>
public static class ScoreBands
{
    /// <summary>分段名称，顺序固定：90-100、80-89、70-79、60-69、不及格。</summary>
    public static readonly string[] Names = ["90-100", "80-89", "70-79", "60-69", "不及格"];

    /// <summary>返回成绩所属分段的下标（0 ~ 4），与 <see cref="Names"/> 对应。</summary>
    public static int IndexOf(int score) => score switch
    {
        >= 90 => 0,
        >= 80 => 1,
        >= 70 => 2,
        >= 60 => 3,
        _ => 4,
    };

    /// <summary>按分段统计门数，始终输出 5 个分段（无数据的段计 0）。</summary>
    public static List<NameValueDto> Build(IEnumerable<int> scores)
    {
        var counts = new int[Names.Length];
        foreach (var score in scores)
        {
            counts[IndexOf(score)]++;
        }

        return Enumerable.Range(0, Names.Length)
            .Select(i => new NameValueDto(Names[i], counts[i]))
            .ToList();
    }
}