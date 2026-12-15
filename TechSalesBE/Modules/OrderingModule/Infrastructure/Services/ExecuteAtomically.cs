using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using OrderingModule.Application.Services;
using OrderingModule.Infrastructure.Persistence;

namespace OrderingModule.Infrastructure.Services;

internal sealed class ExecuteAtomically : IExecuteAtomically
{
    private readonly OrderingDbContext _dbContext;
    private readonly ILogger<ExecuteAtomically> _logger;

    public ExecuteAtomically(OrderingDbContext dbContext, ILogger<ExecuteAtomically> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<T> ExecuteAtomicallyAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        if (_dbContext.Database.CurrentTransaction != null)
        {
            throw new InvalidOperationException("Ordering does not support nested transaction owners.");
        }

        await using IDbContextTransaction transaction = _dbContext.Database.IsNpgsql()
            ? await _dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            : await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            T result = await action();
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch (Exception rollbackError)
            {
                _logger.LogWarning(rollbackError, "Ordering transaction rollback failed.");
            }

            _dbContext.ChangeTracker.Clear();
            throw;
        }
    }
}
