using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentScore.Api.Models;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Controllers;

/// <summary>首页看板：统计卡片、图表与课程成绩分析（仅教师与管理员；教师仅本人任课课程范围，学生使用本人档案与成绩单接口）。</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = RoleNames.Teacher + "," + RoleNames.Admin)]
public sealed class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ApiResult> Overview() => ApiResult.Ok(await dashboard.GetOverviewAsync());

    [HttpGet("charts")]
    public async Task<ApiResult> Charts() => ApiResult.Ok(await dashboard.GetChartsAsync());

    /// <summary>课程成绩分析（平均分/及格率/最高/最低），为看板新增的扩展指标。</summary>
    [HttpGet("course-analysis")]
    public async Task<ApiResult> CourseAnalysis() => ApiResult.Ok(await dashboard.GetCourseAnalysisAsync());

    /// <summary>
    /// 学业洞察：优秀学生、学业预警、专业统计、待录成绩课程与学业状态分布。
    /// 含学生姓名/学号与预警明细，仅教师与管理员可见。
    /// </summary>
    [HttpGet("insights")]
    public async Task<ApiResult> Insights() => ApiResult.Ok(await dashboard.GetInsightsAsync());
}