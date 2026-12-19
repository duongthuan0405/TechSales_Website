namespace AfterSaleModule.Application.Ports;

public interface IAfterSaleFinancialStatus
{
    Task<long> GetSuccessfulReturnRefundAmountAsync(Guid ticketId, Guid orderId, CancellationToken cancellationToken);
    Task<bool> IsRepairPaidAsync(Guid ticketId, long amount, CancellationToken cancellationToken);
}
