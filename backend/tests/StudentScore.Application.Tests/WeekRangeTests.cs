using StudentScore.Application.Common;

namespace StudentScore.Application.Tests;

/// <summary>周次区间解析与重叠判断单元测试。</summary>
public class WeekRangeTests
{
    [Fact]
    public void Parse_SingleRange_ParsesStartEnd()
    {
        Assert.True(WeekRange.TryParse("1-16", out var ranges));
        Assert.Single(ranges);
        Assert.Equal((1, 16), ranges[0]);
    }

    [Fact]
    public void Parse_MultiRange_ParsesAllSegments()
    {
        Assert.True(WeekRange.TryParse("3-5, 8-10", out var ranges));
        Assert.Equal(2, ranges.Count);
        Assert.Equal((3, 5), ranges[0]);
        Assert.Equal((8, 10), ranges[1]);
    }

    [Fact]
    public void Parse_SingleWeek_ParsesSinglePoint()
    {
        Assert.True(WeekRange.TryParse("6", out var ranges));
        Assert.Single(ranges);
        Assert.Equal((6, 6), ranges[0]);
    }

    [Fact]
    public void Parse_WithPrefixAndSuffix_RemovesWeekMarks()
    {
        Assert.True(WeekRange.TryParse("第6周", out var single));
        Assert.Equal((6, 6), single[0]);

        Assert.True(WeekRange.TryParse("1-16周", out var range));
        Assert.Equal((1, 16), range[0]);

        Assert.True(WeekRange.TryParse("2、4、6", out var mixed));
        Assert.Equal(3, mixed.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("0-5")]
    [InlineData("30-31")]
    [InlineData("5-3")]
    [InlineData("a-b")]
    public void Parse_Invalid_ReturnsFalse(string text)
    {
        Assert.False(WeekRange.TryParse(text, out _));
    }

    [Fact]
    public void Overlaps_NonOverlappingRanges_ReturnsFalse()
    {
        Assert.False(WeekRange.Overlaps("1-5", "6-10"));
    }

    [Fact]
    public void Overlaps_IntersectingRanges_ReturnsTrue()
    {
        Assert.True(WeekRange.Overlaps("1-5", "4-8"));
        Assert.True(WeekRange.Overlaps("6", "6"));
    }

    [Fact]
    public void Overlaps_EitherUnparseable_ConservativeTrue()
    {
        Assert.True(WeekRange.Overlaps("abc", "1-16"));
        Assert.True(WeekRange.Overlaps("1-16", null));
        Assert.True(WeekRange.Overlaps(null, "xyz"));
    }
}
