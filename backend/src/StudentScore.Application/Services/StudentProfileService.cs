using StudentScore.Application.Abstractions;
using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Students;
using StudentScore.Domain.Common;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>
/// 学生学业画像服务：复用成绩单的 GPA 口径，补充分数段分布与培养计划标记。
/// 学生本人视角只使用本人成绩推导，不读取同专业/他人的学业汇总，也不返回专业排名（MajorRank/MajorSize 固定为 0）；
/// 管理员查看指定学生画像时保留同专业排名。
/// </summary>
public sealed class StudentProfileService(
    ICurrentUser currentUser,
    IStudentRepository students,
    IMarkRepository marks)
{
    /// <summary>学生查看本人学业画像。</summary>
    public async Task<StudentProfileDto> GetMyProfileAsync()
    {
        var sno = currentUser.Sno;
        if (string.IsNullOrWhiteSpace(sno))
        {
            throw new BusinessException("仅学生账号可以查看本人学业画像。", 403);
        }

        return await BuildAsync(sno, maskUnpublished: true);
    }

    /// <summary>管理员查看指定学号学生的学业画像（可见全部已录入成绩，含草稿/待审核）。</summary>
    public Task<StudentProfileDto> GetProfileAsync(string sno) => BuildAsync(sno, maskUnpublished: false);

    private async Task<StudentProfileDto> BuildAsync(string sno, bool maskUnpublished)
    {
        var detail = await students.GetDetailAsync(sno)
            ?? throw new BusinessException("学生不存在。", 404);

        // 顺序查询：SqlSugar 的同一个连接不保证并发安全。
        var rows = await marks.GetByStudentAsync(sno);
        if (maskUnpublished)
        {
            // 学生本人视角：未锁定（草稿/待审核）成绩不计入成绩单与绩点。
            rows = rows.Select(row => row.MaskGrade()).ToList();
        }

        // 平均分、加权绩点、总学分/已获学分与成绩单保持同一口径。
        var gpa = GpaCalculator.Calculate(
            rows.Select(row => new CourseScore(row.Mark, row.Credit ?? 0m)));

        var failedCount = rows.Count(row => row.Mark.HasValue && !GradeRules.IsPassed(row.Mark.Value));
        var gradedCount = rows.Count(row => row.Mark.HasValue);
        var level = AcademicStanding.Evaluate(gpa.AverageScore, failedCount, gradedCount);

        // 专业排名仅管理员视角计算（基于同专业全部学生，仅统计已出分学生，均分高者名次靠前，并列共享名次）。
        // 学生本人视角不读取他人学业汇总：MajorRank / MajorSize 保持 0，页面也不展示排名。
        var majorRank = 0;
        var majorSize = 0;
        if (!maskUnpublished)
        {
            var academics = await marks.GetStudentAcademicsAsync();
            var majorMembers = academics
                .Where(row => string.Equals(row.MajorID, detail.MajorID, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var gradedMembers = majorMembers.Where(row => row.GradedCount > 0).ToList();
            majorRank = gradedCount == 0
                ? 0
                : gradedMembers.Count(other => other.AverageScore > gpa.AverageScore) + 1;
            majorSize = majorMembers.Count;
        }

        return new StudentProfileDto
        {
            Student = new StudentProfileStudentDto
            {
                Sno = detail.Sno,
                Name = detail.Name,
                Gender = detail.Gender,
                Birthday = detail.Birthday,
                MajorID = detail.MajorID,
                MajorName = detail.MajorName,
                HasAccount = detail.HasAccount,
            },
            Academic = new StudentProfileAcademicDto
            {
                GradedCount = gradedCount,
                PlannedCount = rows.Count,
                FailedCount = failedCount,
                AverageScore = gpa.AverageScore,
                AverageGradePoint = gpa.AverageGradePoint,
                TotalCredit = gpa.TotalCredit,
                EarnedCredit = gpa.EarnedCredit,
                MajorRank = majorRank,
                MajorSize = majorSize,
                Standing = level.ToString(),
                StandingLabel = AcademicStanding.ToLabel(level),
            },
            Bands = ScoreBands.Build(rows.Where(row => row.Mark.HasValue).Select(row => row.Mark!.Value)),
            Courses = rows.Select(MapCourse).ToList(),
        };
    }

    private static ProfileCourseDto MapCourse(StudentCourseRow row) => new()
    {
        CourseID = row.CourseID,
        CourseName = row.CourseName,
        Hours = row.Hours,
        Credit = row.Credit,
        Mark = row.Mark,
        GradePoint = row.Mark.HasValue ? GradeRules.ToGradePoint(row.Mark.Value) : null,
        InPlan = row.InPlan,
        HasMark = row.HasMark,
        Passed = row.Mark.HasValue && GradeRules.IsPassed(row.Mark.Value),
    };
}