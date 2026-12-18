using SqlSugar;

namespace StudentScore.Domain.Entities;

/// <summary>用户表：UserID 由雪花算法生成，学生登录名即学号，教师登录名为 4 位工号。</summary>
[SugarTable("Users")]
public class Users
{
    [SugarColumn(ColumnName = "UserID", IsPrimaryKey = true)]
    public long UserID { get; set; }

    [SugarColumn(ColumnName = "LoginName", Length = 20)]
    public string LoginName { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Password", Length = 200)]
    public string Password { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "Name", Length = 20)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "IsAvailable")]
    public bool IsAvailable { get; set; } = true;

    [SugarColumn(IsIgnore = true)]
    public List<UsersInRoles> UsersInRolesList { get; set; } = [];
}