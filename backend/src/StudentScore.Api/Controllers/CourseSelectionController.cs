using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Selections;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>学生选课：查看已选/可选课程，自主加选与退选。</summary>
[ApiController]
[Route("api/course-selection")]
[Authorize(Roles = RoleNames.Student)]
public sealed class CourseSelectionController(CourseSelectionService selections) : ControllerBase
{
    [HttpGet("my")]
    public async Task<ApiResult> My() => ApiResult.Ok(await selections.GetMySelectionsAsync());

    [HttpGet("available")]
    public async Task<ApiResult> Available() => ApiResult.Ok(await selections.GetAvailableCoursesAsync());

    [HttpGet("rules")]
    public async Task<ApiResult> Rules() => ApiResult.Ok(await selections.GetRulesAsync());

    [HttpPost]
    public async Task<ApiResult> Select([FromBody] SelectCourseRequest request)
    {
        await selections.SelectAsync(request);
        return ApiResult.Ok(message: "选课成功");
    }

    [HttpDelete("{courseId}")]
    public async Task<ApiResult> Drop(string courseId)
    {
        await selections.DropAsync(courseId);
        return ApiResult.Ok(message: "退选成功");
    }
}