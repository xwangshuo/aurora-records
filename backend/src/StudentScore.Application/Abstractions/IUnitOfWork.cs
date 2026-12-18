namespace StudentScore.Application.Abstractions;

/// <summary>
/// 工作单元：应用服务通过它把跨仓储的操作组织成一个数据库事务，
/// 从而在应用层而不是仓储层表达业务一致性边界。
/// </summary>
public interface IUnitOfWork
{
    Task BeginTransactionAsync();

    Task CommitAsync();

    Task RollbackAsync();
}