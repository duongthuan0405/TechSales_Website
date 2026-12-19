using MediatR;

namespace PaymentRefundModule.Application.UseCases.CreatePaymentForManagement;

internal sealed record CreatePaymentForManagement_UCInput(string? Type, Guid RefId, Guid TransactionMethodId)
    : IRequest<CreatePaymentForManagement_UCOutput>;
