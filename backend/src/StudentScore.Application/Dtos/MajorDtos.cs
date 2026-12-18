using System.ComponentModel.DataAnnotations;

namespace StudentScore.Application.Dtos.Majors;

public sealed class CreateMajorRequest
{
    /// <summary>专业编号；为空时由后端按 4 位流水号自动生成。</summary>
    public string? MajorID { get; set; }

    [Required(ErrorMessage = "请输入专业名称。")]
    [MaxLength(50, ErrorMessage = "专业名称不能超过 50 个字符。")]
    public string MajorName { get; set; } = string.Empty;
}

public sealed class UpdateMajorRequest
{
    [Required(ErrorMessage = "请输入专业名称。")]
    [MaxLength(50, ErrorMessage = "专业名称不能超过 50 个字符。")]
    public string MajorName { get; set; } = string.Empty;
}

public sealed class MajorDto
{
    public string MajorID { get; set; } = string.Empty;

    public string MajorName { get; set; } = string.Empty;
}