using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Majors;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>专业管理（仅系统管理员可维护，其他角色可读取）。</summary>
[ApiController]
[Route("api/major")]
[Authorize]
public sealed class MajorController(MajorService majors) : ControllerBase
{
    [HttpGet("list")]
    public async Task<ApiResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] string? keyword = null)
        => ApiResult.Ok(await majors.GetPagedAsync(page, pageSize, keyword));

    [HttpGet("all")]
    public async Task<ApiResult> All() => ApiResult.Ok(await majors.GetAllAsync());

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Create([FromBody] CreateMajorRequest request)
        => ApiResult.Ok(await majors.CreateAsync(request), "专业添加成功");

    [HttpPut("{id}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Update(string id, [FromBody] UpdateMajorRequest request)
    {
        await majors.UpdateAsync(id, request);
        return ApiResult.Ok(message: "专业修改成功");
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Delete(string id)
    {
        await majors.DeleteAsync(id);
        return ApiResult.Ok(message: "专业删除成功");
    }
}