using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Students;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>学生档案管理：管理员维护，学生可查询自己的档案。</summary>
[ApiController]
[Route("api/student")]
[Authorize]
public sealed class StudentController(StudentService students, StudentProfileService profiles) : ControllerBase
{
    [HttpGet("list")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> List([FromQuery] StudentQuery query)
        => ApiResult.Ok(await students.GetPagedAsync(query));

    /// <summary>学生本人档案（必须放在 {sno} 之前，避免把 me 当成学号）。</summary>
    [HttpGet("me")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<ApiResult> Me() => ApiResult.Ok(await students.GetMeAsync());

    /// <summary>学生本人学业画像（同样必须放在 {sno} 之前）。</summary>
    [HttpGet("me/profile")]
    [Authorize(Roles = RoleNames.Student)]
    public async Task<ApiResult> MyProfile() => ApiResult.Ok(await profiles.GetMyProfileAsync());

    [HttpGet("{sno}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Get(string sno) => ApiResult.Ok(await students.GetBySnoAsync(sno));

    /// <summary>管理员查看指定学生的学业画像。</summary>
    [HttpGet("{sno}/profile")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Profile(string sno) => ApiResult.Ok(await profiles.GetProfileAsync(sno));

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Create([FromBody] CreateStudentRequest request)
    {
        await students.CreateAsync(request);
        return ApiResult.Ok(message: "学生添加成功");
    }

    [HttpPut("{sno}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Update(string sno, [FromBody] UpdateStudentRequest request)
    {
        await students.UpdateAsync(sno, request);
        return ApiResult.Ok(message: "学生信息修改成功");
    }

    [HttpDelete("{sno}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Delete(string sno)
    {
        await students.DeleteAsync(sno);
        return ApiResult.Ok(message: "学生删除成功");
    }

    [HttpPost("{sno}/reset-password")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> ResetPassword(string sno, [FromBody] ResetPasswordRequest request)
    {
        await students.ResetPasswordAsync(sno, request);
        return ApiResult.Ok(message: "学生密码已重置");
    }
}