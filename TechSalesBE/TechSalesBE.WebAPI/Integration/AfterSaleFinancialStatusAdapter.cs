using AfterSaleModule.Application.Ports;
using PaymentRefundModule.Contracts;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class AfterSaleFinancialStatusAdapter : IAfterSaleFinancialStatus
{
    private readonly IAfterSalePaymentStatusQuery _payments;
    public AfterSaleFinancialStatusAdapter(IAfterSalePaymentStatusQuery payments)
    {
        _payments = payments;
    }
    public Task<long> GetSuccessfulReturnRefundAmountAsync(Guid ticketId, Guid orderId, CancellationToken cancellationToken)
    {
        return _payments.GetSuccessfulReturnRefundAmountAsync(ticketId, orderId, cancellationToken);
    }
    public Task<bool> IsRepairPaidAsync(Guid ticketId, long amount, CancellationToken cancellationToken)
    {
        return _payments.IsRepairPaidAsync(ticketId, amount, cancellationToken);
    }
}
