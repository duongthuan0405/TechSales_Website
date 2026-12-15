using CommonModule.BusinessExceptions;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class MockOrderingPaymentCreationAdapter : IOrderingPaymentCreation
{
    private readonly OrderingCheckoutMockData _data;

    public MockOrderingPaymentCreationAdapter(OrderingCheckoutMockData data)
    {
        _data = data;
    }

    public Task EnsureMethodAvailableAsync(Guid transactionMethodId, CancellationToken cancellationToken = default)
    {
        _data.PaymentMethodValidationCalls++;
        if (transactionMethodId != OrderingCheckoutMockData.CashMethodId
            && transactionMethodId != OrderingCheckoutMockData.OnlineMethodId)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, "Không tìm thấy phương thức thanh toán mô phỏng.");
        }
        return Task.CompletedTask;
    }

    public Task<Guid> CreateAsync(Guid customerId, Guid orderId, Guid transactionMethodId,
        CancellationToken cancellationToken = default)
    {
        _data.PaymentCreateCalls++;
        _data.BeforePaymentCreate?.Invoke(orderId);
        if (_data.FailPaymentCreate)
        {
            throw new InvalidOperationException("Test payment creation failure.");
        }
        Guid paymentId = Guid.NewGuid();
        _data.CreatedPaymentId = paymentId;
        _data.PaymentOrderId = orderId;
        _data.PaymentCustomerId = customerId;
        _data.PaymentMethodId = transactionMethodId;
        return Task.FromResult(paymentId);
    }
}
