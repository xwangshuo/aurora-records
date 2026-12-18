using Microsoft.AspNetCore.SignalR;
using StudentScore.Api.Hubs;
using StudentScore.Application.Abstractions;

namespace StudentScore.Api.Hubs;

/// <summary>成绩发布通知的具体推送实现（应用层只依赖 IScoreNotificationPublisher）。</summary>
public sealed class SignalRScoreNotifier(IHubContext<NotificationHub> hub) : IScoreNotificationPublisher
{
    public Task PublishScoresAsync(string courseId, string courseName, IReadOnlyCollection<string> snos)
    {
        if (snos.Count == 0)
        {
            return Task.CompletedTask;
        }

        var payload = new
        {
            courseId,
            courseName,
            message = $"课程「{courseName}」的成绩已发布，快去查看吧。",
            publishedAt = DateTime.Now,
        };

        var sends = snos.Distinct().Select(sno =>
            hub.Clients.Group(NotificationHub.StudentGroup(sno))
                .SendAsync("scorePublished", payload));

        return Task.WhenAll(sends);
    }
}