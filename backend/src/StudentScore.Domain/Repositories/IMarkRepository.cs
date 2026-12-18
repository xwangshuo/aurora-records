using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;

namespace StudentScore.Domain.Repositories;

/// <summary>成绩（选课）聚合的仓储接口。</summary>
public interface IMarkRepository
{
    Task<IReadOnlyList<StudentCourseRow>> GetByStudentAsync(string sno);

    Task<IReadOnlyList<AvailableCourseRow>> GetAvailableCoursesAsync(string sno);

    Task<bool> ExistsAsync(string sno, string courseId);

    Task AddAsync(string sno, string courseId);

    Task DeleteAsync(string sno, string courseId);

    Task<int?> GetScoreAsync(string sno, string courseId);

    Task<IReadOnlyList<CourseProgressRow>> GetCourseProgressAsync();

    Task<IReadOnlyList<CourseStudentRow>> GetStudentsByCourseAsync(string courseId);

    Task UpdateScoreAsync(string sno, string courseId, int? mark);

    Task DeleteByStudentAsync(string sno);

    Task<int> CountAsync();

    Task<int> CountGradedAsync();

    Task<decimal> GetAverageScoreAsync();

    Task<IReadOnlyList<CourseEnrollmentRow>> GetCourseEnrollmentsAsync(string majorId);

    /// <summary>为某专业全部学生补齐指定课程的计划记录（已存在的跳过），返回新增条数。</summary>
    Task<int> AddMissingForMajorAsync(string majorId, string courseId);

    /// <summary>按专业培养计划为新学生建立全部计划课程的 Mark 记录，返回新增条数。</summary>
    Task<int> AddPlanForStudentAsync(string majorId, string sno);

    /// <summary>
    /// 转专业时移除该生在原专业培养计划内的无成绩记录，保留已有成绩记录，返回移除条数。
    /// </summary>
    Task<int> RemovePlanForStudentAsync(string oldMajorId, string sno);

    Task<int> DeleteNoScoreAsync(string majorId, string courseId);

    Task<IReadOnlyList<StudentMarkRow>> GetStudentsByMajorCourseAsync(string majorId, string courseId);

    Task<ScoreDistributionRow> GetDistributionAsync();

    Task<IReadOnlyList<NameValueDecimalRow>> GetMajorAveragesAsync();

    Task<IReadOnlyList<NameValueRow>> GetSelectionsByCourseAsync();

    Task<IReadOnlyList<CourseAnalysisRow>> GetCourseAnalysisAsync();

    /// <summary>
    /// 按学生聚合学业数据：已出分门数、挂科门数、平均分、已获学分与总学分。
    /// 使用 LEFT JOIN，保证没有成绩的学生也会返回（AverageScore 为 0）。
    /// </summary>
    Task<IReadOnlyList<StudentAcademicRow>> GetStudentAcademicsAsync();

    /// <summary>
    /// 按学生聚合其在指定课程集合内的学业数据（教师视角「我的教学班」看板用）。
    /// 课程集合为空时返回空列表。
    /// </summary>
    Task<IReadOnlyList<StudentAcademicRow>> GetStudentAcademicsByCoursesAsync(IReadOnlyList<string> courseIds);
}