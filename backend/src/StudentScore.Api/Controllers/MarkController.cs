using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Marks;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>成绩管理：教师录入成绩，学生查询成绩单并导出 Word/Excel。</summary>
[ApiController]
[Route("api/mark")]
[Authorize]
public sealed class MarkController(
    MarkService marks,
    TranscriptService transcripts,
    CourseStatsService courseStats,
    MarkRosterService roster) : ControllerBase
{
    [HttpGet("courses")]
    [Authorize(Roles = RoleNames.Teacher + "," + RoleNames.Admin)]
    public async Task<ApiResult> Courses() => ApiResult.Ok(await marks.GetCourseProgressAsync());

    [HttpGet("students")]
    [Authorize(Roles = RoleNames.Teacher + "," + RoleNames.Admin)]
    public async Task<ApiResult> Students([FromQuery] string courseId)
        => ApiResult.Ok(await marks.GetStudentsAsync(courseId));

    [HttpPost("save")]
    [Authorize(Roles = RoleNames.Teacher + "," + RoleNames.Admin)]
    public async Task<ApiResult> Save([FromBody] SaveMarksRequest request)
    {
        var count = await marks.SaveAsync(request);
        return ApiResult.Ok(count, $"已保存 {count} 条成绩（草稿）");
    }

    /// <summary>提交审核：任课教师（本人课程）或管理员把草稿成绩提交教务审核，提交后教师不可再修改。</summary>
    [HttpPost("submit")]
    [Authorize(Roles = RoleNames.Teacher + "," + RoleNames.Admin)]
    public async Task<ApiResult> Submit([FromQuery] string courseId)
        => ApiResult.Ok(await marks.SubmitAsync(courseId), "成绩已提交审核，等待教务审核通过");

    /// <summary>审核通过并锁定成绩：仅管理员；锁定后学生端可查询，任何角色不可直接改。</summary>
    [HttpPost("approve")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Approve([FromQuery] string courseId)
        => ApiResult.Ok(await marks.ApproveAsync(courseId), "审核通过，成绩已锁定并发布");

    /// <summary>退回重审：仅管理员；待审核退回教师修改，已锁定则解锁退回教师修改。</summary>
    [HttpPost("reject")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Reject([FromQuery] string courseId)
        => ApiResult.Ok(await marks.RejectAsync(courseId), "已退回，课程成绩恢复为草稿状态");

    [HttpGet("my-transcript")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<ApiResult> MyTranscript() => ApiResult.Ok(await transcripts.GetMyTranscriptAsync());

    /// <summary>导出个人成绩单；format=docx|xlsx（OpenXML 直接生成 Office 文件）。</summary>
    [HttpGet("my-transcript/export")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Export([FromQuery] string format = "docx")
    {
        var exportFormat = string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase)
            ? TranscriptExportFormat.Xlsx
            : TranscriptExportFormat.Docx;

        var result = await transcripts.ExportMyTranscriptAsync(exportFormat);
        return File(result.Content, result.ContentType, result.FileName);
    }

    /// <summary>导出课程成绩花名册 xlsx（含未出分学生），文件名「课程名-成绩花名册-YYYYMMDD.xlsx」。</summary>
    [HttpGet("roster/export")]
    [Authorize(Roles = RoleNames.Teacher + "," + RoleNames.Admin)]
    public async Task<IActionResult> RosterExport([FromQuery] string courseId)
    {
        var result = await roster.ExportAsync(courseId);
        return File(result.Content, result.ContentType, result.FileName);
    }

    /// <summary>导入课程成绩花名册 xlsx：只有名单内学生的合法成绩会写入，逐行返回处理结果。</summary>
    [HttpPost("roster/import")]
    [Authorize(Roles = RoleNames.Teacher + "," + RoleNames.Admin)]
    [Consumes("multipart/form-data")]
    public async Task<ApiResult> RosterImport([FromQuery] string courseId, [FromForm] IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            throw new BusinessException("请上传包含「学号」「成绩」两列的 xlsx 文件。", 400);
        }

        await using var stream = file.OpenReadStream();
        return ApiResult.Ok(await roster.ImportAsync(courseId, stream));
    }

    /// <summary>单门课程成绩统计：均分、及格率、最高/最低分与分数段分布。</summary>
    [HttpGet("course-stats")]
    [Authorize(Roles = RoleNames.Teacher + "," + RoleNames.Admin)]
    public async Task<ApiResult> CourseStats([FromQuery] string courseId)
        => ApiResult.Ok(await courseStats.GetCourseStatsAsync(courseId));
}