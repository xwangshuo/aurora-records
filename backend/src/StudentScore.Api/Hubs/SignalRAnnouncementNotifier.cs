using Microsoft.AspNetCore.SignalR;
using StudentScore.Application.Abstractions;

namespace StudentScore.Api.Hubs;

/// <summary>教务公告发布的 SignalR 推送实现：全体公告推送给所有在线用户，定向公告推送给对应角色分组。</summary>
public sealed class SignalRAnnouncementNotifier(IHubContext<NotificationHub> hub) : IAnnouncementPublisher
{
    public Task PublishAsync(
        long id,
        string title,
        string category,
        string summary,
        string? targetRole,
        DateTime publishedAt)
    {
        var payload = new
        {
            id,
            title,
            category,
            summary,
            targetRole,
            publishedAt,
        };

        return string.IsNullOrWhiteSpace(targetRole)
            ? hub.Clients.All.SendAsync("announcementPublished", payload)
            : hub.Clients.Group(NotificationHub.RoleGroup(targetRole)).SendAsync("announcementPublished", payload);
    }
}
