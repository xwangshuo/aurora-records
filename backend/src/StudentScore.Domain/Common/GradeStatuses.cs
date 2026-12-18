namespace StudentScore.Domain.Common;

/// <summary>课程成绩流程状态：草稿（教师可录入）→ 待审核（提交后教师不可改）→ 已锁定（学生可见、任何角色不可直接改）。</summary>
public static class GradeStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Locked = "Locked";

    public static bool IsValid(string? status) =>
        status is Draft or Submitted or Locked;

    public static string Normalize(string? status) =>
        IsValid(status) ? status! : Draft;

    public static string ToLabel(string? status) => status switch
    {
        Submitted => "待审核",
        Locked => "已锁定",
        _ => "草稿",
    };
}