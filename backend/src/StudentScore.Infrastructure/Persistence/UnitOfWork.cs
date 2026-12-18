using SqlSugar;
using StudentScore.Application.Abstractions;

namespace StudentScore.Infrastructure.Persistence;

/// <summary>基于 SqlSugar Ado 的事务实现；与仓储共用同一个 Scoped 客户端。</summary>
public sealed class UnitOfWork(ISqlSugarClient db) : IUnitOfWork
{
    public Task BeginTransactionAsync() => db.Ado.BeginTranAsync();

    public Task CommitAsync() => db.Ado.CommitTranAsync();

    public Task RollbackAsync() => db.Ado.RollbackTranAsync();
}