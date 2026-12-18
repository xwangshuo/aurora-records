using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Courses;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>课程管理服务。</summary>
public sealed class CourseService(ICourseRepository courses)
{
    public async Task<PagedResult<CourseDto>> GetPagedAsync(int page, int pageSize, string? keyword)
    {
        var (total, items) = await courses.GetPagedAsync(keyword?.Trim(), page, pageSize);
        return PagedResult<CourseDto>.Of(total, items.Select(ToDto).ToList());
    }

    public async Task<List<CourseDto>> GetAllAsync()
    {
        var items = await courses.GetAllAsync();
        return items.Select(ToDto).ToList();
    }

    public async Task<string> CreateAsync(CreateCourseRequest request)
    {
        var name = request.CourseName.Trim();
        var courseId = request.CourseID?.Trim();

        if (string.IsNullOrEmpty(courseId))
        {
            courseId = IdHelper.NextSerial(await courses.GetMaxIdAsync(), 8);
        }
        else if (!IdHelper.IsFixedLengthDigits(courseId, 8))
        {
            throw new BusinessException("课程编号必须为 8 位数字。");
        }

        if (await courses.ExistsAsync(courseId))
        {
            throw new BusinessException($"课程编号「{courseId}」已存在。");
        }

        await courses.AddAsync(new Course
        {
            CourseID = courseId,
            CourseName = name,
            Hours = request.Hours,
            Credit = request.Credit,
            Capacity = request.Capacity,
        });
        return courseId;
    }

    public async Task UpdateAsync(string courseId, UpdateCourseRequest request)
    {
        var course = await courses.GetByIdAsync(courseId)
            ?? throw new BusinessException("课程不存在。");

        course.CourseName = request.CourseName.Trim();
        course.Hours = request.Hours;
        course.Credit = request.Credit;
        course.Capacity = request.Capacity;
        await courses.UpdateAsync(course);
    }

    public async Task DeleteAsync(string courseId)
    {
        if (!await courses.ExistsAsync(courseId))
        {
            throw new BusinessException("课程不存在。");
        }

        if (await courses.HasMarksAsync(courseId))
        {
            throw new BusinessException("该课程已有选课记录，无法删除。");
        }

        await courses.DeleteAsync(courseId);
    }

    private static CourseDto ToDto(Course course) => new()
    {
        CourseID = course.CourseID,
        CourseName = course.CourseName,
        Hours = course.Hours,
        Credit = course.Credit,
        Capacity = course.Capacity,
    };
}