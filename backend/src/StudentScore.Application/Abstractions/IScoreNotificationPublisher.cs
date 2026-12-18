namespace StudentScore.Application.Abstractions;

/// <summary>
/// 成绩发布事件发布器：成绩保存成功后向对应的学生账号推送实时通知。
/// </summary>
public interface IScoreNotificationPublisher
{
    Task PublishScoresAsync(
        string courseId,
        string courseName,
        IReadOnlyCollection<string> studentNos);
}