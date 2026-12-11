using OrderingModule.Application.Ports;
using PaymentRefundModule.Presentation.Contracts.CreatePayment;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class OrderingPaymentCreationAdapter : IOrderingPaymentCreation
{
    private readonly IPaymentCreateContract _payments;

    public OrderingPaymentCreationAdapter(IPaymentCreateContract payments)
    {
        _payments = payments;
    }

    public Task EnsureMethodAvailableAsync(Guid transactionMethodId, CancellationToken cancellationToken = default)
    {
        return _payments.EnsureTransactionMethodAvailableAsync(transactionMethodId, cancellationToken);
    }

    public async Task<Guid> CreateAsync(Guid customerId, Guid orderId, Guid transactionMethodId,
        CancellationToken cancellationToken = default)
    {
        CreatePaymentResult result = await _payments.CreatePaymentAsync(customerId, "ORDER", orderId,
            transactionMethodId, cancellationToken);
        return result.PaymentId;
    }
}
