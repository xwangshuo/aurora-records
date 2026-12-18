using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>用户-角色关联表：RoleID + UserID 联合主键。</summary>
[SugarTable("UsersInRoles")]
public class UsersInRoles
{
    [SugarColumn(ColumnName = "RoleID", IsPrimaryKey = true)]
    public long RoleID { get; set; }

    [SugarColumn(ColumnName = "UserID", IsPrimaryKey = true)]
    public long UserID { get; set; }

    [SugarColumn(IsIgnore = true)]
    public Roles? Role { get; set; }

    [SugarColumn(IsIgnore = true)]
    public Users? User { get; set; }
}