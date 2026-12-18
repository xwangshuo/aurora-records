using StudentScore.Application.Common;

namespace StudentScore.Application.Tests;

/// <summary>分页参数单元测试：非法页码与条数被纠正，避免 SQL OFFSET 异常。</summary>
public class PageQueryTests
{
    [Fact]
    public void Default_页码1每页10条()
    {
        var query = new PageQuery();

        Assert.Equal(1, query.Page);
        Assert.Equal(10, query.PageSize);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(3, 3)]
    public void Page_小于1时纠正为1(int input, int expected)
    {
        var query = new PageQuery { Page = input };

        Assert.Equal(expected, query.Page);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(101, 10)]
    [InlineData(-1, 10)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    public void PageSize_越界时回退默认值(int input, int expected)
    {
        var query = new PageQuery { PageSize = input };

        Assert.Equal(expected, query.PageSize);
    }
}