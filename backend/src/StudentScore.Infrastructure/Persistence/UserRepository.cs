using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>用户与角色关联仓储实现。</summary>
public sealed class UserRepository(ISqlSugarClient db) : IUserRepository
{
    public async Task<Users?> GetByLoginNameAsync(string loginName) =>
        await db.Queryable<Users>().Where(u => u.LoginName == loginName).FirstAsync();

    public async Task<Users?> GetByIdAsync(long userId) =>
        await db.Queryable<Users>().Where(u => u.UserID == userId).FirstAsync();

    public async Task AddAsync(Users user) => await db.Insertable(user).ExecuteCommandAsync();

    public async Task UpdateAsync(Users user) => await db.Updateable(user).ExecuteCommandAsync();

    public async Task DeleteAsync(long userId) =>
        await db.Deleteable<Users>().Where(u => u.UserID == userId).ExecuteCommandAsync();

    public async Task<bool> ExistsLoginNameAsync(string loginName) =>
        await db.Queryable<Users>().AnyAsync(u => u.LoginName == loginName);

    public async Task<long> GetRoleIdAsync(string roleName)
    {
        var role = await db.Queryable<Roles>().Where(r => r.RoleName == roleName).FirstAsync();
        return role?.RoleID ?? 0;
    }

    public async Task<string?> GetRoleNameAsync(long userId)
    {
        const string sql = """
            SELECT TOP 1 r.RoleName
            FROM UsersInRoles ur
            INNER JOIN Roles r ON r.RoleID = ur.RoleID
            WHERE ur.UserID = @userId;
            """;
        var names = await db.Ado.SqlQueryAsync<string>(sql, new SugarParameter("@userId", userId));
        return names.FirstOrDefault();
    }

    public async Task AddUserRoleAsync(long userId, long roleId) =>
        await db.Insertable(new UsersInRoles { UserID = userId, RoleID = roleId }).ExecuteCommandAsync();

    public async Task DeleteUserRolesAsync(long userId) =>
        await db.Deleteable<UsersInRoles>().Where(ur => ur.UserID == userId).ExecuteCommandAsync();

    public async Task<IReadOnlyList<UserRow>> GetByRoleAsync(string roleName)
    {
        const string sql = """
            SELECT u.UserID, u.LoginName, u.Name, r.RoleName, u.IsAvailable
            FROM Users u
            INNER JOIN UsersInRoles ur ON ur.UserID = u.UserID
            INNER JOIN Roles r ON r.RoleID = ur.RoleID
            WHERE r.RoleName = @roleName
            ORDER BY u.LoginName;
            """;
        return await db.Ado.SqlQueryAsync<UserRow>(sql, new SugarParameter("@roleName", roleName));
    }

    public async Task<int> CountByRoleAsync(string roleName)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM Users u
            INNER JOIN UsersInRoles ur ON ur.UserID = u.UserID
            INNER JOIN Roles r ON r.RoleID = ur.RoleID
            WHERE r.RoleName = @roleName;
            """;
        return Convert.ToInt32(await db.Ado.GetScalarAsync(sql, new SugarParameter("@roleName", roleName)));
    }

    public async Task<string?> GetMaxTeacherLoginNameAsync()
    {
        const string sql = """
            SELECT MAX(u.LoginName)
            FROM Users u
            INNER JOIN UsersInRoles ur ON ur.UserID = u.UserID
            INNER JOIN Roles r ON r.RoleID = ur.RoleID
            WHERE r.RoleName = @roleName;
            """;
        return Convert.ToString(await db.Ado.GetScalarAsync(sql, new SugarParameter("@roleName", "教师")));
    }
}