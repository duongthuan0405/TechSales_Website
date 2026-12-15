namespace OrderingModule.Application.Ports;

public interface IOrderingPaymentCreation
{
    Task EnsureMethodAvailableAsync(Guid transactionMethodId, CancellationToken cancellationToken = default);

    Task<Guid> CreateAsync(Guid customerId, Guid orderId, Guid transactionMethodId,
        CancellationToken cancellationToken = default);
}
