using StudentScore.Domain.ReadModels;

namespace StudentScore.Domain.Repositories;

/// <summary>全局搜索专用只读查询接口（按角色在应用层组合）。</summary>
public interface ISearchRepository
{
    Task<IReadOnlyList<SearchStudentRow>> SearchStudentsAsync(string keyword, int max);

    Task<IReadOnlyList<SearchCourseRow>> SearchCoursesAsync(string keyword, int max);

    Task<IReadOnlyList<SearchMajorRow>> SearchMajorsAsync(string keyword, int max);

    /// <summary>检索教师与系统管理员账号（登录名 / 姓名匹配）。</summary>
    Task<IReadOnlyList<SearchUserRow>> SearchAccountsAsync(string keyword, int max);
}