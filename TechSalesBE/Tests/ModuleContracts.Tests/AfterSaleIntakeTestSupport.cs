using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ModuleContracts.Tests;

internal sealed class AfterSaleSqliteModelCustomizer : ModelCustomizer
{
    public AfterSaleSqliteModelCustomizer(ModelCustomizerDependencies dependencies) : base(dependencies)
    {
    }

    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        ValueConverter<DateTimeOffset, long> converter = new ValueConverter<DateTimeOffset, long>(
            value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero));
        foreach (Microsoft.EntityFrameworkCore.Metadata.IMutableEntityType entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (Microsoft.EntityFrameworkCore.Metadata.IMutableProperty property in entity.GetProperties())
            {
                if (property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
                {
                    property.SetValueConverter(converter);
                    property.SetColumnType("INTEGER");
                    property.SetDefaultValueSql(null);
                }
            }
        }
    }
}

internal sealed class AfterSaleSaveFailureInterceptor : SaveChangesInterceptor
{
    internal bool FailAfterSave { get; set; }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        if (FailAfterSave)
        {
            throw new InvalidOperationException("Simulated failure after header and items were written.");
        }
        return ValueTask.FromResult(result);
    }
}

internal sealed class AfterSaleSqliteWriteGate : IDisposable
{
    internal SemaphoreSlim Semaphore { get; } = new SemaphoreSlim(1, 1);

    public void Dispose()
    {
        Semaphore.Dispose();
    }
}

// SQLite has one connection per fixture: serialize its transactions in tests only.
// Production always uses PostgreSQL transaction-scoped advisory locks, never this implementation.
internal sealed class SqliteAfterSaleIntakeTransaction : IAfterSaleIntakeTransaction
{
    private readonly AfterSaleDbContext _db;
    private readonly AfterSaleSqliteWriteGate _gate;

    public SqliteAfterSaleIntakeTransaction(AfterSaleDbContext db, AfterSaleSqliteWriteGate gate)
    {
        _db = db;
        _gate = gate;
    }

    public async Task<T> ExecuteAsync<T>(List<AfterSaleSerialKey> keys, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        ReturnIntakeRules.NormalizeKeys(keys);
        await _gate.Semaphore.WaitAsync(cancellationToken);
        try
        {
            await using IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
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
            _gate.Semaphore.Release();
        }
    }
}
