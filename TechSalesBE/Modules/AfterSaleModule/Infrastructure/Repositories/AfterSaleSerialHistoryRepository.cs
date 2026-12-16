using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure.Repositories;

internal sealed class AfterSaleSerialHistoryRepository : IAfterSaleSerialHistoryRepository
{
    private readonly AfterSaleDbContext _db;

    public AfterSaleSerialHistoryRepository(AfterSaleDbContext db)
    {
        _db = db;
    }

    public async Task<List<AfterSaleCustody>> GetAsync(string serialNumber, List<Guid> productIds, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new List<AfterSaleCustody>();
        }
        List<AfterSaleReturnRecord> returns = await _db.ReturnTicketItems.AsNoTracking()
            .Where(item => item.SerialNumber == serialNumber && productIds.Contains(item.ProductId))
            .Select(item => new AfterSaleReturnRecord(item.ReturnTicketId, item.ReturnTicket.OrderId,
                item.ProductId, item.SerialNumber, item.Decision, item.InventoryProcessedAt.HasValue,
                item.ReturnedToCustomerAt.HasValue)).ToListAsync(cancellationToken);
        List<AfterSaleRepairRecord> repairs = await _db.RepairTicketItems.AsNoTracking()
            .Where(item => item.SerialNumber == serialNumber && productIds.Contains(item.ProductId))
            .Select(item => new AfterSaleRepairRecord(item.RepairTicketId, item.OrderId,
                item.ProductId, item.SerialNumber, item.DeliveredToCustomerAt.HasValue)).ToListAsync(cancellationToken);
        List<AfterSaleCustody> history = returns.Select(AfterSaleSerialRules.DescribeReturn).ToList();
        history.AddRange(repairs.Select(AfterSaleSerialRules.DescribeRepair));
        return history;
    }
}
