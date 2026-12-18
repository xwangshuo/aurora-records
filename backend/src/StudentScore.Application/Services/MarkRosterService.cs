using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>
/// 课程成绩花名册服务：导出 xlsx（全部选课学生，未出分也占一行）与批量导入成绩。
/// 导入遵循与手工录入一致的校验语义：只允许课程名单内学生、成绩必须是 0~100 整数。
/// </summary>
public sealed class MarkRosterService(
    ICourseRepository courses,
    IMarkRepository marks,
    ICourseTeacherRepository courseTeachers,
    ICurrentUser currentUser,
    IMarkRosterReader reader,
    IRosterExporter exporter,
    IUnitOfWork unitOfWork)
{
    /// <summary>导入错误最多返回的明细条数。</summary>
    private const int MaxErrors = 20;

    /// <summary>导出指定课程的成绩花名册（含未出分学生）。教师仅可导出本人任课课程。</summary>
    public async Task<RosterExportResult> ExportAsync(string courseId)
    {
        var course = await courses.GetByIdAsync(courseId)
            ?? throw new BusinessException("课程不存在。", 404);
        await CourseAccess.EnsureCanManageAsync(courseTeachers, currentUser, course.CourseID);
        var rows = await marks.GetStudentsByCourseAsync(courseId);

        var roster = new RosterExportDto
        {
            CourseID = course.CourseID,
            CourseName = course.CourseName,
            Credit = course.Credit,
            Rows = rows
                .OrderBy(row => row.Sno, StringComparer.Ordinal)
                .Select(row => new RosterRowDto
                {
                    Sno = row.Sno,
                    Name = row.Name,
                    Gender = row.Gender,
                    MajorName = row.MajorName,
                    Mark = row.Mark,
                    GradePoint = row.Mark.HasValue ? GradeRules.ToGradePoint(row.Mark.Value) : null,
                    Status = row.Mark is null ? "未出分" : GradeRules.IsPassed(row.Mark.Value) ? "及格" : "不及格",
                })
                .ToList(),
        };

        var content = exporter.Export(roster);
        return new RosterExportResult(content, exporter.GetFileName(roster), exporter.GetContentType());
    }

    /// <summary>从上传的 xlsx 批量导入成绩，返回逐行处理结果。</summary>
    public async Task<RosterImportResultDto> ImportAsync(string courseId, Stream stream)
    {
        var course = await courses.GetByIdAsync(courseId)
            ?? throw new BusinessException("课程不存在。");
        await CourseAccess.EnsureCanManageAsync(courseTeachers, currentUser, course.CourseID);
        EnsureCanEdit(course);

        // 名单用于校验学号：未选课学生一律不写入 Mark 表。
        var enrolled = (await marks.GetStudentsByCourseAsync(courseId))
            .Select(row => row.Sno)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rows = reader.Read(stream);
        var result = new RosterImportResultDto { TotalRows = rows.Count };
        var validItems = new List<(string Sno, int Mark)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();

        foreach (var row in rows)
        {
            var sno = row.Sno.Trim();
            var rawMark = row.RawMark.Trim();

            // 整行空白：不计入任何统计（读取器通常已过滤，这里做防御）。
            if (sno.Length == 0 && rawMark.Length == 0)
            {
                continue;
            }

            if (rawMark.Length == 0)
            {
                // 成绩列空：跳过，不视为错误。
                result.Skipped++;
                continue;
            }

            string? error;
            if (sno.Length == 0)
            {
                error = "学号为空";
            }
            else if (!enrolled.Contains(sno))
            {
                error = $"学号 {sno} 不在该课程名单中";
            }
            else if (row.Mark is null)
            {
                error = $"成绩「{rawMark}」不是 0-100 的整数";
            }
            else if (!GradeRules.IsValidScore(row.Mark.Value))
            {
                error = $"成绩 {row.Mark.Value} 超出 0-100 范围";
            }
            else if (!seen.Add(sno))
            {
                // 重复学号只保留第一条合法成绩。
                error = $"学号 {sno} 重复出现";
            }
            else
            {
                error = null;
            }

            if (error is not null)
            {
                errors.Add($"第{row.RowNumber}行：{error}");
                continue;
            }

            validItems.Add((sno, row.Mark!.Value));
        }

        if (validItems.Count > 0)
        {
            await unitOfWork.BeginTransactionAsync();
            try
            {
                foreach (var (sno, mark) in validItems)
                {
                    await marks.UpdateScoreAsync(sno, courseId, mark);
                }

                await unitOfWork.CommitAsync();
            }
            catch
            {
                await unitOfWork.RollbackAsync();
                throw;
            }
        }

        result.Updated = validItems.Count;

        // 错误明细最多 20 条，其余用一条汇总说明，避免接口返回过长。
        if (errors.Count > MaxErrors)
        {
            var omitted = errors.Count - MaxErrors;
            result.Errors = errors.Take(MaxErrors).ToList();
            result.Errors.Add($"其余 {omitted} 条错误已省略。");
        }
        else
        {
            result.Errors = errors;
        }

        // 导入只写入草稿成绩，不向学生推送；成绩由管理员审核通过（锁定）后统一发布并通知学生。
        return result;
    }

    /// <summary>与手工保存一致：锁定后任何角色不可改；待审核期间教师不可改（管理员可修正）。</summary>
    private void EnsureCanEdit(Domain.Entities.Course course)
    {
        var status = GradeStatuses.Normalize(course.GradeStatus);
        if (status == GradeStatuses.Locked)
        {
            throw new BusinessException(CourseAccess.IsAdmin(currentUser)
                ? "成绩已锁定，不能导入覆盖；如需调整请先执行「退回重审」（解锁）。"
                : "成绩已锁定，不能导入覆盖；如需调整请联系教务处退回重审。");
        }

        if (status == GradeStatuses.Submitted && !CourseAccess.IsAdmin(currentUser))
        {
            throw new BusinessException("成绩已提交审核，等待教务审核期间不能导入修改。");
        }
    }
}