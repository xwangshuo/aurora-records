using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>操作日志（审计）：记录登录与所有写操作的操作人、动作、结果、耗时与来源 IP。</summary>
[SugarTable("AuditLog")]
public class AuditLog
{
    [SugarColumn(ColumnName = "LogID", IsPrimaryKey = true, IsIdentity = true)]
    public long LogID { get; set; }

    [SugarColumn(ColumnName = "CreatedAt")]
    public DateTime CreatedAt { get; set; }

    [SugarColumn(ColumnName = "UserID", IsNullable = true)]
    public long? UserID { get; set; }

    [SugarColumn(ColumnName = "LoginName", Length = 20)]
    public string LoginName { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Name", Length = 20)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "RoleName", Length = 20)]
    public string RoleName { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Method", Length = 10)]
    public string Method { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Path", Length = 200)]
    public string Path { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Action", Length = 100)]
    public string Action { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Detail", Length = 300)]
    public string Detail { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "StatusCode")]
    public int StatusCode { get; set; }

    [SugarColumn(ColumnName = "Success")]
    public bool Success { get; set; }

    [SugarColumn(ColumnName = "Ip", Length = 45)]
    public string Ip { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "DurationMs")]
    public int DurationMs { get; set; }
}