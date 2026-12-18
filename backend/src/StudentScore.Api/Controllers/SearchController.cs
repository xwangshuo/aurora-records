using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Services;

namespace StudentScore.Api.Controllers;

/// <summary>全局搜索：按当前角色返回学生 / 课程 / 专业 / 账号 / 成绩 / 公告分组。</summary>
[ApiController]
[Route("api/search")]
[Authorize]
public sealed class SearchController(SearchService search) : ControllerBase
{
    [HttpGet]
    public async Task<ApiResult> Search([FromQuery] string? keyword, [FromQuery] int limit = 5)
        => ApiResult.Ok(await search.SearchAsync(keyword, limit));
}
