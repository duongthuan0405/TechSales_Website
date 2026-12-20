using MediatR;
using PaymentRefundModule.Application.Services;
namespace PaymentRefundModule.Application.UseCases.ConfirmManualRefund;

internal sealed class ConfirmManualRefund_UCHandler : IRequestHandler<ConfirmManualRefund_UCInput, ConfirmManualRefund_UCOutput>
{
    private readonly IRefundManagementService _refunds;
    public ConfirmManualRefund_UCHandler(IRefundManagementService refunds)
    {
        _refunds = refunds;
    }
    public async Task<ConfirmManualRefund_UCOutput> Handle(ConfirmManualRefund_UCInput request, CancellationToken cancellationToken)
    {
        RefundDetails refund = await _refunds.ConfirmAsync(request.Id, request.ActorId, request.Reference, cancellationToken);
        return new ConfirmManualRefund_UCOutput(refund, refund.ConfirmedNow);
    }
}
