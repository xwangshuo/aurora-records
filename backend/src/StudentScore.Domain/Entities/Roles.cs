using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>角色表：RoleID 由雪花算法生成。</summary>
[SugarTable("Roles")]
public class Roles
{
    [SugarColumn(ColumnName = "RoleID", IsPrimaryKey = true)]
    public long RoleID { get; set; }

    [SugarColumn(ColumnName = "RoleName", Length = 20)]
    public string RoleName { get; set; } = string.Empty;

    [SugarColumn(IsIgnore = true)]
    public List<UsersInRoles> UsersInRolesList { get; set; } = [];
}