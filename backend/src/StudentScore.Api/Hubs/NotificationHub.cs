using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Hubs;

/// <summary>
/// 成绩发布实时通知的 SignalR 中心。学生连接时按学号加入分组，教师发布成绩后
/// 只推送给对应学生本人，避免把其他学生的成绩广播出去。
/// </summary>
[Authorize]
public sealed class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var user = Context.User;

        var role = user?.FindFirst("role")?.Value;
        if (!string.IsNullOrWhiteSpace(role))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RoleGroup(role));
        }

        if (role == RoleNames.Student)
        {
            var sno = user!.FindFirst("sno")?.Value;
            if (!string.IsNullOrWhiteSpace(sno))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, StudentGroup(sno));
            }
        }

        await base.OnConnectedAsync();
    }

    public static string StudentGroup(string sno) => $"student:{sno}";

    /// <summary>按角色划分的分组名，用于定向公告推送。</summary>
    public static string RoleGroup(string role) => $"role:{role}";
}