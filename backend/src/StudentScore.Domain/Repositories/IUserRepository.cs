using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;

namespace StudentScore.Domain.Repositories;

/// <summary>用户与角色关联的仓储接口。</summary>
public interface IUserRepository
{
    Task<Users?> GetByLoginNameAsync(string loginName);

    Task<Users?> GetByIdAsync(long userId);

    Task AddAsync(Users user);

    Task UpdateAsync(Users user);

    Task DeleteAsync(long userId);

    Task<bool> ExistsLoginNameAsync(string loginName);

    Task<long> GetRoleIdAsync(string roleName);

    Task<string?> GetRoleNameAsync(long userId);

    Task AddUserRoleAsync(long userId, long roleId);

    Task DeleteUserRolesAsync(long userId);

    Task<IReadOnlyList<UserRow>> GetByRoleAsync(string roleName);

    Task<int> CountByRoleAsync(string roleName);

    Task<string?> GetMaxTeacherLoginNameAsync();
}