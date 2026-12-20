using MediatR;
using PaymentRefundModule.Application.Services;

namespace PaymentRefundModule.Application.UseCases.CreateReturnRefund;

internal sealed class CreateReturnRefund_UCHandler : IRequestHandler<CreateReturnRefund_UCInput, CreateReturnRefund_UCOutput>
{
    private readonly IReturnRefundCreation _refunds;
    public CreateReturnRefund_UCHandler(IReturnRefundCreation refunds)
    {
        _refunds = refunds;
    }
    public async Task<CreateReturnRefund_UCOutput> Handle(CreateReturnRefund_UCInput request, CancellationToken cancellationToken)
    {
        ReturnRefundCreationResult result = await _refunds.EnsureAsync(request.ReturnTicketId, cancellationToken);
        return new CreateReturnRefund_UCOutput(result.ReturnTicketId, result.OrderId, result.RefundId,
            result.Amount, result.Status, result.Created);
    }
}
