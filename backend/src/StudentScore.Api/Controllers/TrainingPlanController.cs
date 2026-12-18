using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Training;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>培养计划维护：管理员为专业设置课程目录，系统自动为学生建档。</summary>
[ApiController]
[Route("api/training-plan")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class TrainingPlanController(TrainingPlanService plans) : ControllerBase
{
    [HttpGet("courses")]
    public async Task<ApiResult> Courses([FromQuery] string majorId)
        => ApiResult.Ok(await plans.GetCoursesAsync(majorId));

    [HttpPost("add-course")]
    public async Task<ApiResult> AddCourse([FromBody] AddTrainingCourseRequest request)
        => ApiResult.Ok(await plans.AddCoursesAsync(request), "培养计划已更新");

    [HttpDelete("course")]
    public async Task<ApiResult> RemoveCourse([FromQuery] string majorId, [FromQuery] string courseId)
    {
        var count = await plans.RemoveCourseAsync(majorId, courseId);
        return ApiResult.Ok(count, "培养计划已更新");
    }

    [HttpGet("students")]
    public async Task<ApiResult> Students([FromQuery] string majorId, [FromQuery] string courseId)
        => ApiResult.Ok(await plans.GetStudentsAsync(majorId, courseId));
}