using StudentScore.Domain.ReadModels;

namespace StudentScore.Domain.Repositories;

/// <summary>任课关系仓储接口。</summary>
public interface ICourseTeacherRepository
{
    /// <summary>某门课程的全部任课教师用户编号。</summary>
    Task<IReadOnlyList<long>> GetTeacherIdsByCourseAsync(string courseId);

    /// <summary>某位教师任课的全部课程编号。</summary>
    Task<IReadOnlyList<string>> GetCourseIdsByTeacherAsync(long teacherUserId);

    Task<bool> ExistsAsync(string courseId, long teacherUserId);

    /// <summary>全部任课关系（含教师登录名与姓名），用于课程列表展示。</summary>
    Task<IReadOnlyList<CourseTeacherRow>> GetAllWithUserAsync();

    /// <summary>整组替换某门课程的任课教师（先删后插）。</summary>
    Task ReplaceAsync(string courseId, IReadOnlyList<long> teacherUserIds);

    Task DeleteByCourseAsync(string courseId);
}