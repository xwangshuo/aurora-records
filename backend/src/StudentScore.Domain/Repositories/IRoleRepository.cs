using StudentScore.Domain.Entities;

namespace StudentScore.Domain.Repositories;

/// <summary>角色字典仓储接口。</summary>
public interface IRoleRepository
{
    Task<Roles?> GetByNameAsync(string roleName);

    Task<Roles?> GetByIdAsync(long roleId);
}