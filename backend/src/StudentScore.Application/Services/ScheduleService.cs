using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Schedules;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>
/// 课程时间表服务：学生看本人已选课程，教师看本人任课课程，管理员看全校课表；
/// 排课维护按课程整体覆盖（仅管理员），校验星期、节次、教室与周次。
/// </summary>
public sealed class ScheduleService(
    ICurrentUser currentUser,
    ICourseRepository courses,
    ICourseTeacherRepository courseTeachers,
    ICourseScheduleRepository schedules,
    IMarkRepository marks,
    IUnitOfWork unitOfWork)
{
    private const int MaxSlotsPerCourse = 12;

    public async Task<TimetableDto> GetTimetableAsync()
    {
        var role = currentUser.RoleName;
        var allCourses = await courses.GetAllAsync();
        var byId = allCourses.ToDictionary(course => course.CourseID);

        IEnumerable<string> courseIds;
        if (role == RoleNames.Student)
        {
            var sno = currentUser.Sno
                ?? throw new BusinessException("学生账号未关联学号，无法读取课表。", 403);
            var rows = await marks.GetByStudentAsync(sno);
            courseIds = rows.Select(row => row.CourseID);
        }
        else if (role == RoleNames.Admin)
        {
            courseIds = allCourses.Select(course => course.CourseID);
        }
        else
        {
            // 教师仅返回本人任课课程的排课；其他角色无课表数据范围。
            var scope = await CourseAccess.GetScopedCourseIdsAsync(courseTeachers, currentUser);
            courseIds = scope ?? [];
        }

        var ids = courseIds.Distinct().Where(byId.ContainsKey).ToList();
        var rows2 = await schedules.GetByCourseIdsAsync(ids);

        return new TimetableDto
        {
            Role = role,
            Slots = rows2
                .Where(slot => byId.ContainsKey(slot.CourseID))
                .Select(slot => new TimetableSlotDto
                {
                    CourseID = slot.CourseID,
                    CourseName = byId[slot.CourseID].CourseName,
                    Credit = byId[slot.CourseID].Credit,
                    Weekday = slot.Weekday,
                    StartSection = slot.StartSection,
                    EndSection = slot.EndSection,
                    Classroom = slot.Classroom,
                    WeekRange = slot.WeekRange,
                })
                .OrderBy(slot => slot.Weekday)
                .ThenBy(slot => slot.StartSection)
                .ToList(),
        };
    }

    public async Task<CourseScheduleDto> GetCourseScheduleAsync(string courseId)
    {
        var course = await courses.GetByIdAsync(courseId)
            ?? throw new BusinessException("课程不存在。", 404);
        await CourseAccess.EnsureCanManageAsync(courseTeachers, currentUser, course.CourseID);

        var slots = await schedules.GetByCourseAsync(courseId);

        return new CourseScheduleDto
        {
            CourseID = course.CourseID,
            CourseName = course.CourseName,
            Slots = slots.Select(ToDto).ToList(),
        };
    }

    public async Task<CourseScheduleDto> SaveCourseScheduleAsync(
        string courseId,
        SaveCourseScheduleRequest request)
    {
        if (!CourseAccess.IsAdmin(currentUser))
        {
            throw new BusinessException("仅教务管理员可以维护排课。", 403);
        }

        var course = await courses.GetByIdAsync(courseId)
            ?? throw new BusinessException("课程不存在。", 404);

        if (request.Slots.Count > MaxSlotsPerCourse)
        {
            throw new BusinessException($"一门课程最多安排 {MaxSlotsPerCourse} 个时间段。");
        }

        var seen = new HashSet<(int Weekday, int Start)>();
        var entities = new List<CourseSchedule>(request.Slots.Count);

        foreach (var input in request.Slots)
        {
            ValidateSlot(input);

            if (!seen.Add((input.Weekday, input.StartSection)))
            {
                throw new BusinessException(
                    $"星期{WeekdayName(input.Weekday)}第 {input.StartSection} 节的时间段重复。");
            }

            entities.Add(new CourseSchedule
            {
                CourseID = courseId,
                Weekday = input.Weekday,
                StartSection = input.StartSection,
                EndSection = input.EndSection,
                Classroom = input.Classroom.Trim(),
                WeekRange = input.WeekRange.Trim(),
            });
        }

        await unitOfWork.BeginTransactionAsync();
        try
        {
            await schedules.DeleteByCourseAsync(courseId);
            await schedules.AddRangeAsync(entities);
            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }

        var saved = await schedules.GetByCourseAsync(courseId);

        return new CourseScheduleDto
        {
            CourseID = course.CourseID,
            CourseName = course.CourseName,
            Slots = saved.Select(ToDto).ToList(),
        };
    }

    private static void ValidateSlot(ScheduleSlotInput input)
    {
        if (input.Weekday is < 1 or > 7)
        {
            throw new BusinessException("星期必须在周一到周日之间。");
        }

        if (input.StartSection is < 1 or > 12 || input.EndSection is < 1 or > 12)
        {
            throw new BusinessException("节次必须在第 1 到第 12 节之间。");
        }

        if (input.EndSection < input.StartSection)
        {
            throw new BusinessException("结束节次不能早于开始节次。");
        }

        var classroom = input.Classroom?.Trim() ?? string.Empty;
        if (classroom.Length == 0)
        {
            throw new BusinessException("请填写上课教室。");
        }

        if (classroom.Length > 20)
        {
            throw new BusinessException("教室名称不能超过 20 个字符。");
        }

        var weekRange = input.WeekRange?.Trim() ?? string.Empty;
        if (weekRange.Length == 0)
        {
            throw new BusinessException("请填写上课周次，例如 1-16周。");
        }

        if (weekRange.Length > 20)
        {
            throw new BusinessException("周次说明不能超过 20 个字符。");
        }
    }

    private static string WeekdayName(int weekday) => weekday switch
    {
        1 => "一",
        2 => "二",
        3 => "三",
        4 => "四",
        5 => "五",
        6 => "六",
        7 => "日",
        _ => weekday.ToString(),
    };

    private static ScheduleSlotDto ToDto(CourseSchedule slot) => new()
    {
        ScheduleID = slot.ScheduleID,
        CourseID = slot.CourseID,
        Weekday = slot.Weekday,
        StartSection = slot.StartSection,
        EndSection = slot.EndSection,
        Classroom = slot.Classroom,
        WeekRange = slot.WeekRange,
    };
}