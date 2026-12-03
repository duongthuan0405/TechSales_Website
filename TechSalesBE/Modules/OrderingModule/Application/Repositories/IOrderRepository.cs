using OrderingModule.Domain.Entities;

namespace OrderingModule.Application.Repositories;

internal interface IOrderRepository
{
    Task AddAsync(Order order, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
