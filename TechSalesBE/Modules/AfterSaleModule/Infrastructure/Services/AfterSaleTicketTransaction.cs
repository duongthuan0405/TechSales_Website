using System.Data;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace AfterSaleModule.Infrastructure.Services;

internal sealed class AfterSaleTicketTransaction : IAfterSaleTicketTransaction
{
    private readonly AfterSaleDbContext _db;
    private readonly ILogger<AfterSaleTicketTransaction> _logger;
    private Guid? _lockedTicketId;
    private Guid? _transactionId;

    public AfterSaleTicketTransaction(AfterSaleDbContext db, ILogger<AfterSaleTicketTransaction> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<T> ExecuteAsync<T>(Guid ticketId, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        if (!_db.Database.IsNpgsql())
        {
            throw new NotSupportedException("AfterSale ticket locking requires PostgreSQL.");
        }
        if (_db.Database.CurrentTransaction != null)
        {
            throw new InvalidOperationException("AfterSale ticket updates do not support nested transaction owners.");
        }
        await using IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT \"Id\" FROM after_sale.\"ReturnTicket\" WHERE \"Id\" = {ticketId} FOR UPDATE", cancellationToken);
            _lockedTicketId = ticketId;
            _transactionId = transaction.TransactionId;
            T result = await action();
            await _db.SaveChangesAsync(cancellationToken);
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
                _logger.LogWarning(rollbackError, "AfterSale ticket transaction rollback failed.");
            }
            _db.ChangeTracker.Clear();
            throw;
        }
        finally
        {
            _lockedTicketId = null;
            _transactionId = null;
        }
    }

    public void EnsureLocked(Guid ticketId)
    {
        if (_lockedTicketId != ticketId || !_transactionId.HasValue
            || _db.Database.CurrentTransaction?.TransactionId != _transactionId.Value)
        {
            throw new InvalidOperationException("Return review must be saved inside its locked ticket transaction.");
        }
    }
}
