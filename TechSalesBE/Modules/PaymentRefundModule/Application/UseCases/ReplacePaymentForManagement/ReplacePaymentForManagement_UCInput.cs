using MediatR;

namespace PaymentRefundModule.Application.UseCases.ReplacePaymentForManagement;

internal sealed record ReplacePaymentForManagement_UCInput(string? Type, Guid RefId, Guid TransactionMethodId)
    : IRequest<ReplacePaymentForManagement_UCOutput>;
