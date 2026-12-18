using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Search;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>全局搜索：按当前用户角色组合学生 / 课程 / 专业 / 账号 / 成绩 / 公告等分组。</summary>
public sealed class SearchService(
    ICurrentUser currentUser,
    ISearchRepository search,
    IMarkRepository marks,
    IAnnouncementRepository announcements,
    ICourseTeacherRepository courseTeachers)
{
    /// <summary>
    /// 全局搜索。keyword 为空时返回空结果；limit 夹取到 1..10。
    /// </summary>
    public async Task<SearchResponseDto> SearchAsync(string? keyword, int limit = 5)
    {
        var kw = keyword?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(kw))
        {
            return new SearchResponseDto { Keyword = string.Empty, Total = 0, Groups = [] };
        }

        limit = Math.Clamp(limit, 1, 10);

        var groups = new List<SearchGroupDto>();
        var role = currentUser.RoleName;

        if (role == RoleNames.Admin)
        {
            var students = await search.SearchStudentsAsync(kw, 200);
            if (students.Count > 0)
            {
                groups.Add(new SearchGroupDto
                {
                    Key = "student",
                    Label = "学生档案",
                    Total = students.Count,
                    Items = students.Take(limit).Select(ToStudentItem).ToList(),
                });
            }

            var courses = await search.SearchCoursesAsync(kw, 200);
            if (courses.Count > 0)
            {
                groups.Add(new SearchGroupDto
                {
                    Key = "course",
                    Label = "课程管理",
                    Total = courses.Count,
                    Items = courses.Take(limit).Select(c => ToCourseItem(c, "/basic/course")).ToList(),
                });
            }

            var majors = await search.SearchMajorsAsync(kw, 200);
            if (majors.Count > 0)
            {
                groups.Add(new SearchGroupDto
                {
                    Key = "major",
                    Label = "专业目录",
                    Total = majors.Count,
                    Items = majors.Take(limit).Select(ToMajorItem).ToList(),
                });
            }

            var accounts = await search.SearchAccountsAsync(kw, 200);
            if (accounts.Count > 0)
            {
                groups.Add(new SearchGroupDto
                {
                    Key = "account",
                    Label = "系统账号",
                    Total = accounts.Count,
                    Items = accounts.Take(limit).Select(ToAccountItem).ToList(),
                });
            }

            var allAnnouncements = await announcements.SearchAllAsync(kw, 200);
            if (allAnnouncements.Count > 0)
            {
                groups.Add(new SearchGroupDto
                {
                    Key = "announcement",
                    Label = "教务公告",
                    Total = allAnnouncements.Count,
                    Items = allAnnouncements.Take(limit).Select(ToAnnouncementItem).ToList(),
                });
            }
        }
        else if (role == RoleNames.Teacher)
        {
            // 教师只能搜索到本人任课课程（与成绩录入、花名册、统计的数据范围一致）。
            var ownCourseIds = (await CourseAccess.GetScopedCourseIdsAsync(courseTeachers, currentUser)) ?? [];
            var ownSet = ownCourseIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var allCourses = await search.SearchCoursesAsync(kw, 200);
            var courses = allCourses.Where(c => ownSet.Contains(c.CourseID)).ToList();
            if (courses.Count > 0)
            {
                groups.Add(new SearchGroupDto
                {
                    Key = "course",
                    Label = "我的课程（成绩录入）",
                    Total = courses.Count,
                    Items = courses.Take(limit).Select(c => ToCourseItem(c, "/score/entry")).ToList(),
                });
            }

            var visibleAnnouncements = await announcements.SearchVisibleAsync(kw, currentUser.RoleName, 200);
            if (visibleAnnouncements.Count > 0)
            {
                groups.Add(new SearchGroupDto
                {
                    Key = "announcement",
                    Label = "教务公告",
                    Total = visibleAnnouncements.Count,
                    Items = visibleAnnouncements.Take(limit).Select(ToAnnouncementItem).ToList(),
                });
            }
        }
        else if (role == RoleNames.Student)
        {
            var sno = currentUser.Sno;
            if (!string.IsNullOrWhiteSpace(sno))
            {
                var myCourses = await marks.GetByStudentAsync(sno);
                var matched = myCourses
                    .Where(m => Contains(m.CourseID, kw) || Contains(m.CourseName, kw))
                    .ToList();
                if (matched.Count > 0)
                {
                    groups.Add(new SearchGroupDto
                    {
                        Key = "score",
                        Label = "我的课程",
                        Total = matched.Count,
                        Items = matched.Take(limit).Select(ToScoreItem).ToList(),
                    });
                }
            }

            var visibleAnnouncements = await announcements.SearchVisibleAsync(kw, currentUser.RoleName, 200);
            if (visibleAnnouncements.Count > 0)
            {
                groups.Add(new SearchGroupDto
                {
                    Key = "announcement",
                    Label = "教务公告",
                    Total = visibleAnnouncements.Count,
                    Items = visibleAnnouncements.Take(limit).Select(ToAnnouncementItem).ToList(),
                });
            }
        }

        var total = groups.Sum(g => g.Items.Count);
        return new SearchResponseDto { Keyword = kw, Total = total, Groups = groups };
    }

    private static SearchItemDto ToStudentItem(SearchStudentRow row) => new()
    {
        ID = $"student:{row.Sno}",
        Title = row.Name,
        Subtitle = $"{row.MajorName ?? "专业未登记"} · {row.Sno}",
        Meta = "学生",
        Route = "/basic/student",
        Query = new Dictionary<string, string> { ["sno"] = row.Sno },
    };

    private static SearchItemDto ToCourseItem(SearchCourseRow row, string route) => new()
    {
        ID = $"course:{row.CourseID}",
        Title = row.CourseName,
        Subtitle = $"{row.CourseID} · {CreditText(row.Credit)} 学分 · {row.Hours?.ToString() ?? "—"} 学时",
        Meta = row.Capacity.HasValue ? $"容量 {row.Capacity}" : "不限容量",
        Route = route,
        Query = new Dictionary<string, string> { ["courseId"] = row.CourseID },
    };

    private static SearchItemDto ToMajorItem(SearchMajorRow row) => new()
    {
        ID = $"major:{row.MajorID}",
        Title = row.MajorName,
        Subtitle = $"专业编号 {row.MajorID}",
        Route = "/basic/major",
        Query = new Dictionary<string, string> { ["keyword"] = row.MajorName },
    };

    private static SearchItemDto ToAccountItem(SearchUserRow row)
    {
        var route = row.RoleName == RoleNames.Teacher ? "/system/teacher" : "/system/admin";
        return new SearchItemDto
        {
            ID = $"account:{row.UserID}",
            Title = row.Name,
            Subtitle = $"{row.RoleName} · 登录名 {row.LoginName}",
            Meta = row.IsAvailable ? "启用" : "停用",
            Route = route,
            Query = new Dictionary<string, string> { ["keyword"] = row.LoginName },
        };
    }

    private static SearchItemDto ToAnnouncementItem(Announcement row) => new()
    {
        ID = $"announcement:{row.AnnouncementID}",
        Title = row.Title,
        Subtitle = $"{row.Category} · {row.PublisherName} · {(row.PublishedAt ?? row.UpdatedAt):yyyy-MM-dd}",
        Meta = row.Status switch
        {
            "Draft" => "草稿",
            "Published" => "已发布",
            "Withdrawn" => "已撤回",
            _ => row.Status,
        },
        Route = "/notice",
        Query = new Dictionary<string, string> { ["id"] = row.AnnouncementID.ToString() },
    };

    private static SearchItemDto ToScoreItem(StudentCourseRow row) => new()
    {
        ID = $"score:{row.CourseID}",
        Title = row.CourseName,
        Subtitle = $"{row.CourseID} · {(row.HasVisibleMark ? $"已出分 {row.VisibleMark}" : "待出分")} · {CreditText(row.Credit)} 学分",
        Meta = row.InPlan ? "计划内" : "计划外",
        Route = "/score/transcript",
        Query = new Dictionary<string, string> { ["courseId"] = row.CourseID },
    };

    private static string CreditText(decimal? credit) => credit?.ToString("0.##") ?? "0";

    private static bool Contains(string? source, string keyword) =>
        source is not null && source.Contains(keyword, StringComparison.OrdinalIgnoreCase);
}
