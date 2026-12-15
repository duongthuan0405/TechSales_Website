using AfterSaleModule.Domain.Entities;

namespace AfterSaleModule.Application.Repositories;

internal interface IRepairTicketRepository
{
    Task AddAsync(RepairTicket ticket, CancellationToken cancellationToken);
}
