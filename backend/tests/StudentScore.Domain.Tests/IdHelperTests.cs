using StudentScore.Domain.Common;

namespace StudentScore.Domain.Tests;

/// <summary>
/// 主键生成器单元测试：流水号递增、定长补零、编号格式校验。
/// </summary>
public class IdHelperTests
{
    [Theory]
    [InlineData("1001", 4, "1002")]
    [InlineData("1009", 4, "1010")]
    [InlineData("0007", 4, "0008")]
    [InlineData(null, 4, "0001")]
    [InlineData("", 4, "0001")]
    public void NextSerial_在最大编号基础上加一并补零(string? maxId, int length, string expected)
    {
        Assert.Equal(expected, IdHelper.NextSerial(maxId, length));
    }

    [Fact]
    public void NextSerial_非数字输入从头开始()
    {
        Assert.Equal("0001", IdHelper.NextSerial("ABCD", 4));
    }

    [Theory]
    [InlineData("1001", 4, true)]
    [InlineData("0001", 4, true)]
    [InlineData("10011", 4, false)]
    [InlineData("10a1", 4, false)]
    [InlineData(null, 4, false)]
    [InlineData("", 4, false)]
    public void IsFixedLengthDigits_校验定长数字(string? value, int length, bool expected)
    {
        Assert.Equal(expected, IdHelper.IsFixedLengthDigits(value, length));
    }

    [Fact]
    public void NextUserId_连续调用不重复且为正数()
    {
        var first = IdHelper.NextUserId();
        var second = IdHelper.NextUserId();

        Assert.True(first > 0);
        Assert.True(second > first);
    }

    [Fact]
    public void NextUserId_生成值在JS安全整数范围内()
    {
        // 前端以 number 接收 userId，超过 2^53-1 会丢失精度
        var id = IdHelper.NextUserId();
        Assert.True(id < 9_007_199_254_740_991L);
    }
}