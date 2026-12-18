using System.Collections.Concurrent;

namespace StudentScore.Application.Services;

/// <summary>
/// 登录失败节流（进程内）：同一登录名 10 分钟内连续失败 5 次后锁定 10 分钟，成功后清零。
/// 用于抵御针对单个账号的口令暴力枚举；服务重启后计数清零。
/// </summary>
public sealed class LoginAttemptLimiter
{
    public const int MaxFailures = 5;

    public static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(10);

    private sealed class Entry
    {
        public int Failures;
        public DateTime FirstFailureUtc;
        public DateTime LockedUntilUtc;
    }

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<DateTime> _clock;

    public LoginAttemptLimiter() : this(() => DateTime.UtcNow)
    {
    }

    /// <summary>可注入时钟（单元测试用）。</summary>
    public LoginAttemptLimiter(Func<DateTime> clock)
    {
        _clock = clock;
    }

    /// <summary>该登录名当前是否处于锁定期；是则返回剩余秒数。</summary>
    public bool IsLocked(string loginName, out int retryAfterSeconds)
    {
        retryAfterSeconds = 0;
        if (!_entries.TryGetValue(loginName, out var entry)) return false;

        lock (entry)
        {
            var now = _clock();
            if (entry.LockedUntilUtc > now)
            {
                retryAfterSeconds = (int)Math.Ceiling((entry.LockedUntilUtc - now).TotalSeconds);
                return true;
            }

            if (entry.LockedUntilUtc != default && entry.LockedUntilUtc <= now)
            {
                // 锁定期已过：清零重新计数。
                entry.Failures = 0;
                entry.LockedUntilUtc = default;
                entry.FirstFailureUtc = default;
            }

            return false;
        }
    }

    /// <summary>记录一次登录失败；达到阈值时进入锁定期。</summary>
    public void RecordFailure(string loginName)
    {
        var entry = _entries.GetOrAdd(loginName, _ => new Entry());
        lock (entry)
        {
            var now = _clock();
            if (entry.FirstFailureUtc == default || now - entry.FirstFailureUtc > FailureWindow)
            {
                entry.Failures = 0;
                entry.FirstFailureUtc = now;
            }

            entry.Failures++;
            if (entry.Failures >= MaxFailures)
            {
                entry.LockedUntilUtc = now + LockDuration;
            }
        }
    }

    /// <summary>登录成功后清除该登录名的失败计数。</summary>
    public void Reset(string loginName)
    {
        _entries.TryRemove(loginName, out _);
    }
}