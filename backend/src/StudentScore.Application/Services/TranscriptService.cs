using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>学生成绩单服务：汇总成绩、计算加权平均分与 GPA，并导出 Office 文件。</summary>
public sealed class TranscriptService(
    ICurrentUser currentUser,
    IStudentRepository students,
    IMarkRepository marks,
    ITranscriptExporter exporter)
{
    public async Task<TranscriptDto> GetMyTranscriptAsync()
    {
        var sno = currentUser.Sno
            ?? throw new BusinessException("仅学生账号可以查看成绩单。", 403);

        var detail = await students.GetDetailAsync(sno)
            ?? throw new BusinessException("学生不存在。");

        // 学生端只统计已锁定（教务审核发布）的成绩；草稿/待审核成绩按未出分处理。
        var rows = (await marks.GetByStudentAsync(sno)).Select(row => row.MaskGrade()).ToList();
        var gpa = GpaCalculator.Calculate(rows.Select(row => new CourseScore(row.Mark, row.Credit ?? 0m)));

        var items = rows.Select(row => new TranscriptItemDto
        {
            CourseID = row.CourseID,
            CourseName = row.CourseName,
            Hours = row.Hours,
            Credit = row.Credit,
            Mark = row.Mark,
            GradePoint = row.Mark.HasValue ? GradeRules.ToGradePoint(row.Mark.Value) : null,
        }).ToList();

        return new TranscriptDto
        {
            Student = new TranscriptStudentDto
            {
                Sno = detail.Sno,
                Name = detail.Name,
                Gender = detail.Gender,
                MajorName = detail.MajorName ?? string.Empty,
            },
            Items = items,
            TotalCredit = gpa.TotalCredit,
            EarnedCredit = gpa.EarnedCredit,
            AverageScore = gpa.AverageScore,
            AverageGradePoint = gpa.AverageGradePoint,
        };
    }

    public async Task<TranscriptExportResult> ExportMyTranscriptAsync(TranscriptExportFormat format)
    {
        var transcript = await GetMyTranscriptAsync();
        var content = exporter.Export(transcript, format);

        return new TranscriptExportResult(
            content,
            exporter.GetFileName(transcript, format),
            exporter.GetContentType(format));
    }
}