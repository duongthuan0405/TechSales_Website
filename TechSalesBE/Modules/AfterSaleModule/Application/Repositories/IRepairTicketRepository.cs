using AfterSaleModule.Domain.Entities;

namespace AfterSaleModule.Application.Repositories;

internal interface IRepairTicketRepository
{
    Task AddAsync(RepairTicket ticket, CancellationToken cancellationToken);
    Task<RepairTicket?> GetByIdAsync(Guid ticketId, CancellationToken cancellationToken);
    Task SaveReviewAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken);
}
