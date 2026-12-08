using AfterSaleModule.Contracts;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure;

internal sealed class RepairPaymentQuery : IRepairPaymentQuery
{
    private readonly AfterSaleDbContext _db;

    public RepairPaymentQuery(AfterSaleDbContext db)
    {
        _db = db;
    }

    public Task<RepairPaymentSnapshot?> GetAsync(Guid repairId, CancellationToken cancellationToken = default)
    {
        return _db.RepairRequests.AsNoTracking().Where(row => row.Id == repairId)
            .Select(row => new RepairPaymentSnapshot(row.CustomerId, row.Result == null ? null : (long?)row.Result.TotalAmount))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
