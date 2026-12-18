using System.Security.Cryptography;
using System.Text;

namespace StudentScore.Domain.Common;

/// <summary>
/// 密码 PBKDF2 加盐哈希（HMACSHA256）。
/// 存储格式：<c>PBKDF2$&lt;迭代次数&gt;$&lt;盐Base64&gt;$&lt;哈希Base64&gt;</c>，
/// 盐 16 字节、哈希 32 字节、迭代 100_000 次；校验使用常量时间比对，避免时序侧信道。
/// </summary>
public static class PasswordHasher
{
    /// <summary>哈希迭代次数。</summary>
    private const int Iterations = 100_000;

    /// <summary>随机盐长度（字节）。</summary>
    private const int SaltSize = 16;

    /// <summary>派生哈希长度（字节）。</summary>
    private const int HashSize = 32;

    /// <summary>存储格式前缀，与数据库脚本/初始化数据保持一致。</summary>
    private const string AlgorithmPrefix = "PBKDF2";

    /// <summary>对明文密码加盐哈希，返回可入库的字符串格式。</summary>
    public static string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return $"{AlgorithmPrefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>
    /// 校验明文密码与已存哈希是否匹配。格式非法、哈希为空或被篡改时返回 false，不抛异常。
    /// </summary>
    public static bool Verify(string? stored, string password)
    {
        if (string.IsNullOrWhiteSpace(stored) || password is null)
        {
            return false;
        }

        var parts = stored.Split('$');
        if (parts.Length != 4)
        {
            return false;
        }

        if (!string.Equals(parts[0], AlgorithmPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(parts[1], out var iterations) || iterations <= 0)
        {
            return false;
        }

        byte[] salt;
        byte[] expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length != SaltSize || expected.Length != HashSize)
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
