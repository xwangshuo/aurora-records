using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Dtos.Announcements;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>教务公告：列表 / 最新 / 详情面向全部登录角色，管理操作仅限管理员。</summary>
[ApiController]
[Route("api/announcement")]
[Authorize]
public sealed class AnnouncementController(AnnouncementService svc) : ControllerBase
{
    /// <summary>当前用户可见的公告（分页）。</summary>
    [HttpGet("list")]
    public async Task<ApiResult> List([FromQuery] AnnouncementQuery query)
        => ApiResult.Ok(await svc.GetVisibleAsync(query));

    /// <summary>管理视图：全部状态（分页），仅管理员。</summary>
    [HttpGet("manage")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Manage([FromQuery] AnnouncementQuery query)
        => ApiResult.Ok(await svc.GetManageAsync(query));

    /// <summary>最新已发布且角色可见的公告（置顶优先）。</summary>
    [HttpGet("latest")]
    public async Task<ApiResult> Latest([FromQuery] int limit = 5)
        => ApiResult.Ok(await svc.GetLatestAsync(limit));

    /// <summary>公告详情。</summary>
    [HttpGet("{id:long}")]
    public async Task<ApiResult> Detail(long id)
        => ApiResult.Ok(await svc.GetDetailAsync(id));

    /// <summary>新建公告（可选择保存后立即发布）。</summary>
    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Create([FromBody] AnnouncementRequest request)
    {
        var id = await svc.CreateAsync(request);
        return ApiResult.Ok(id, "公告已保存");
    }

    /// <summary>编辑公告。</summary>
    [HttpPut("{id:long}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Update(long id, [FromBody] AnnouncementRequest request)
    {
        await svc.UpdateAsync(id, request);
        return ApiResult.Ok(message: "公告已更新");
    }

    /// <summary>发布公告。</summary>
    [HttpPost("{id:long}/publish")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Publish(long id)
    {
        await svc.PublishAsync(id);
        return ApiResult.Ok(message: "公告已发布");
    }

    /// <summary>撤回公告。</summary>
    [HttpPost("{id:long}/withdraw")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Withdraw(long id)
    {
        await svc.WithdrawAsync(id);
        return ApiResult.Ok(message: "公告已撤回");
    }

    /// <summary>删除公告。</summary>
    [HttpDelete("{id:long}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ApiResult> Delete(long id)
    {
        await svc.DeleteAsync(id);
        return ApiResult.Ok(message: "公告已删除");
    }
}
