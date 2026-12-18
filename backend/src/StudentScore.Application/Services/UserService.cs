using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Users;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>教师/管理员账号与角色管理服务。</summary>
public sealed class UserService(
    IUserRepository users,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
{
    public async Task<List<UserItemDto>> GetByRoleAsync(string roleName)
    {
        var rows = await users.GetByRoleAsync(roleName);
        return rows.Select(ToDto).ToList();
    }

    public async Task CreateTeacherAsync(CreateTeacherRequest request)
    {
        var loginName = request.LoginName.Trim();
        if (!IdHelper.IsFixedLengthDigits(loginName, 4))
        {
            throw new BusinessException("工号必须为 4 位数字。");
        }

        await EnsureLoginNameAvailableAsync(loginName);
        var password = string.IsNullOrWhiteSpace(request.Password)
            ? $"{loginName}@123"
            : request.Password.Trim();
        EnsurePassword(password);

        var roleId = await RequireRoleIdAsync(RoleNames.Teacher);

        await unitOfWork.BeginTransactionAsync();
        try
        {
            var user = new Users
            {
                UserID = IdHelper.NextUserId(),
                LoginName = loginName,
                Password = PasswordHasher.Hash(password),
                Name = request.Name.Trim(),
                IsAvailable = request.IsAvailable,
            };

            await users.AddAsync(user);
            await users.AddUserRoleAsync(user.UserID, roleId);
            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }

    public async Task UpdateTeacherAsync(UpdateTeacherRequest request)
    {
        var user = await GetUserWithRoleAsync(request.UserID, RoleNames.Teacher);
        var loginName = request.LoginName.Trim();

        if (!string.Equals(loginName, user.LoginName, StringComparison.Ordinal)
            && await users.ExistsLoginNameAsync(loginName))
        {
            throw new BusinessException($"工号「{loginName}」已被使用。");
        }

        user.LoginName = loginName;
        user.Name = request.Name.Trim();
        user.IsAvailable = request.IsAvailable;
        await users.UpdateAsync(user);
    }

    public async Task CreateAdminAsync(CreateAdminRequest request)
    {
        var loginName = request.LoginName.Trim();
        await EnsureLoginNameAvailableAsync(loginName);

        var password = string.IsNullOrWhiteSpace(request.Password)
            ? $"{loginName}@123"
            : request.Password.Trim();
        EnsurePassword(password);

        var roleId = await RequireRoleIdAsync(RoleNames.Admin);

        await unitOfWork.BeginTransactionAsync();
        try
        {
            var user = new Users
            {
                UserID = IdHelper.NextUserId(),
                LoginName = loginName,
                Password = PasswordHasher.Hash(password),
                Name = request.Name.Trim(),
                IsAvailable = request.IsAvailable,
            };

            await users.AddAsync(user);
            await users.AddUserRoleAsync(user.UserID, roleId);
            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }

    public async Task UpdateAdminAsync(UpdateAdminRequest request)
    {
        var user = await GetUserWithRoleAsync(request.UserID, RoleNames.Admin);
        var loginName = request.LoginName.Trim();

        if (!string.Equals(loginName, user.LoginName, StringComparison.Ordinal)
            && await users.ExistsLoginNameAsync(loginName))
        {
            throw new BusinessException($"登录名「{loginName}」已被使用。");
        }

        user.LoginName = loginName;
        user.Name = request.Name.Trim();
        user.IsAvailable = request.IsAvailable;
        await users.UpdateAsync(user);
    }

    public async Task DeleteAsync(long userId)
    {
        if (currentUser.UserId == userId)
        {
            throw new BusinessException("不能删除当前登录的账号。");
        }

        var user = await users.GetByIdAsync(userId)
            ?? throw new BusinessException("账号不存在。");

        var roleName = await users.GetRoleNameAsync(userId);
        if (roleName is not (RoleNames.Teacher or RoleNames.Admin))
        {
            throw new BusinessException("学生账号请在学生管理中维护。");
        }

        await unitOfWork.BeginTransactionAsync();
        try
        {
            await users.DeleteUserRolesAsync(user.UserID);
            await users.DeleteAsync(user.UserID);
            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }

    public async Task ResetPasswordAsync(long userId, ResetUserPasswordRequest request)
    {
        var user = await users.GetByIdAsync(userId)
            ?? throw new BusinessException("账号不存在。");

        var password = string.IsNullOrWhiteSpace(request.NewPassword)
            ? $"{user.LoginName}@123"
            : request.NewPassword.Trim();
        EnsurePassword(password);

        user.Password = PasswordHasher.Hash(password);
        await users.UpdateAsync(user);
    }

    public async Task ToggleAvailableAsync(long userId)
    {
        if (currentUser.UserId == userId)
        {
            throw new BusinessException("不能停用当前登录的账号。");
        }

        var user = await users.GetByIdAsync(userId)
            ?? throw new BusinessException("账号不存在。");

        user.IsAvailable = !user.IsAvailable;
        await users.UpdateAsync(user);
    }

    private async Task<Users> GetUserWithRoleAsync(long userId, string expectedRole)
    {
        var user = await users.GetByIdAsync(userId)
            ?? throw new BusinessException("账号不存在。");

        var roleName = await users.GetRoleNameAsync(userId);
        if (roleName != expectedRole)
        {
            throw new BusinessException($"该账号不是「{expectedRole}」角色。");
        }

        return user;
    }

    private async Task EnsureLoginNameAvailableAsync(string loginName)
    {
        if (await users.ExistsLoginNameAsync(loginName))
        {
            throw new BusinessException($"登录名「{loginName}」已被使用。");
        }
    }

    private static void EnsurePassword(string password)
    {
        if (password.Length < 6)
        {
            throw new BusinessException("密码长度不能少于 6 位。");
        }
    }

    private async Task<long> RequireRoleIdAsync(string roleName)
    {
        var roleId = await users.GetRoleIdAsync(roleName);
        return roleId > 0
            ? roleId
            : throw new BusinessException($"系统角色「{roleName}」不存在，请先执行数据库初始化脚本。");
    }

    private static UserItemDto ToDto(Domain.ReadModels.UserRow row) => new()
    {
        UserID = row.UserID,
        LoginName = row.LoginName,
        Name = row.Name,
        RoleName = row.RoleName,
        IsAvailable = row.IsAvailable,
    };
}