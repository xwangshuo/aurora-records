using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Audit;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>操作日志查询（审计）：仅管理员可查看。</summary>
[ApiController]
[Route("api/audit")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class AuditController(AuditService audit) : ControllerBase
{
    [HttpGet("list")]
    public async Task<ApiResult> List([FromQuery] AuditLogQuery query)
    {
        var (total, items) = await audit.QueryAsync(query);
        return ApiResult.Ok(PagedResult<AuditLogDto>.Of(total, items));
    }
}
