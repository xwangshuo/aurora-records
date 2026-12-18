namespace StudentScore.Application.Abstractions;

/// <summary>教务公告发布推送抽象（应用层不依赖 SignalR）。</summary>
public interface IAnnouncementPublisher
{
    /// <summary>公告发布后推送实时提醒；targetRole 为 null 表示推送给全体在线用户。</summary>
    Task PublishAsync(
        long id,
        string title,
        string category,
        string summary,
        string? targetRole,
        DateTime publishedAt);
}