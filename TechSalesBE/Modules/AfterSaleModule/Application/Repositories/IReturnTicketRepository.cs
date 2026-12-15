using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Repositories;

internal interface IReturnTicketRepository
{
    Task AddAsync(ReturnTicket ticket, CancellationToken cancellationToken);
    Task SaveReviewAsync(ReturnTicket ticket, CancellationToken cancellationToken);
    Task SaveProgressAsync(ReturnTicket ticket, CancellationToken cancellationToken);
    Task SaveClosureAsync(ReturnTicket ticket, CancellationToken cancellationToken);
    Task<ReturnTicket?> GetByIdAsync(Guid ticketId, Guid? customerId, CancellationToken cancellationToken);
    Task<(List<ReturnTicket> Items, int TotalCount)> GetPageAsync(ReturnTicketFilter filter, CancellationToken cancellationToken);
}
