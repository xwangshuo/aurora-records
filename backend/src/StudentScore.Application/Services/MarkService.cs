using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>教师端成绩录入服务。</summary>
public sealed class MarkService(
    ICourseRepository courses,
    IMarkRepository marks,
    IUnitOfWork unitOfWork,
    IScoreNotificationPublisher notifier)
{
    public async Task<List<MarkCourseDto>> GetCourseProgressAsync()
    {
        var rows = await marks.GetCourseProgressAsync();
        return rows.Select(row => new MarkCourseDto
        {
            CourseID = row.CourseID,
            CourseName = row.CourseName,
            TotalCount = row.TotalCount,
            GradedCount = row.GradedCount,
        }).ToList();
    }

    public async Task<List<MarkEntryDto>> GetStudentsAsync(string courseId)
    {
        if (!await courses.ExistsAsync(courseId))
        {
            throw new BusinessException("课程不存在。");
        }

        var rows = await marks.GetStudentsByCourseAsync(courseId);
        return rows.Select(row => new MarkEntryDto
        {
            Sno = row.Sno,
            Name = row.Name,
            Gender = row.Gender,
            MajorName = row.MajorName,
            Mark = row.Mark,
        }).ToList();
    }

    /// <summary>批量保存某门课程的全部成绩；保存成功后通过 SignalR 向学生推送提醒。</summary>
    public async Task<int> SaveAsync(SaveMarksRequest request)
    {
        var course = await courses.GetByIdAsync(request.CourseID)
            ?? throw new BusinessException("课程不存在。");

        var enrolled = (await marks.GetStudentsByCourseAsync(course.CourseID))
            .ToDictionary(row => row.Sno, row => row.Name);

        var items = new List<SaveMarkItem>(request.Items.Count);
        var seen = new HashSet<string>();

        foreach (var item in request.Items)
        {
            var sno = item.Sno.Trim();
            if (!seen.Add(sno))
            {
                throw new BusinessException($"学生「{sno}」的成绩重复提交。");
            }

            if (!enrolled.TryGetValue(sno, out var name))
            {
                throw new BusinessException($"学生「{sno}」未选修该课程。");
            }

            if (item.Mark.HasValue && !GradeRules.IsValidScore(item.Mark.Value))
            {
                throw new BusinessException($"学生「{name}」的成绩必须在 0 到 100 之间。");
            }

            items.Add(new SaveMarkItem { Sno = sno, Mark = item.Mark });
        }

        await unitOfWork.BeginTransactionAsync();
        try
        {
            foreach (var item in items)
            {
                await marks.UpdateScoreAsync(item.Sno, course.CourseID, item.Mark);
            }

            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }

        await notifier.PublishScoresAsync(
            course.CourseID,
            course.CourseName,
            items.Where(item => item.Mark.HasValue).Select(item => item.Sno).ToList());

        return items.Count;
    }
}