using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>系统设置键值对（当前学期、选课时间窗口、选课学分上限等）。</summary>
[SugarTable("SystemSetting")]
public class SystemSetting
{
    [SugarColumn(ColumnName = "SettingKey", IsPrimaryKey = true, Length = 50)]
    public string SettingKey { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "SettingValue", Length = 500, IsNullable = true)]
    public string? SettingValue { get; set; }

    [SugarColumn(ColumnName = "UpdatedAt")]
    public DateTime UpdatedAt { get; set; }
}