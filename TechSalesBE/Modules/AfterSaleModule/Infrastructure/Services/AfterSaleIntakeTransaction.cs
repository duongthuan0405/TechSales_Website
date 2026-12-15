using System.Buffers.Binary;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace AfterSaleModule.Infrastructure.Services;

internal sealed class AfterSaleIntakeTransaction : IAfterSaleIntakeTransaction
{
    private readonly AfterSaleDbContext _db;
    private readonly ILogger<AfterSaleIntakeTransaction> _logger;

    public AfterSaleIntakeTransaction(AfterSaleDbContext db, ILogger<AfterSaleIntakeTransaction> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<T> ExecuteAsync<T>(List<AfterSaleSerialKey> keys, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        List<AfterSaleSerialKey> normalized = ReturnIntakeRules.NormalizeKeys(keys);
        if (!_db.Database.IsNpgsql())
        {
            throw new NotSupportedException("AfterSale serial locking requires PostgreSQL.");
        }
        if (_db.Database.CurrentTransaction != null)
        {
            throw new InvalidOperationException("AfterSale intake does not support nested transaction owners.");
        }
        // Sort the actual lock IDs so requests with reversed item order cannot deadlock each other.
        List<long> lockIds = normalized.Select(GetLockId).Distinct().OrderBy(id => id).ToList();
        await using IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            foreach (long lockId in lockIds)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockId})", cancellationToken);
            }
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
                _logger.LogWarning(rollbackError, "AfterSale intake transaction rollback failed.");
            }
            _db.ChangeTracker.Clear();
            throw;
        }
    }

    private static long GetLockId(AfterSaleSerialKey key)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"TechSales.AfterSale.Serial:{key.ProductId:D}:{key.SerialNumber}"));
        return BinaryPrimitives.ReadInt64BigEndian(hash);
    }
}
