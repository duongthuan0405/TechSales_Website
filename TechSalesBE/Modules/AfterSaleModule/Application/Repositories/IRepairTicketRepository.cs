using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Application.Repositories;

internal interface IRepairTicketRepository
{
    Task AddAsync(RepairTicket ticket, CancellationToken cancellationToken);
    Task<RepairTicket?> GetByIdAsync(Guid ticketId, CancellationToken cancellationToken);
    Task<RepairTicket?> GetReadByIdAsync(Guid ticketId, Guid? customerId, CancellationToken cancellationToken);
    Task<(List<RepairTicket> Items, int TotalCount)> GetPageAsync(RepairTicketReadFilter filter, CancellationToken cancellationToken);
    Task SaveReviewAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken);
    Task SaveApprovalAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken);
    Task SaveItemProgressAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken);
    Task SaveFinishAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken);
    Task SaveDeliveryAsync(RepairTicket ticket, List<Guid> itemIds, CancellationToken cancellationToken);
    Task SaveCancellationAsync(RepairTicket ticket, Guid itemId, CancellationToken cancellationToken);
    Task SaveCancelledDeliveryAsync(RepairTicket ticket, List<Guid> itemIds, CancellationToken cancellationToken);
}
