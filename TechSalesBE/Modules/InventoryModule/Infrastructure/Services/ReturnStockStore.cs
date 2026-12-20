using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using InventoryModule.Application.Services;
using InventoryModule.Domain.Entities;
using InventoryModule.Domain.Enums;
using InventoryModule.Domain.Rules;
using InventoryModule.Domain.ValueObjects;
using InventoryModule.Infrastructure.Persistence;
using InventoryModule.Infrastructure.Persistence.Models;
using CommonModule.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
namespace InventoryModule.Infrastructure.Services;
internal sealed class ReturnStockStore : IReturnStockStore
{
    private readonly InventoryDbContext _db;
    private readonly ILogger<ReturnStockStore> _logger;
    public ReturnStockStore(InventoryDbContext db, ILogger<ReturnStockStore> logger)
    {
        _db = db;
        _logger = logger;
    }
    public async Task<ReturnStockReceipt> ReceiveAsync(Guid operationId, Guid productId, string serial, string target, CancellationToken cancellationToken)
    {
        if (_db.Database.CurrentTransaction != null)
        {
            throw new InvalidOperationException("Return inventory owns its transaction.");
        }
        await using IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (_db.Database.IsNpgsql())
            {
                // Lock operation identity first, then the product stock row shared with order/import workflows.
                long lockId = BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes("Inventory.Return:" + operationId.ToString("D"))));
                await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockId})", cancellationToken);
            }
            ReturnStockOperationDbModel? previous = await _db.Set<ReturnStockOperationDbModel>().AsNoTracking().SingleOrDefaultAsync(row => row.OperationId == operationId, cancellationToken);
            ReturnStockReceipt? receipt = previous == null ? null : Map(previous);
            if (ReturnStockRules.IsReplay(receipt, operationId, productId, serial, target))
            {
                await transaction.CommitAsync(cancellationToken);
                return receipt!;
            }
            if (_db.Database.IsNpgsql())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO inventory.\"Invetory\" (\"ProductId\", \"Quantity\") VALUES ({productId}, 0) ON CONFLICT (\"ProductId\") DO NOTHING", cancellationToken);
                await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT \"ProductId\" FROM inventory.\"Invetory\" WHERE \"ProductId\" = {productId} FOR UPDATE", cancellationToken);
                await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT \"ProductId\" FROM inventory.\"ProductUnit\" WHERE \"ProductId\" = {productId} AND \"SerialNumber\" = {serial} FOR UPDATE", cancellationToken);
            }
            ProductUnitDbModel? unit = await _db.ProductUnits.AsNoTracking().SingleOrDefaultAsync(row => row.ProductId == productId && row.SerialNumber == serial, cancellationToken);
            if (unit == null)
            {
                throw new DomainException(ReturnStockRules.InvalidCode, ReturnStockRules.InvalidMessage);
            }
            ProductUnit domainUnit = new ProductUnit(unit.ProductId, unit.SerialNumber, unit.Status);
            domainUnit.ReceiveReturn(target);
            InvetoryDbModel? stock = await _db.Invetorys.AsNoTracking().SingleOrDefaultAsync(row => row.ProductId == productId, cancellationToken);
            bool newStock = stock == null;
            if (stock == null)
            {
                stock = new InvetoryDbModel { ProductId = productId, Quantity = 0 };
                _db.Invetorys.Add(stock);
            }
            if (target == nameof(ProductUnitStatus.IN_STOCK))
            {
                Inventory domainStock = new Inventory(productId, stock.Quantity, stock.ReservedQuantity);
                domainStock.Receive(1);
                stock.Quantity = domainStock.Quantity;
            }
            if (!newStock)
            {
                await _db.Invetorys.Where(row => row.ProductId == productId).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Quantity, stock.Quantity), cancellationToken);
            }
            await _db.ProductUnits.Where(row => row.ProductId == productId && row.SerialNumber == serial)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Status, domainUnit.Status), cancellationToken);
            DateTimeOffset now = DateTimeOffset.UtcNow;
            DateTimeOffset processedAt = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
            ReturnStockOperationDbModel operation = new ReturnStockOperationDbModel
            {
                OperationId = operationId, ProductId = productId, SerialNumber = serial, TargetStatus = target, ProcessedAt = processedAt
            };
            _db.Set<ReturnStockOperationDbModel>().Add(operation);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Map(operation);
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch (Exception rollbackError)
            {
                _logger.LogWarning(rollbackError, "Return inventory rollback failed.");
            }
            _db.ChangeTracker.Clear();
            throw;
        }
    }
    private static ReturnStockReceipt Map(ReturnStockOperationDbModel row)
    {
        return new ReturnStockReceipt(row.OperationId, row.ProductId, row.SerialNumber, row.TargetStatus, row.ProcessedAt);
    }
}
