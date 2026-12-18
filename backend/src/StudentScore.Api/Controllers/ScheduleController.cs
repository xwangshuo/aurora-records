using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Schedules;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>课程时间表：学生/教师看课表，管理员维护排课。</summary>
[ApiController]
[Route("api/schedule")]
[Authorize]
public sealed class ScheduleController(ScheduleService schedules) : ControllerBase
{
    [HttpGet("timetable")]
    public async Task<ApiResult> Timetable()
        => ApiResult.Ok(await schedules.GetTimetableAsync());

    [HttpGet("course/{courseId}")]
    [Authorize(Roles = $"{RoleNames.Teacher},{RoleNames.Admin}")]
    public async Task<ApiResult> CourseSchedule(string courseId)
        => ApiResult.Ok(await schedules.GetCourseScheduleAsync(courseId));

    [HttpPut("course/{courseId}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> SaveCourseSchedule(
        string courseId,
        [FromBody] SaveCourseScheduleRequest request)
        => ApiResult.Ok(
            await schedules.SaveCourseScheduleAsync(courseId, request),
            "排课保存成功");
}