using AfterSaleModule.Contracts;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AfterSaleModule.Infrastructure;

internal sealed class AfterSaleReportingQuery : IAfterSaleReportingQuery
{
    private readonly AfterSaleDbContext _db;

    public AfterSaleReportingQuery(AfterSaleDbContext db)
    {
        _db = db;
    }

    public Task<List<RepairReportingTicket>> GetRepairCandidatesAsync(DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive, List<Guid> paidRepairIds, CancellationToken cancellationToken)
    {
        // TODO: Xác nhận TotalAmount là phí đã chốt và được giữ nguyên sau thanh toán.
        // Nếu phí vẫn có thể thay đổi, cần đọc số tiền chốt từng máy tại thời điểm thanh toán.
        return _db.RepairTickets.AsNoTracking()
            .Where(ticket => paidRepairIds.Contains(ticket.Id) || ticket.Items.Any(item =>
                item.DeliveredToCustomerAt >= fromInclusive && item.DeliveredToCustomerAt < toExclusive))
            .Select(ticket => new RepairReportingTicket(ticket.Id,
                ticket.Items.OrderBy(item => item.Id)
                    .Select(item => new RepairReportingItem(
                        item.Status == RepairTicketItemStatus.COMPLETED || item.Status == RepairTicketItemStatus.CANCELLED,
                        item.TotalAmount, item.DeliveredToCustomerAt))
                    .ToList()))
            .ToListAsync(cancellationToken);
    }

    public Task<List<ReturnReportingLink>> GetReturnLinksAsync(List<Guid> returnTicketIds,
        CancellationToken cancellationToken)
    {
        return _db.ReturnTickets.AsNoTracking()
            .Where(ticket => returnTicketIds.Contains(ticket.Id))
            .Select(ticket => new ReturnReportingLink(ticket.Id, ticket.OrderId))
            .ToListAsync(cancellationToken);
    }
}
