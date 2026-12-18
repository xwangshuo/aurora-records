using SqlSugar;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>角色字典仓储实现。</summary>
public sealed class RoleRepository(ISqlSugarClient db) : IRoleRepository
{
    public async Task<Roles?> GetByNameAsync(string roleName) =>
        await db.Queryable<Roles>().Where(r => r.RoleName == roleName).FirstAsync();

    public async Task<Roles?> GetByIdAsync(long roleId) =>
        await db.Queryable<Roles>().Where(r => r.RoleID == roleId).FirstAsync();
}