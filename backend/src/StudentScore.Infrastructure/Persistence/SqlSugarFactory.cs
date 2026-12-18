using SqlSugar;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>SqlSugar 客户端工厂：每个请求创建一个客户端（Scoped），事务因此在同一连接内生效。</summary>
public static class SqlSugarFactory
{
    public static ISqlSugarClient Create(string connectionString)
    {
        var db = new SqlSugarClient(new ConnectionConfig
        {
            ConnectionString = connectionString,
            DbType = DbType.SqlServer,
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
            MoreSettings = new ConnMoreSettings
            {
                IsAutoRemoveDataCache = true,
                SqlServerCodeFirstNvarchar = true,
            },
        });

        // 开发期把执行较慢或出错的 SQL 打到控制台，便于排查 N+1 与缺少索引的问题。
        db.Aop.OnLogExecuting = (sql, parameters) =>
        {
            if (parameters?.Length > 0)
            {
                Console.WriteLine($"[SQL] {UtilMethods.GetNativeSql(sql, parameters)}");
            }
        };

        return db;
    }
}