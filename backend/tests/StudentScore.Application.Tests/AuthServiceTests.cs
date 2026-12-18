using StudentScore.Application.Dtos.Auth;
using StudentScore.Application.Services;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;

namespace StudentScore.Application.Tests;

/// <summary>
/// 登录认证服务单元测试：使用内存仓储与伪造 JWT，验证认证规则与错误码。
/// </summary>
public class AuthServiceTests
{
    private const string StudentPassword = "2026001@123";

    private static (AuthService Service, InMemoryUserRepository Users, FakeCurrentUser Current) CreateService(
        bool available = true,
        bool withRole = true,
        string password = StudentPassword)
    {
        var users = new InMemoryUserRepository();
        users.Roles.Add(new Roles { RoleID = 3, RoleName = RoleNames.Student });
        users.Users.Add(new Users
        {
            UserID = 5,
            LoginName = "2026001",
            Password = PasswordHasher.Hash(password),
            Name = "王小明",
            IsAvailable = available,
        });
        if (withRole)
        {
            users.UserRoles[5] = 3;
        }

        var current = new FakeCurrentUser();
        var service = new AuthService(users, current, new FakeJwtTokenGenerator(), new LoginAttemptLimiter());
        return (service, users, current);
    }

    [Fact]
    public async Task Login_正确账号密码_返回令牌与学生学号()
    {
        var (service, _, _) = CreateService();

        var result = await service.LoginAsync(new LoginRequest
        {
            LoginName = "2026001",
            Password = StudentPassword,
        });

        Assert.Equal("token-for-2026001", result.Token);
        Assert.Equal("2026001", result.Sno);
        Assert.Equal(RoleNames.Student, result.RoleName);
        Assert.Equal("王小明", result.Name);
    }

    [Fact]
    public async Task Login_密码错误_抛出401()
    {
        var (service, _, _) = CreateService();

        var exception = await Assert.ThrowsAsync<BusinessException>(() => service.LoginAsync(new LoginRequest
        {
            LoginName = "2026001",
            Password = "wrong-password",
        }));

        Assert.Equal(401, exception.StatusCode);
        Assert.Contains("登录名或密码错误", exception.Message);
    }

    [Fact]
    public async Task Login_账号停用_抛出403()
    {
        var (service, _, _) = CreateService(available: false);

        var exception = await Assert.ThrowsAsync<BusinessException>(() => service.LoginAsync(new LoginRequest
        {
            LoginName = "2026001",
            Password = StudentPassword,
        }));

        Assert.Equal(403, exception.StatusCode);
        Assert.Contains("停用", exception.Message);
    }

    [Fact]
    public async Task Login_未分配角色_抛出异常()
    {
        var (service, _, _) = CreateService(withRole: false);

        var exception = await Assert.ThrowsAsync<BusinessException>(() => service.LoginAsync(new LoginRequest
        {
            LoginName = "2026001",
            Password = StudentPassword,
        }));

        Assert.Contains("未分配角色", exception.Message);
    }

    [Fact]
    public async Task ChangePassword_新密码过短_拒绝修改()
    {
        var (service, users, current) = CreateService();
        current.UserId = 5;

        var exception = await Assert.ThrowsAsync<BusinessException>(() =>
            service.ChangePasswordAsync(new ChangePasswordRequest
            {
                OldPassword = StudentPassword,
                NewPassword = "12345",
            }));

        Assert.Contains("不能少于 6 位", exception.Message);
        // 拒绝修改后，存储的仍是原密码的哈希，且不等于明文。
        Assert.True(PasswordHasher.Verify(users.Users[0].Password, StudentPassword));
        Assert.NotEqual(StudentPassword, users.Users[0].Password);
    }

    [Fact]
    public async Task ChangePassword_原密码错误_拒绝修改()
    {
        var (service, _, current) = CreateService();
        current.UserId = 5;

        var exception = await Assert.ThrowsAsync<BusinessException>(() =>
            service.ChangePasswordAsync(new ChangePasswordRequest
            {
                OldPassword = "not-my-password",
                NewPassword = "new-password-123",
            }));

        Assert.Contains("原密码不正确", exception.Message);
    }

    [Fact]
    public async Task ChangePassword_正确旧密码_更新为新密码()
    {
        var (service, users, current) = CreateService();
        current.UserId = 5;

        await service.ChangePasswordAsync(new ChangePasswordRequest
        {
            OldPassword = StudentPassword,
            NewPassword = "new-password-123",
        });

        // 落库的是新密码的哈希：可校验新密码、旧密码失效，且存储值不等于明文。
        var stored = users.Users[0].Password;
        Assert.True(PasswordHasher.Verify(stored, "new-password-123"));
        Assert.False(PasswordHasher.Verify(stored, StudentPassword));
        Assert.NotEqual("new-password-123", stored);
    }

    [Fact]
    public async Task GetProfile_返回当前用户信息且令牌为空()
    {
        var (service, _, current) = CreateService();
        current.UserId = 5;

        var result = await service.GetProfileAsync();

        Assert.Equal(string.Empty, result.Token);
        Assert.Equal("2026001", result.Sno);
        Assert.Equal(RoleNames.Student, result.RoleName);
    }

    [Fact]
    public async Task GetProfile_未登录_抛出401()
    {
        var (service, _, _) = CreateService();

        var exception = await Assert.ThrowsAsync<BusinessException>(() => service.GetProfileAsync());

        Assert.Equal(401, exception.StatusCode);
    }
}