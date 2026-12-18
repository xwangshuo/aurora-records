using StudentScore.Application.Abstractions;
using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Students;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.ReadModels;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>学生管理服务：学生基本信息、登录账号的创建与重置、级联删除。</summary>
public sealed class StudentService(
    IStudentRepository students,
    IMarkRepository marks,
    IMajorRepository majors,
    IUserRepository users,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork)
{
    public async Task<PagedResult<StudentDto>> GetPagedAsync(StudentQuery query)
    {
        var (total, items) = await students.GetPagedAsync(
            query.Keyword?.Trim(), query.MajorID, query.Gender, query.Page, query.PageSize);

        return PagedResult<StudentDto>.Of(total, items.Select(ToDto).ToList());
    }

    public async Task<StudentDto> GetBySnoAsync(string sno)
    {
        var row = await students.GetDetailAsync(sno)
            ?? throw new BusinessException("学生不存在。");
        return ToDto(row);
    }

    public async Task<StudentDto> GetMeAsync()
    {
        var sno = currentUser.Sno
            ?? throw new BusinessException("仅学生账号可以查看本人信息。", 403);

        return await GetBySnoAsync(sno);
    }

    public async Task CreateAsync(CreateStudentRequest request)
    {
        var sno = request.Sno.Trim();
        var name = request.Name.Trim();

        if (!await majors.ExistsAsync(request.MajorID))
        {
            throw new BusinessException("所选专业不存在。");
        }

        if (await students.ExistsAsync(sno))
        {
            throw new BusinessException($"学号「{sno}」已存在。");
        }

        if (request.CreateAccount && await users.ExistsLoginNameAsync(sno))
        {
            throw new BusinessException($"登录名「{sno}」已被占用。");
        }

        var password = string.IsNullOrWhiteSpace(request.Password)
            ? $"{sno}@123"
            : request.Password.Trim();

        if (request.CreateAccount && password.Length < 6)
        {
            throw new BusinessException("初始密码长度不能少于 6 位。");
        }

        var student = new Student
        {
            Sno = sno,
            Name = name,
            Gender = NormalizeGender(request.Gender),
            Birthday = request.Birthday,
            MajorID = request.MajorID,
        };

        await unitOfWork.BeginTransactionAsync();
        try
        {
            await students.AddAsync(student);

            // 按专业培养计划为该生建立“应修课程”记录（Mark 行，成绩为 NULL）。
            await marks.AddPlanForStudentAsync(request.MajorID, sno);

            if (request.CreateAccount)
            {
                var roleId = await users.GetRoleIdAsync(RoleNames.Student);
                var user = new Users
                {
                    UserID = IdHelper.NextUserId(),
                    LoginName = sno,
                    Password = PasswordHasher.Hash(password),
                    Name = name,
                    IsAvailable = true,
                };
                await users.AddAsync(user);
                await users.AddUserRoleAsync(user.UserID, roleId);
            }

            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }

    public async Task UpdateAsync(string sno, UpdateStudentRequest request)
    {
        var student = await students.GetBySnoAsync(sno)
            ?? throw new BusinessException("学生不存在。");

        if (!await majors.ExistsAsync(request.MajorID))
        {
            throw new BusinessException("所选专业不存在。");
        }

        var oldMajorId = student.MajorID;
        var majorChanged = !string.Equals(oldMajorId, request.MajorID, StringComparison.Ordinal);
        var name = request.Name.Trim();

        await unitOfWork.BeginTransactionAsync();
        try
        {
            student.Name = name;
            student.Gender = NormalizeGender(request.Gender);
            student.Birthday = request.Birthday;
            student.MajorID = request.MajorID;
            await students.UpdateAsync(student);

            // 转专业：先移除原专业培养计划内的无成绩记录（已出成绩的保留），再补齐新专业计划课程。
            if (majorChanged)
            {
                await marks.RemovePlanForStudentAsync(oldMajorId, sno);
                await marks.AddPlanForStudentAsync(request.MajorID, sno);
            }

            // 学生已建账号时，同步用户表中的姓名，避免成绩单/导航栏显示旧姓名。
            var account = await users.GetByLoginNameAsync(sno);
            if (account is not null && account.Name != name)
            {
                account.Name = name;
                await users.UpdateAsync(account);
            }

            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }

    public async Task DeleteAsync(string sno)
    {
        if (!await students.ExistsAsync(sno))
        {
            throw new BusinessException("学生不存在。");
        }

        var account = await users.GetByLoginNameAsync(sno);

        await unitOfWork.BeginTransactionAsync();
        try
        {
            if (account is not null)
            {
                await users.DeleteUserRolesAsync(account.UserID);
                await users.DeleteAsync(account.UserID);
            }

            await marks.DeleteByStudentAsync(sno);
            await students.DeleteAsync(sno);
            await unitOfWork.CommitAsync();
        }
        catch
        {
            await unitOfWork.RollbackAsync();
            throw;
        }
    }

    public async Task ResetPasswordAsync(string sno, ResetPasswordRequest request)
    {
        if (!await students.ExistsAsync(sno))
        {
            throw new BusinessException("学生不存在。");
        }

        var account = await users.GetByLoginNameAsync(sno)
            ?? throw new BusinessException("该学生尚未创建登录账号，无法重置密码。");

        var password = string.IsNullOrWhiteSpace(request.NewPassword)
            ? $"{sno}@123"
            : request.NewPassword.Trim();

        if (password.Length < 6)
        {
            throw new BusinessException("新密码长度不能少于 6 位。");
        }

        account.Password = PasswordHasher.Hash(password);
        await users.UpdateAsync(account);
    }

    private static string? NormalizeGender(string? gender)
    {
        if (string.IsNullOrWhiteSpace(gender))
        {
            return null;
        }

        var value = gender.Trim();
        if (value is not ("男" or "女"))
        {
            throw new BusinessException("性别只能为「男」或「女」。");
        }

        return value;
    }

    private static StudentDto ToDto(StudentDetailRow row) => new()
    {
        Sno = row.Sno,
        Name = row.Name,
        Gender = row.Gender,
        Birthday = row.Birthday,
        MajorID = row.MajorID,
        MajorName = row.MajorName ?? string.Empty,
        HasAccount = row.HasAccount,
        MarkCount = row.MarkCount,
    };
}