using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Settings;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>教务设置：当前学期、选课时间窗口、选课学分上限（仅管理员）。</summary>
[ApiController]
[Route("api/settings")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class SettingsController(SettingsService settings) : ControllerBase
{
    [HttpGet]
    public async Task<ApiResult> Get() => ApiResult.Ok(await settings.GetAsync());

    [HttpPut]
    public async Task<ApiResult> Update([FromBody] UpdateSettingsRequest request)
    {
        await settings.UpdateAsync(request);
        return ApiResult.Ok(message: "教务设置已保存");
    }
}
