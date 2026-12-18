using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Training;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>
/// 培养计划维护：MajorCourse 表保存“某专业应修哪些课程”，加入课程时同步为该专业
/// 全部学生批量建立 Mark 记录（成绩为 NULL，表示“应修但未出分”）。
/// </summary>
public sealed class TrainingPlanService(
    IMajorRepository majors,
    ICourseRepository courses,
    IMarkRepository marks,
    IMajorPlanRepository plans,
    IUnitOfWork unitOfWork)
{
    public async Task<List<TrainingPlanCourseDto>> GetCoursesAsync(string majorId)
    {
        await EnsureMajorAsync(majorId);
        var rows = await plans.GetCoursesAsync(majorId);

        return rows.Select(row => new TrainingPlanCourseDto
        {
            CourseID = row.CourseID,
            CourseName = row.CourseName,
            Hours = row.Hours,
            Credit = row.Credit,
            StudentCount = row.StudentCount,
        }).ToList();
    }

    public async Task<int> AddCoursesAsync(AddTrainingCourseRequest request)
    {
        await EnsureMajorAsync(request.MajorID);

        var courseIds = request.CourseIDs
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct()
            .ToList();

        if (courseIds.Count == 0)
        {
            throw new BusinessException("请至少选择一门课程。");
        }

        foreach (var courseId in courseIds)
        {
            if (!await courses.ExistsAsync(courseId))
            {
                throw new BusinessException($"课程「{courseId}」不存在。");
            }
        }

        var addedMarks = 0;
        await unitOfWork.BeginTransactionAsync();
        try
        {
            foreach (var courseId in courseIds)
            {
                if (!await plans.ExistsAsync(request.MajorID, courseId))
                {
                    await plans.AddAsync(request.MajorID, courseId);
                }

                addedMarks += await marks.AddMissingForMajorAsync(request.MajorID, courseId);
            }

            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }

        return addedMarks;
    }

    public async Task<int> RemoveCourseAsync(string majorId, string courseId)
    {
        await EnsureMajorAsync(majorId);

        if (!await courses.ExistsAsync(courseId))
        {
            throw new BusinessException("课程不存在。");
        }

        if (!await plans.ExistsAsync(majorId, courseId))
        {
            throw new BusinessException("该课程不在该专业的培养计划中。");
        }

        var planStudents = await marks.GetStudentsByMajorCourseAsync(majorId, courseId);
        if (planStudents.Any(row => row.Mark.HasValue))
        {
            throw new BusinessException("该课程已有学生成绩记录，无法从培养计划中移除。");
        }

        await unitOfWork.BeginTransactionAsync();
        try
        {
            await plans.RemoveAsync(majorId, courseId);
            var deleted = await marks.DeleteNoScoreAsync(majorId, courseId);
            await unitOfWork.CommitAsync();
            return deleted;
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }

    public async Task<List<TrainingPlanStudentDto>> GetStudentsAsync(string majorId, string courseId)
    {
        await EnsureMajorAsync(majorId);

        if (!await courses.ExistsAsync(courseId))
        {
            throw new BusinessException("课程不存在。");
        }

        var rows = await marks.GetStudentsByMajorCourseAsync(majorId, courseId);
        return rows.Select(row => new TrainingPlanStudentDto
        {
            Sno = row.Sno,
            Name = row.Name,
            Gender = row.Gender,
            MajorName = row.MajorName,
            Mark = row.Mark,
        }).ToList();
    }

    private async Task EnsureMajorAsync(string majorId)
    {
        if (string.IsNullOrWhiteSpace(majorId) || !await majors.ExistsAsync(majorId))
        {
            throw new BusinessException("专业不存在。");
        }
    }
}