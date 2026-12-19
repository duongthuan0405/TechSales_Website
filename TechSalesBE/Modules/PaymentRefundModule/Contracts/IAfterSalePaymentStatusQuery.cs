namespace PaymentRefundModule.Contracts;

public interface IAfterSalePaymentStatusQuery
{
    Task<long> GetSuccessfulReturnRefundAmountAsync(Guid ticketId, Guid orderId, CancellationToken cancellationToken = default);
    Task<bool> IsRepairPaidAsync(Guid ticketId, long amount, CancellationToken cancellationToken = default);
}
