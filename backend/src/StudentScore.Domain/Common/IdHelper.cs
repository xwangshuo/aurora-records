using System.Text.RegularExpressions;

namespace StudentScore.Domain.Common;

/// <summary>
/// 主键生成器：
/// 1. 用户主键采用“类雪花”算法生成 64 位整数（时间戳 + 原子自增序列）；
/// 2. 专业/课程编号采用“前缀 + 定长数字流水号”的字符串规则。
/// </summary>
public static partial class IdHelper
{
    private static readonly long EpochTicks = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
    private static long _lastId;

    /// <summary>生成用户主键（bigint）。</summary>
    public static long NextUserId()
    {
        // 以 0.1 毫秒为刻度左移 8 位留出序列空间，同一刻度内用 CAS 自增避免重复。
        var timestamp = (DateTime.UtcNow.Ticks - EpochTicks) / 100;
        long current;
        long next;
        do
        {
            current = Volatile.Read(ref _lastId);
            next = Math.Max(timestamp << 8, current + 1);
        }
        while (Interlocked.CompareExchange(ref _lastId, next, current) != current);

        return next;
    }

    /// <summary>在给定最大编号基础上生成下一个定长流水号，例如 1001 → 1002。</summary>
    public static string NextSerial(string? maxId, int length)
    {
        var current = 0;
        if (!string.IsNullOrWhiteSpace(maxId) && int.TryParse(maxId.Trim(), out var parsed))
        {
            current = parsed;
        }

        return (current + 1).ToString().PadLeft(length, '0');
    }

    /// <summary>校验编号是否由指定长度的数字组成。</summary>
    public static bool IsFixedLengthDigits(string? value, int length) =>
        !string.IsNullOrWhiteSpace(value) && Regex.IsMatch(value, $"^\\d{{{length}}}$");
}