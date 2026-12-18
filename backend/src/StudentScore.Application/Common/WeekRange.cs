using System.Globalization;
using System.Text.RegularExpressions;

namespace StudentScore.Application.Common;

/// <summary>
/// 周次区间解析与重叠判断。支持形如 "1-16"、"3-5, 8-10"、"第6周"、"2、4、6" 的周次描述。
/// </summary>
public static class WeekRange
{
    private static readonly char[] Separators = [',', '，', '、'];

    /// <summary>
    /// 尝试解析周次描述为区间列表。空串 / 非法片段（越界、格式错误）均返回 false。
    /// </summary>
    public static bool TryParse(string? text, out List<(int Start, int End)> ranges)
    {
        ranges = [];
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var cleaned = Regex.Replace(text, @"[\s第周]+", string.Empty);
        var segments = cleaned.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length == 0)
        {
            return false;
        }

        foreach (var segment in segments)
        {
            var parts = segment.Split(['-', '~', '～']);
            if (parts.Length == 1)
            {
                if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var week)
                    || week < 1 || week > 30)
                {
                    return false;
                }

                ranges.Add((week, week));
            }
            else if (parts.Length == 2)
            {
                if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var start)
                    || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var end)
                    || start < 1 || end > 30 || start > end)
                {
                    return false;
                }

                ranges.Add((start, end));
            }
            else
            {
                return false;
            }
        }

        return ranges.Count > 0;
    }

    /// <summary>
    /// 判断两个周次描述是否存在交集。任一描述无法解析时保守视为重叠（返回 true）。
    /// </summary>
    public static bool Overlaps(string? a, string? b)
    {
        if (!TryParse(a, out var rangesA) || !TryParse(b, out var rangesB))
        {
            return true;
        }

        foreach (var x in rangesA)
        {
            foreach (var y in rangesB)
            {
                if (x.Start <= y.End && y.Start <= x.End)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
