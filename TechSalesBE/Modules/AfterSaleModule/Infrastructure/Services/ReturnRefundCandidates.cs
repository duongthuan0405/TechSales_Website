using AfterSaleModule.Contracts;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure.Services;

internal sealed class ReturnRefundCandidates : IReturnRefundCandidates
{
    private readonly AfterSaleDbContext _db;
    public ReturnRefundCandidates(AfterSaleDbContext db)
    {
        _db = db;
    }

    public Task<List<Guid>> GetIdsAsync(int offset, int limit, CancellationToken cancellationToken = default)
    {
        // Discovery only. The summary contract remains authoritative for readiness and approved money.
        return _db.ReturnTickets.AsNoTracking().Where(row => row.Status == ReturnTicketStatus.PROCESSING
            && row.Items.Any(item => item.Decision == ReturnItemDecision.ACCEPTED))
            .OrderBy(row => row.Id).Skip(offset).Take(limit).Select(row => row.Id).ToListAsync(cancellationToken);
    }
}
