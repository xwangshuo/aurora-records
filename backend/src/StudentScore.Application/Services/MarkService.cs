using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>
/// 教师端成绩录入服务。
/// 数据范围：管理员可管理全部课程；教师仅可管理本人任课课程（CourseTeacher）。
/// 成绩流程：草稿（Draft，可录入/修改）→ 待审核（Submitted，教师不可改）→ 已锁定（Locked，学生端可见，任何角色不可直接改）。
/// </summary>
public sealed class MarkService(
    ICourseRepository courses,
    IMarkRepository marks,
    ICourseTeacherRepository courseTeachers,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    IScoreNotificationPublisher notifier)
{
    public async Task<List<MarkCourseDto>> GetCourseProgressAsync()
    {
        var scope = await CourseAccess.GetScopedCourseIdsAsync(courseTeachers, currentUser);
        var rows = await marks.GetCourseProgressAsync();
        if (scope is not null)
        {
            var allowed = scope.ToHashSet(StringComparer.OrdinalIgnoreCase);
            rows = rows.Where(row => allowed.Contains(row.CourseID)).ToList();
        }

        var allCourses = (await courses.GetAllAsync()).ToDictionary(c => c.CourseID, StringComparer.OrdinalIgnoreCase);
        return rows.Select(row =>
        {
            allCourses.TryGetValue(row.CourseID, out var course);
            var status = GradeStatuses.Normalize(course?.GradeStatus);
            return new MarkCourseDto
            {
                CourseID = row.CourseID,
                CourseName = row.CourseName,
                TotalCount = row.TotalCount,
                GradedCount = row.GradedCount,
                GradeStatus = status,
                GradeStatusLabel = GradeStatuses.ToLabel(status),
            };
        }).ToList();
    }

    public async Task<List<MarkEntryDto>> GetStudentsAsync(string courseId)
    {
        await LoadCourseAndEnsureManageAsync(courseId);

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

    /// <summary>批量保存某门课程的成绩（草稿）。任课教师仅草稿状态可保存；管理员不能直接改已锁定成绩。</summary>
    public async Task<int> SaveAsync(SaveMarksRequest request)
    {
        var course = await LoadCourseAndEnsureManageAsync(request.CourseID);
        EnsureCanSave(course);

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

        // 注意：保存草稿不向学生推送出分通知；只有管理员审核通过（锁定）后才发布成绩并通知学生。
        return items.Count;
    }

    /// <summary>提交审核：任课教师或管理员将草稿成绩提交教务审核，提交后教师不可再修改。</summary>
    public async Task<GradeStatusResultDto> SubmitAsync(string courseId)
    {
        var course = await LoadCourseAndEnsureManageAsync(courseId);
        var status = GradeStatuses.Normalize(course.GradeStatus);
        if (status == GradeStatuses.Submitted)
        {
            throw new BusinessException("成绩已提交审核，请等待教务审核，无需重复提交。");
        }

        if (status == GradeStatuses.Locked)
        {
            throw new BusinessException("成绩已锁定，如需修改请先由管理员退回重审。");
        }

        var rows = await marks.GetStudentsByCourseAsync(course.CourseID);
        if (!rows.Any(row => row.Mark.HasValue))
        {
            throw new BusinessException("请先录入至少一名学生的成绩后再提交审核。");
        }

        await courses.UpdateGradeStatusAsync(course.CourseID, GradeStatuses.Submitted);
        return BuildResult(course.CourseID, GradeStatuses.Submitted);
    }

    /// <summary>审核通过：仅管理员；待审核 → 已锁定，并向该课程已出分学生发布成绩通知。</summary>
    public async Task<GradeStatusResultDto> ApproveAsync(string courseId)
    {
        EnsureAdmin();
        var course = await LoadCourseAsync(courseId);
        var status = GradeStatuses.Normalize(course.GradeStatus);
        if (status != GradeStatuses.Submitted)
        {
            throw new BusinessException("仅「待审核」状态的课程可以审核通过。");
        }

        await courses.UpdateGradeStatusAsync(course.CourseID, GradeStatuses.Locked);

        var rows = await marks.GetStudentsByCourseAsync(course.CourseID);
        var gradedSnos = rows.Where(row => row.Mark.HasValue).Select(row => row.Sno).ToList();
        if (gradedSnos.Count > 0)
        {
            await notifier.PublishScoresAsync(course.CourseID, course.CourseName, gradedSnos);
        }

        return BuildResult(course.CourseID, GradeStatuses.Locked);
    }

    /// <summary>退回重审：仅管理员；待审核 → 草稿（退回教师修改），已锁定 → 草稿（解锁退回）。</summary>
    public async Task<GradeStatusResultDto> RejectAsync(string courseId)
    {
        EnsureAdmin();
        var course = await LoadCourseAsync(courseId);
        var status = GradeStatuses.Normalize(course.GradeStatus);
        if (status == GradeStatuses.Draft)
        {
            throw new BusinessException("当前成绩为草稿状态，无需退回。");
        }

        await courses.UpdateGradeStatusAsync(course.CourseID, GradeStatuses.Draft);
        return BuildResult(course.CourseID, GradeStatuses.Draft);
    }

    private async Task<Domain.Entities.Course> LoadCourseAndEnsureManageAsync(string courseId)
    {
        var course = await LoadCourseAsync(courseId);
        await CourseAccess.EnsureCanManageAsync(courseTeachers, currentUser, course.CourseID);
        return course;
    }

    private async Task<Domain.Entities.Course> LoadCourseAsync(string courseId)
    {
        var id = (courseId ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(id))
        {
            throw new BusinessException("请选择课程。", 400);
        }

        return await courses.GetByIdAsync(id) ?? throw new BusinessException("课程不存在。");
    }

    private void EnsureCanSave(Domain.Entities.Course course)
    {
        var status = GradeStatuses.Normalize(course.GradeStatus);
        if (status == GradeStatuses.Locked)
        {
            throw new BusinessException(CourseAccess.IsAdmin(currentUser)
                ? "成绩已锁定，不能直接修改；如需调整请先执行「退回重审」（解锁）。"
                : "成绩已锁定，不能修改；如需调整请联系教务处退回重审。");
        }

        if (status == GradeStatuses.Submitted && !CourseAccess.IsAdmin(currentUser))
        {
            throw new BusinessException("成绩已提交审核，等待教务审核期间不能修改。");
        }
    }

    private void EnsureAdmin()
    {
        if (!CourseAccess.IsAdmin(currentUser))
        {
            throw new BusinessException("仅教务管理员可以审核或退回成绩。", 403);
        }
    }

    private static GradeStatusResultDto BuildResult(string courseId, string status) => new()
    {
        CourseID = courseId,
        GradeStatus = status,
        GradeStatusLabel = GradeStatuses.ToLabel(status),
    };
}