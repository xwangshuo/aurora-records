using StudentScore.Domain.Common;

namespace StudentScore.Domain.Tests;

/// <summary>
/// 密码哈希器单元测试：校验 PBKDF2 存储格式、正确/错误密码校验、盐随机性、非法格式与篡改处理。
/// </summary>
public class PasswordHasherTests
{
    private const string PlainPassword = "2026001@123";

    [Fact]
    public void Hash_结果为PBKDF2格式且不等于明文()
    {
        var stored = PasswordHasher.Hash(PlainPassword);

        Assert.StartsWith("PBKDF2$", stored);
        Assert.NotEqual(PlainPassword, stored);
    }

    [Fact]
    public void Verify_正确密码_通过()
    {
        var stored = PasswordHasher.Hash(PlainPassword);

        Assert.True(PasswordHasher.Verify(stored, PlainPassword));
    }

    [Fact]
    public void Verify_错误密码_不通过()
    {
        var stored = PasswordHasher.Hash(PlainPassword);

        Assert.False(PasswordHasher.Verify(stored, "wrong-password"));
    }

    [Fact]
    public void Hash_两次生成盐不同_但均能校验通过()
    {
        var first = PasswordHasher.Hash(PlainPassword);
        var second = PasswordHasher.Hash(PlainPassword);

        Assert.NotEqual(first, second);
        Assert.True(PasswordHasher.Verify(first, PlainPassword));
        Assert.True(PasswordHasher.Verify(second, PlainPassword));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("PBKDF2")]
    [InlineData("PBKDF2$100000$notbase64$notbase64")]
    [InlineData("MD5$100000$c2FsdA==$aGFzaA==")]
    public void Verify_非法格式或空串_返回false且不抛异常(string? stored)
    {
        Assert.False(PasswordHasher.Verify(stored, PlainPassword));
    }

    [Fact]
    public void Verify_哈希被篡改_不通过()
    {
        var stored = PasswordHasher.Hash(PlainPassword);
        var tampered = stored[..^1] + (stored[^1] == 'A' ? 'B' : 'A');

        Assert.False(PasswordHasher.Verify(tampered, PlainPassword));
    }
}
