using MediatR;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.Services.Payments;

namespace PaymentRefundModule.Application.UseCases.CheckoutPayment;

internal sealed class CheckoutPayment_UCHandler : IRequestHandler<CheckoutPayment_UCInput, CheckoutPayment_UCOutput>
{
    private readonly PaymentCheckoutService _checkout;

    public CheckoutPayment_UCHandler(PaymentCheckoutService checkout)
    {
        _checkout = checkout;
    }

    public async Task<CheckoutPayment_UCOutput> Handle(CheckoutPayment_UCInput request, CancellationToken cancellationToken)
    {
        PaymentCheckoutSession result = await _checkout.CheckoutAsync(
            request.CustomerId, request.PaymentId, request.ClientIpAddress, cancellationToken);
        return new CheckoutPayment_UCOutput(result.PaymentId, result.PaymentUrl);
    }
}
