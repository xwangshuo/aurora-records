using StudentScore.Application.Abstractions;
using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Selections;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>学生选课服务：在培养计划之外自主加选/退选课程。</summary>
public sealed class CourseSelectionService(
    ICurrentUser currentUser,
    ICourseRepository courses,
    IMarkRepository marks,
    ICourseScheduleRepository schedules,
    SettingsService settings)
{
    private static readonly string[] WeekdayNames = ["一", "二", "三", "四", "五", "六", "日"];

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

    /// <summary>返回当前选课规则与开放状态（窗口配置、学分上限、剩余学分）。</summary>
    public async Task<SelectionRulesDto> GetRulesAsync()
    {
        var sno = RequireSno();
        var my = await marks.GetByStudentAsync(sno);
        var selectedCredits = my.Sum(row => row.Credit ?? 0m);
        return await settings.BuildRulesAsync(selectedCredits);
    }

    public async Task<List<AvailableCourseDto>> GetAvailableCoursesAsync()
    {
        var sno = RequireSno();
        var rows = await marks.GetAvailableCoursesAsync(sno);

        var allCourses = (await courses.GetAllAsync())
            .ToDictionary(c => c.CourseID, StringComparer.OrdinalIgnoreCase);
        var progress = (await marks.GetCourseProgressAsync())
            .ToDictionary(p => p.CourseID, StringComparer.OrdinalIgnoreCase);
        var my = await marks.GetByStudentAsync(sno);

        var myIds = my.Select(m => m.CourseID).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var neededIds = myIds.Union(rows.Select(r => r.CourseID)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var schedulesByCourse = (await schedules.GetByCourseIdsAsync(neededIds))
            .GroupBy(s => s.CourseID, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList());

        return rows.Select(row =>
        {
            allCourses.TryGetValue(row.CourseID, out var course);
            var enrolled = progress.TryGetValue(row.CourseID, out var progressRow)
                ? progressRow.TotalCount
                : 0;
            var capacity = course?.Capacity;
            var remaining = capacity.HasValue
                ? Math.Max(0, capacity.Value - enrolled)
                : (int?)null;
            var full = capacity.HasValue && enrolled >= capacity.Value;
            var conflict = FindConflict(row.CourseID, my, schedulesByCourse);

            return new AvailableCourseDto
            {
                CourseID = row.CourseID,
                CourseName = row.CourseName,
                Hours = row.Hours,
                Credit = row.Credit,
                InPlan = row.InPlan,
                Capacity = capacity,
                EnrolledCount = enrolled,
                Remaining = remaining,
                Full = full,
                Conflict = conflict,
            };
        }).ToList();
    }

    public async Task SelectAsync(SelectCourseRequest request)
    {
        var sno = RequireSno();

        var course = await courses.GetByIdAsync(request.CourseID)
            ?? throw new BusinessException("课程不存在。");

        if (await marks.ExistsAsync(sno, request.CourseID))
        {
            throw new BusinessException("该课程已选修，请勿重复选课。");
        }

        var my = await marks.GetByStudentAsync(sno);
        var selectedCredits = my.Sum(row => row.Credit ?? 0m);
        var rules = await settings.BuildRulesAsync(selectedCredits);
        if (!rules.WindowOpen)
        {
            throw new BusinessException("当前不在选课开放时间内，无法选课。");
        }

        var progress = await marks.GetCourseProgressAsync();
        var enrolled = progress
            .FirstOrDefault(p => string.Equals(p.CourseID, request.CourseID, StringComparison.OrdinalIgnoreCase))
            ?.TotalCount ?? 0;
        if (course.Capacity.HasValue && enrolled >= course.Capacity.Value)
        {
            throw new BusinessException($"课程「{course.CourseName}」名额已满（容量 {course.Capacity} 人）。");
        }

        var myIds = my.Select(m => m.CourseID).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var neededIds = myIds.Append(request.CourseID).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var schedulesByCourse = (await schedules.GetByCourseIdsAsync(neededIds))
            .GroupBy(s => s.CourseID, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList());
        var conflict = FindConflict(request.CourseID, my, schedulesByCourse);
        if (conflict is not null)
        {
            throw new BusinessException($"{conflict}，无法选修该课程。");
        }

        var totalCredits = selectedCredits + (course.Credit ?? 0m);
        if (rules.MaxCredits.HasValue && totalCredits > rules.MaxCredits.Value)
        {
            throw new BusinessException($"选课后总学分将达到 {totalCredits} 学分，超过上限 {rules.MaxCredits} 学分。");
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

        var rules = await settings.BuildRulesAsync(0);
        if (rules.WindowConfigured && !rules.WindowOpen)
        {
            throw new BusinessException("选课通道已关闭，暂不能退选。");
        }

        await marks.DeleteAsync(sno, courseId);
    }

    /// <summary>
    /// 计算候选课程与已选课程的上课时间冲突；无冲突返回 null。
    /// 冲突判定：星期相同、节次区间相交、周次区间重叠。
    /// </summary>
    internal static string? FindConflict(
        string candidateCourseId,
        IReadOnlyList<StudentCourseRow> my,
        IReadOnlyDictionary<string, List<CourseSchedule>> schedulesByCourse)
    {
        if (!schedulesByCourse.TryGetValue(candidateCourseId, out var candidateSlots))
        {
            candidateSlots = [];
        }

        var conflicts = new List<(int Weekday, int StartSection, string CourseId, string Message)>();
        foreach (var mine in my)
        {
            if (!schedulesByCourse.TryGetValue(mine.CourseID, out var mineSlots))
            {
                continue;
            }

            foreach (var candidateSlot in candidateSlots)
            {
                foreach (var mineSlot in mineSlots)
                {
                    if (candidateSlot.Weekday != mineSlot.Weekday)
                    {
                        continue;
                    }

                    if (!(candidateSlot.StartSection <= mineSlot.EndSection
                          && mineSlot.StartSection <= candidateSlot.EndSection))
                    {
                        continue;
                    }

                    if (!WeekRange.Overlaps(candidateSlot.WeekRange, mineSlot.WeekRange))
                    {
                        continue;
                    }

                    conflicts.Add((
                        mineSlot.Weekday,
                        mineSlot.StartSection,
                        mine.CourseID,
                        $"与已选课程「{mine.CourseName}」上课时间冲突（周{WeekdayName(mineSlot.Weekday)} 第{mineSlot.StartSection}-{mineSlot.EndSection}节）"));
                }
            }
        }

        if (conflicts.Count == 0)
        {
            return null;
        }

        var first = conflicts
            .OrderBy(x => x.Weekday)
            .ThenBy(x => x.StartSection)
            .ThenBy(x => x.CourseId, StringComparer.OrdinalIgnoreCase)
            .First();
        return first.Message;
    }

    private static string WeekdayName(int weekday) =>
        weekday >= 1 && weekday <= 7 ? WeekdayNames[weekday - 1] : weekday.ToString();

    private string RequireSno() =>
        currentUser.Sno ?? throw new BusinessException("仅学生账号可以进行选课操作。", 403);
}
