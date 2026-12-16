using MediatR;
using PaymentRefundModule.Application.Services;
namespace PaymentRefundModule.Application.UseCases.ConfirmCancellationRefund;

internal sealed class ConfirmCancellationRefund_UCHandler : IRequestHandler<ConfirmCancellationRefund_UCInput, ConfirmCancellationRefund_UCOutput>
{
    private readonly IRefundManagementService _refunds;
    public ConfirmCancellationRefund_UCHandler(IRefundManagementService refunds)
    {
        _refunds = refunds;
    }
    public async Task<ConfirmCancellationRefund_UCOutput> Handle(ConfirmCancellationRefund_UCInput request, CancellationToken cancellationToken)
    {
        return new ConfirmCancellationRefund_UCOutput(await _refunds.ConfirmAsync(request.Id, request.ActorId, request.Reference, cancellationToken));
    }
}
