using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Users;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>用户与角色管理：教师账号、管理员账号。</summary>
[ApiController]
[Route("api/user")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class UserController(UserService users) : ControllerBase
{
    [HttpGet("teachers")]
    public async Task<ApiResult> Teachers() => ApiResult.Ok(await users.GetByRoleAsync(RoleNames.Teacher));

    [HttpGet("admins")]
    public async Task<ApiResult> Admins() => ApiResult.Ok(await users.GetByRoleAsync(RoleNames.Admin));

    [HttpPost("teacher")]
    public async Task<ApiResult> CreateTeacher([FromBody] CreateTeacherRequest request)
    {
        await users.CreateTeacherAsync(request);
        return ApiResult.Ok(message: "教师账号添加成功");
    }

    [HttpPut("teacher")]
    public async Task<ApiResult> UpdateTeacher([FromBody] UpdateTeacherRequest request)
    {
        await users.UpdateTeacherAsync(request);
        return ApiResult.Ok(message: "教师账号修改成功");
    }

    [HttpPost("admin")]
    public async Task<ApiResult> CreateAdmin([FromBody] CreateAdminRequest request)
    {
        await users.CreateAdminAsync(request);
        return ApiResult.Ok(message: "管理员账号添加成功");
    }

    [HttpPut("admin")]
    public async Task<ApiResult> UpdateAdmin([FromBody] UpdateAdminRequest request)
    {
        await users.UpdateAdminAsync(request);
        return ApiResult.Ok(message: "管理员账号修改成功");
    }

    [HttpDelete("{userId:long}")]
    public async Task<ApiResult> Delete(long userId)
    {
        await users.DeleteAsync(userId);
        return ApiResult.Ok(message: "账号删除成功");
    }

    [HttpPost("{userId:long}/reset-password")]
    public async Task<ApiResult> ResetPassword(long userId, [FromBody] ResetUserPasswordRequest request)
    {
        await users.ResetPasswordAsync(userId, request);
        return ApiResult.Ok(message: "密码已重置");
    }

    [HttpPost("{userId:long}/toggle-available")]
    public async Task<ApiResult> ToggleAvailable(long userId)
    {
        await users.ToggleAvailableAsync(userId);
        return ApiResult.Ok(message: "账号状态已更新");
    }
}