using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Courses;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>课程管理服务：课程基本信息、容量、成绩流程状态与任课教师（CourseTeacher）。</summary>
public sealed class CourseService(
    ICourseRepository courses,
    ICourseTeacherRepository courseTeachers,
    IUserRepository users)
{
    public async Task<PagedResult<CourseDto>> GetPagedAsync(int page, int pageSize, string? keyword)
    {
        var (total, items) = await courses.GetPagedAsync(keyword?.Trim(), page, pageSize);
        var teacherMap = await GetTeacherMapAsync();
        return PagedResult<CourseDto>.Of(total, items.Select(course => ToDto(course, teacherMap)).ToList());
    }

    public async Task<List<CourseDto>> GetAllAsync()
    {
        var items = await courses.GetAllAsync();
        var teacherMap = await GetTeacherMapAsync();
        return items.Select(course => ToDto(course, teacherMap)).ToList();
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

        var teacherIds = request.TeacherIds is null ? null : await ValidateTeacherIdsAsync(request.TeacherIds);

        await courses.AddAsync(new Course
        {
            CourseID = courseId,
            CourseName = name,
            Hours = request.Hours,
            Credit = request.Credit,
            Capacity = request.Capacity,
            GradeStatus = GradeStatuses.Draft,
        });

        if (teacherIds is not null)
        {
            await courseTeachers.ReplaceAsync(courseId, teacherIds);
        }

        return courseId;
    }

    public async Task UpdateAsync(string courseId, UpdateCourseRequest request)
    {
        var course = await courses.GetByIdAsync(courseId)
            ?? throw new BusinessException("课程不存在。");

        var teacherIds = request.TeacherIds is null ? null : await ValidateTeacherIdsAsync(request.TeacherIds);

        course.CourseName = request.CourseName.Trim();
        course.Hours = request.Hours;
        course.Credit = request.Credit;
        course.Capacity = request.Capacity;
        await courses.UpdateAsync(course);

        if (teacherIds is not null)
        {
            await courseTeachers.ReplaceAsync(courseId, teacherIds);
        }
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

        await courseTeachers.DeleteByCourseAsync(courseId);
        await courses.DeleteAsync(courseId);
    }

    /// <summary>校验任课教师用户：必须存在且具有教师角色；返回去重后的用户编号列表。</summary>
    private async Task<List<long>> ValidateTeacherIdsAsync(IEnumerable<long> teacherIds)
    {
        var result = new List<long>();
        foreach (var id in teacherIds.Distinct())
        {
            var user = await users.GetByIdAsync(id);
            var roleName = user is null ? null : await users.GetRoleNameAsync(id);
            if (user is null || roleName != RoleNames.Teacher)
            {
                throw new BusinessException("所选任课教师不存在或不是教师账号。");
            }

            result.Add(id);
        }

        return result;
    }

    private async Task<ILookup<string, CourseTeacherDto>> GetTeacherMapAsync()
    {
        var rows = await courseTeachers.GetAllWithUserAsync();
        return rows
            .Select(row => (row.CourseID, Dto: new CourseTeacherDto
            {
                UserID = row.UserID,
                LoginName = row.LoginName,
                Name = row.Name,
            }))
            .ToLookup(x => x.CourseID, x => x.Dto, StringComparer.OrdinalIgnoreCase);
    }

    private static CourseDto ToDto(Course course, ILookup<string, CourseTeacherDto> teacherMap) => new()
    {
        CourseID = course.CourseID,
        CourseName = course.CourseName,
        Hours = course.Hours,
        Credit = course.Credit,
        Capacity = course.Capacity,
        GradeStatus = GradeStatuses.Normalize(course.GradeStatus),
        Teachers = teacherMap[course.CourseID].ToList(),
    };
}