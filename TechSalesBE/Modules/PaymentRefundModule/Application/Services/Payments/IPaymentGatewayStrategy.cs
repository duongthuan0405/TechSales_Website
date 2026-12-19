using PaymentRefundModule.Domain.Entities;

namespace PaymentRefundModule.Application.Services.Payments;

internal interface IPaymentGatewayStrategy
{
    string GatewayCode { get; }

    bool CanReuseCheckoutUrl(Payment payment, DateTimeOffset now) => false;

    Task<GatewayPaymentResult> QueryAsync(Payment payment, CancellationToken cancellationToken = default);

    Task<PaymentCheckoutResult> CheckoutAsync(
        PaymentCheckoutRequest request, CancellationToken cancellationToken = default);
}
