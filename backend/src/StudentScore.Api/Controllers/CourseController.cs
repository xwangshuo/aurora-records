using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Courses;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>课程管理（仅系统管理员可维护，其他角色可读取课程目录）。</summary>
[ApiController]
[Route("api/course")]
[Authorize]
public sealed class CourseController(CourseService courses) : ControllerBase
{
    [HttpGet("list")]
    public async Task<ApiResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] string? keyword = null)
        => ApiResult.Ok(await courses.GetPagedAsync(page, pageSize, keyword));

    [HttpGet("all")]
    public async Task<ApiResult> All() => ApiResult.Ok(await courses.GetAllAsync());

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Create([FromBody] CreateCourseRequest request)
        => ApiResult.Ok(await courses.CreateAsync(request), "课程添加成功");

    [HttpPut("{id}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Update(string id, [FromBody] UpdateCourseRequest request)
    {
        await courses.UpdateAsync(id, request);
        return ApiResult.Ok(message: "课程修改成功");
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Delete(string id)
    {
        await courses.DeleteAsync(id);
        return ApiResult.Ok(message: "课程删除成功");
    }
}