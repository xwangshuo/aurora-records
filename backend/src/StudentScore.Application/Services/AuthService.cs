using StudentScore.Application.Abstractions;
using StudentScore.Application.Dtos.Auth;
using StudentScore.Domain.Common;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>登录认证与个人账号服务。</summary>
public sealed class AuthService(
    IUserRepository users,
    ICurrentUser currentUser,
    IJwtTokenGenerator jwt,
    LoginAttemptLimiter limiter)
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var loginName = request.LoginName.Trim();
        if (limiter.IsLocked(loginName, out var retryAfterSeconds))
        {
            var minutes = Math.Max(1, (int)Math.Ceiling(retryAfterSeconds / 60.0));
            throw new BusinessException($"登录失败次数过多，账号已临时锁定，请约 {minutes} 分钟后再试。", 429);
        }

        var user = await users.GetByLoginNameAsync(loginName);

        if (user is null || !PasswordHasher.Verify(user.Password, request.Password))
        {
            limiter.RecordFailure(loginName);
            throw new BusinessException("登录名或密码错误。", 401);
        }

        limiter.Reset(loginName);

        if (!user.IsAvailable)
        {
            throw new BusinessException("该账号已被停用，请联系管理员。", 403);
        }

        var roleName = await users.GetRoleNameAsync(user.UserID)
            ?? throw new BusinessException("该账号未分配角色，请联系管理员。", 500);

        var result = new LoginResponse
        {
            UserId = user.UserID,
            LoginName = user.LoginName,
            Name = user.Name,
            RoleName = roleName,
            Sno = roleName == RoleNames.Student ? user.LoginName : null,
        };
        result.Token = jwt.GenerateToken(result);
        return result;
    }

    public async Task<LoginResponse> GetProfileAsync()
    {
        var userId = currentUser.UserId
            ?? throw new BusinessException("登录已失效，请重新登录。", 401);

        var user = await users.GetByIdAsync(userId)
            ?? throw new BusinessException("登录已失效，请重新登录。", 401);

        var roleName = await users.GetRoleNameAsync(user.UserID)
            ?? throw new BusinessException("该账号未分配角色，请联系管理员。", 500);

        return new LoginResponse
        {
            Token = string.Empty,
            UserId = user.UserID,
            LoginName = user.LoginName,
            Name = user.Name,
            RoleName = roleName,
            Sno = roleName == RoleNames.Student ? user.LoginName : null,
        };
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request)
    {
        var userId = currentUser.UserId
            ?? throw new BusinessException("登录已失效，请重新登录。", 401);

        var user = await users.GetByIdAsync(userId)
            ?? throw new BusinessException("登录已失效，请重新登录。", 401);

        if (!PasswordHasher.Verify(user.Password, request.OldPassword))
        {
            throw new BusinessException("原密码不正确。");
        }

        var newPassword = request.NewPassword.Trim();
        if (newPassword.Length < 6)
        {
            throw new BusinessException("新密码长度不能少于 6 位。");
        }

        if (PasswordHasher.Verify(user.Password, newPassword))
        {
            throw new BusinessException("新密码不能与原密码相同。");
        }

        user.Password = PasswordHasher.Hash(newPassword);
        await users.UpdateAsync(user);
    }
}