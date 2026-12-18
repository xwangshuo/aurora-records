using StudentScore.Domain.Common;

namespace StudentScore.Domain.Tests;

/// <summary>
/// GPA 计算器单元测试：覆盖加权平均分、加权平均绩点、总学分与已获学分的计算口径。
/// 采用 AAA（Arrange-Act-Assert）结构。
/// </summary>
public class GpaCalculatorTests
{
    [Fact]
    public void Calculate_只统计已出分课程的加权平均()
    {
        // Arrange：3 门课，其中 1 门未出分
        var courses = new[]
        {
            new CourseScore(95, 3m),
            new CourseScore(75, 4m),
            new CourseScore(null, 2m),
        };

        // Act
        var result = GpaCalculator.Calculate(courses);

        // Assert
        Assert.Equal(3, result.TotalCourses);
        Assert.Equal(2, result.GradedCourses);
        Assert.Equal(9m, result.TotalCredit);
        Assert.Equal(7m, result.EarnedCredit);
        Assert.Equal(85m, result.AverageScore); // (95+75)/2
        // 绩点：95→4.5，75→2.5；加权 (4.5*3 + 2.5*4)/7 = 23.5/7 = 3.36
        Assert.Equal(3.36m, result.AverageGradePoint);
    }

    [Fact]
    public void Calculate_不及格课程记零绩点且不计入已获学分()
    {
        var courses = new[]
        {
            new CourseScore(55, 3m),
            new CourseScore(85, 2m),
        };

        var result = GpaCalculator.Calculate(courses);

        Assert.Equal(5m, result.TotalCredit);
        Assert.Equal(2m, result.EarnedCredit);
        Assert.Equal(70m, result.AverageScore);
        // (0*3 + 3.5*2)/5 = 1.4
        Assert.Equal(1.4m, result.AverageGradePoint);
    }

    [Fact]
    public void Calculate_空集合返回全零()
    {
        var result = GpaCalculator.Calculate([]);

        Assert.Equal(0, result.TotalCourses);
        Assert.Equal(0, result.GradedCourses);
        Assert.Equal(0m, result.TotalCredit);
        Assert.Equal(0m, result.EarnedCredit);
        Assert.Equal(0m, result.AverageScore);
        Assert.Equal(0m, result.AverageGradePoint);
    }

    [Fact]
    public void Calculate_全部未出分时平均分与绩点为零()
    {
        var courses = new[]
        {
            new CourseScore(null, 3m),
            new CourseScore(null, 4m),
        };

        var result = GpaCalculator.Calculate(courses);

        Assert.Equal(7m, result.TotalCredit);
        Assert.Equal(0m, result.EarnedCredit);
        Assert.Equal(0m, result.AverageScore);
        Assert.Equal(0m, result.AverageGradePoint);
    }

    [Fact]
    public void Calculate_平均分四舍五入保留两位小数()
    {
        var courses = new[]
        {
            new CourseScore(90, 1m),
            new CourseScore(81, 1m),
            new CourseScore(70, 1m),
        };

        var result = GpaCalculator.Calculate(courses);

        Assert.Equal(80.33m, result.AverageScore); // 241/3 = 80.333...
    }

    [Fact]
    public void Calculate_学分为零时绩点为零避免除零异常()
    {
        var courses = new[]
        {
            new CourseScore(90, 0m),
        };

        var result = GpaCalculator.Calculate(courses);

        Assert.Equal(0m, result.AverageGradePoint);
    }
}