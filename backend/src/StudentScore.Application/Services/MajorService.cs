using StudentScore.Application.Common;
using StudentScore.Application.Dtos.Majors;
using StudentScore.Domain.Common;
using StudentScore.Domain.Entities;
using StudentScore.Domain.Repositories;

namespace StudentScore.Application.Services;

/// <summary>专业管理服务。</summary>
public sealed class MajorService(IMajorRepository majors)
{
    public async Task<PagedResult<MajorDto>> GetPagedAsync(int page, int pageSize, string? keyword)
    {
        var (total, items) = await majors.GetPagedAsync(keyword?.Trim(), page, pageSize);
        return PagedResult<MajorDto>.Of(total, items.Select(ToDto).ToList());
    }

    public async Task<List<MajorDto>> GetAllAsync()
    {
        var items = await majors.GetAllAsync();
        return items.Select(ToDto).ToList();
    }

    public async Task<string> CreateAsync(CreateMajorRequest request)
    {
        var name = request.MajorName.Trim();
        var majorId = request.MajorID?.Trim();

        if (string.IsNullOrEmpty(majorId))
        {
            majorId = IdHelper.NextSerial(await majors.GetMaxIdAsync(), 4);
        }
        else if (!IdHelper.IsFixedLengthDigits(majorId, 4))
        {
            throw new BusinessException("专业编号必须为 4 位数字。");
        }

        if (await majors.ExistsAsync(majorId))
        {
            throw new BusinessException($"专业编号「{majorId}」已存在。");
        }

        await majors.AddAsync(new Major { MajorID = majorId, MajorName = name });
        return majorId;
    }

    public async Task UpdateAsync(string majorId, UpdateMajorRequest request)
    {
        var major = await majors.GetByIdAsync(majorId)
            ?? throw new BusinessException("专业不存在。");

        major.MajorName = request.MajorName.Trim();
        await majors.UpdateAsync(major);
    }

    public async Task DeleteAsync(string majorId)
    {
        if (!await majors.ExistsAsync(majorId))
        {
            throw new BusinessException("专业不存在。");
        }

        if (await majors.HasStudentsAsync(majorId))
        {
            throw new BusinessException("该专业下仍有学生，无法删除。");
        }

        await majors.DeleteAsync(majorId);
    }

    private static MajorDto ToDto(Major major) => new()
    {
        MajorID = major.MajorID,
        MajorName = major.MajorName,
    };
}