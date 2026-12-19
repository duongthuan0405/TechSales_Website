using MediatR;

namespace PaymentRefundModule.Application.UseCases.CheckoutPaymentByRefForManagement;

internal sealed record CheckoutPaymentByRefForManagement_UCInput(string? Type, Guid RefId, Guid? TransactionMethodId, string? ClientIpAddress)
    : IRequest<CheckoutPaymentByRefForManagement_UCOutput>;
