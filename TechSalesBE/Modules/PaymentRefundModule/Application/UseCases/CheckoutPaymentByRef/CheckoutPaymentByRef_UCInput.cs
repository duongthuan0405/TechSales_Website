using MediatR;

namespace PaymentRefundModule.Application.UseCases.CheckoutPaymentByRef;

internal sealed record CheckoutPaymentByRef_UCInput(Guid CustomerId, string? Type, Guid RefId,
    string? ClientIpAddress = null) : IRequest<CheckoutPaymentByRef_UCOutput>;
