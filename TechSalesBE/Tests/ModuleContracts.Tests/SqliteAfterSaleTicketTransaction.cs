using AfterSaleModule.Application.Services;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ModuleContracts.Tests;

// Test-only serialization for the fixture's single SQLite connection. Production uses PostgreSQL row locks.
internal sealed class SqliteAfterSaleTicketTransaction : IAfterSaleTicketTransaction
{
    private enum TicketKind
    {
        None,
        Return,
        Repair
    }

    private readonly AfterSaleDbContext _db;
    private readonly AfterSaleSqliteWriteGate _gate;
    private Guid? _ticketId;
    private Guid? _transactionId;
    private TicketKind _ticketKind;

    public SqliteAfterSaleTicketTransaction(AfterSaleDbContext db, AfterSaleSqliteWriteGate gate)
    {
        _db = db;
        _gate = gate;
    }

    public async Task<T> ExecuteAsync<T>(Guid ticketId, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        return await ExecuteCoreAsync(ticketId, TicketKind.Return, action, cancellationToken);
    }

    public async Task<T> ExecuteRepairAsync<T>(Guid repairTicketId, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        return await ExecuteCoreAsync(repairTicketId, TicketKind.Repair, action, cancellationToken);
    }

    private async Task<T> ExecuteCoreAsync<T>(Guid ticketId, TicketKind ticketKind,
        Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _gate.Semaphore.WaitAsync(cancellationToken);
        try
        {
            await using IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            _ticketId = ticketId;
            _transactionId = transaction.TransactionId;
            _ticketKind = ticketKind;
            try
            {
                T result = await action();
                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _db.ChangeTracker.Clear();
                throw;
            }
        }
        finally
        {
            _ticketId = null;
            _transactionId = null;
            _ticketKind = TicketKind.None;
            _gate.Semaphore.Release();
        }
    }

    public void EnsureLocked(Guid ticketId)
    {
        EnsureCorrectLock(ticketId, TicketKind.Return, "Return review requires a locked ticket transaction.");
    }

    public void EnsureRepairLocked(Guid repairTicketId)
    {
        EnsureCorrectLock(repairTicketId, TicketKind.Repair, "Repair review requires a locked ticket transaction.");
    }

    private void EnsureCorrectLock(Guid ticketId, TicketKind expectedKind, string errorMessage)
    {
        if (_ticketId != ticketId || _ticketKind != expectedKind || !_transactionId.HasValue
            || _db.Database.CurrentTransaction?.TransactionId != _transactionId.Value)
        {
            throw new InvalidOperationException(errorMessage);
        }
    }
}
