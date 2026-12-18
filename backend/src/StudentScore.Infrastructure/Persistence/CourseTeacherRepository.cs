using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>任课关系仓储实现。</summary>
public sealed class CourseTeacherRepository(ISqlSugarClient db) : ICourseTeacherRepository
{
    public async Task<IReadOnlyList<long>> GetTeacherIdsByCourseAsync(string courseId) =>
        await db.Queryable<CourseTeacher>()
            .Where(x => x.CourseID == courseId)
            .OrderBy(x => x.TeacherUserID)
            .Select(x => x.TeacherUserID)
            .ToListAsync();

    public async Task<IReadOnlyList<string>> GetCourseIdsByTeacherAsync(long teacherUserId) =>
        await db.Queryable<CourseTeacher>()
            .Where(x => x.TeacherUserID == teacherUserId)
            .OrderBy(x => x.CourseID)
            .Select(x => x.CourseID)
            .ToListAsync();

    public async Task<bool> ExistsAsync(string courseId, long teacherUserId) =>
        await db.Queryable<CourseTeacher>()
            .AnyAsync(x => x.CourseID == courseId && x.TeacherUserID == teacherUserId);

    public async Task<IReadOnlyList<CourseTeacherRow>> GetAllWithUserAsync()
    {
        return await db.Queryable<CourseTeacher>()
            .InnerJoin<Users>((ct, u) => ct.TeacherUserID == u.UserID)
            .OrderBy((ct, u) => u.UserID)
            .Select((ct, u) => new CourseTeacherRow
            {
                CourseID = ct.CourseID,
                UserID = u.UserID,
                LoginName = u.LoginName,
                Name = u.Name,
            })
            .ToListAsync();
    }

    public async Task ReplaceAsync(string courseId, IReadOnlyList<long> teacherUserIds)
    {
        await db.Deleteable<CourseTeacher>().Where(x => x.CourseID == courseId).ExecuteCommandAsync();
        if (teacherUserIds.Count == 0) return;

        var rows = teacherUserIds
            .Distinct()
            .Select(uid => new CourseTeacher { CourseID = courseId, TeacherUserID = uid })
            .ToList();
        await db.Insertable(rows).ExecuteCommandAsync();
    }

    public async Task DeleteByCourseAsync(string courseId) =>
        await db.Deleteable<CourseTeacher>().Where(x => x.CourseID == courseId).ExecuteCommandAsync();
}