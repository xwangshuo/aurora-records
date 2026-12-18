using StudentScore.Application.Abstractions;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>
/// 课程数据范围判定：管理员可见全校；教师仅可见本人任课课程（CourseTeacher 关系）；其余角色无管理权限。
/// </summary>
public static class CourseAccess
{
    public static bool IsAdmin(ICurrentUser user) => user.RoleName == RoleNames.Admin;

    public static bool IsTeacher(ICurrentUser user) => user.RoleName == RoleNames.Teacher;

    public static bool IsStudent(ICurrentUser user) => user.RoleName == RoleNames.Student;

    /// <summary>当前用户能否管理（读取名单/统计/花名册、保存或提交成绩等）该课程。</summary>
    public static async Task<bool> CanManageAsync(
        ICourseTeacherRepository courseTeachers, ICurrentUser user, string courseId)
    {
        if (IsAdmin(user)) return true;
        if (!IsTeacher(user) || user.UserId is not long userId) return false;
        return await courseTeachers.ExistsAsync(courseId, userId);
    }

    /// <summary>不能管理该课程时抛出 403 业务异常。</summary>
    public static async Task EnsureCanManageAsync(
        ICourseTeacherRepository courseTeachers, ICurrentUser user, string courseId)
    {
        if (!await CanManageAsync(courseTeachers, user, courseId))
        {
            throw new BusinessException("您不是该课程的任课教师，无权操作该课程。", 403);
        }
    }

    /// <summary>
    /// 当前用户的课程数据范围：管理员返回 null（不限）；教师返回本人任课课程编号列表；
    /// 其他角色返回空列表（无任何课程数据范围）。
    /// </summary>
    public static async Task<IReadOnlyList<string>?> GetScopedCourseIdsAsync(
        ICourseTeacherRepository courseTeachers, ICurrentUser user)
    {
        if (IsAdmin(user)) return null;
        if (IsTeacher(user) && user.UserId is long userId)
        {
            return await courseTeachers.GetCourseIdsByTeacherAsync(userId);
        }

        return [];
    }
}