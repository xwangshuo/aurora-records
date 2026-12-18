using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Auth;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Tests;

/// <summary>内存版用户仓储，用于服务层单元测试，不依赖数据库。</summary>
internal sealed class InMemoryUserRepository : IUserRepository
{
    public List<Users> Users { get; } = [];
    public Dictionary<long, long> UserRoles { get; } = [];
    public List<Roles> Roles { get; } = [];

    public Task<Users?> GetByLoginNameAsync(string loginName) =>
        Task.FromResult(Users.FirstOrDefault(u => u.LoginName == loginName));

    public Task<Users?> GetByIdAsync(long userId) =>
        Task.FromResult(Users.FirstOrDefault(u => u.UserID == userId));

    public Task AddAsync(Users user)
    {
        Users.Add(user);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Users user) => Task.CompletedTask;

    public Task DeleteAsync(long userId)
    {
        Users.RemoveAll(u => u.UserID == userId);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsLoginNameAsync(string loginName) =>
        Task.FromResult(Users.Any(u => u.LoginName == loginName));

    public Task<long> GetRoleIdAsync(string roleName) =>
        Task.FromResult(Roles.FirstOrDefault(r => r.RoleName == roleName)?.RoleID ?? 0);

    public Task<string?> GetRoleNameAsync(long userId)
    {
        if (!UserRoles.TryGetValue(userId, out var roleId))
        {
            return Task.FromResult<string?>(null);
        }

        return Task.FromResult(Roles.FirstOrDefault(r => r.RoleID == roleId)?.RoleName);
    }

    public Task AddUserRoleAsync(long userId, long roleId)
    {
        UserRoles[userId] = roleId;
        return Task.CompletedTask;
    }

    public Task DeleteUserRolesAsync(long userId)
    {
        UserRoles.Remove(userId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UserRow>> GetByRoleAsync(string roleName) =>
        Task.FromResult<IReadOnlyList<UserRow>>([]);

    public Task<int> CountByRoleAsync(string roleName) => Task.FromResult(0);

    public Task<string?> GetMaxTeacherLoginNameAsync() => Task.FromResult<string?>(null);
}

/// <summary>伪造当前登录用户。</summary>
internal sealed class FakeCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => UserId.HasValue;
    public long? UserId { get; set; }
    public string? LoginName { get; set; }
    public string? Name { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string? Sno { get; set; }
}

/// <summary>伪造 JWT 生成器：返回可预期的固定字符串，便于断言。</summary>
internal sealed class FakeJwtTokenGenerator : IJwtTokenGenerator
{
    public string GenerateToken(LoginResponse user) => $"token-for-{user.LoginName}";
}