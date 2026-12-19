using AfterSaleModule.Contracts;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using AfterSaleModule.Infrastructure.Queries;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure.Services;

internal sealed class AfterSaleWorkCountsQuery : IAfterSaleWorkCounts
{
    private readonly AfterSaleDbContext _db;

    public AfterSaleWorkCountsQuery(AfterSaleDbContext db)
    {
        _db = db;
    }

    public async Task<AfterSaleWorkCounts> GetAsync(CancellationToken cancellationToken = default)
    {
        var returns = await _db.ReturnTickets.AsNoTracking()
            .Where(ticket => ticket.Status == ReturnTicketStatus.CHECKING || ticket.Status == ReturnTicketStatus.PROCESSING)
            .GroupBy(ticket => 1)
            .Select(group => new
            {
                Checking = group.Count(ticket => ticket.Status == ReturnTicketStatus.CHECKING),
                Processing = group.Count(ticket => ticket.Status == ReturnTicketStatus.PROCESSING)
            }).SingleOrDefaultAsync(cancellationToken);

        // Ticket status is derived from its devices. Reuse the exact list-filter expressions.
        // Queries on this DbContext must run sequentially.
        int checking = await RepairTicketStatusQuery.Apply(_db.RepairTickets.AsNoTracking(), RepairTicketStatus.CHECKING)
            .CountAsync(cancellationToken);
        int inProgress = await RepairTicketStatusQuery.Apply(_db.RepairTickets.AsNoTracking(), RepairTicketStatus.IN_PROGRESS)
            .CountAsync(cancellationToken);
        int ready = await RepairTicketStatusQuery.Apply(_db.RepairTickets.AsNoTracking(), RepairTicketStatus.READY_FOR_PICKUP)
            .CountAsync(cancellationToken);

        return new AfterSaleWorkCounts(returns?.Checking ?? 0, returns?.Processing ?? 0, checking, inProgress, ready);
    }
}
