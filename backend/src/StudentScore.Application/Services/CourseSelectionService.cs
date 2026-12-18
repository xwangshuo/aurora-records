using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Selections;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>学生选课服务：在培养计划之外自主加选/退选课程。</summary>
public sealed class CourseSelectionService(
    ICurrentUser currentUser,
    ICourseRepository courses,
    IMarkRepository marks)
{
    public async Task<List<MySelectionDto>> GetMySelectionsAsync()
    {
        var sno = RequireSno();
        var rows = await marks.GetByStudentAsync(sno);

        return rows.Select(row => new MySelectionDto
        {
            CourseID = row.CourseID,
            CourseName = row.CourseName,
            Hours = row.Hours,
            Credit = row.Credit,
            Mark = row.Mark,
            HasMark = row.HasMark,
            InPlan = row.InPlan,
        }).ToList();
    }

    public async Task<List<AvailableCourseDto>> GetAvailableCoursesAsync()
    {
        var sno = RequireSno();
        var rows = await marks.GetAvailableCoursesAsync(sno);

        return rows.Select(row => new AvailableCourseDto
        {
            CourseID = row.CourseID,
            CourseName = row.CourseName,
            Hours = row.Hours,
            Credit = row.Credit,
            InPlan = row.InPlan,
        }).ToList();
    }

    public async Task SelectAsync(SelectCourseRequest request)
    {
        var sno = RequireSno();

        if (!await courses.ExistsAsync(request.CourseID))
        {
            throw new BusinessException("课程不存在。");
        }

        if (await marks.ExistsAsync(sno, request.CourseID))
        {
            throw new BusinessException("该课程已选修，请勿重复选课。");
        }

        await marks.AddAsync(sno, request.CourseID);
    }

    public async Task DropAsync(string courseId)
    {
        var sno = RequireSno();

        if (!await marks.ExistsAsync(sno, courseId))
        {
            throw new BusinessException("未选修该课程。");
        }

        var score = await marks.GetScoreAsync(sno, courseId);
        if (score.HasValue)
        {
            throw new BusinessException("该课程已录入成绩，不能退选。");
        }

        await marks.DeleteAsync(sno, courseId);
    }

    private string RequireSno() =>
        currentUser.Sno ?? throw new BusinessException("仅学生账号可以进行选课操作。", 403);
}