using Microsoft.EntityFrameworkCore;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class AfterSalePaymentStatusQuery : IAfterSalePaymentStatusQuery
{
    private readonly PaymentRefundDbContext _db;
    public AfterSalePaymentStatusQuery(PaymentRefundDbContext db)
    {
        _db = db;
    }
    public Task<long> GetSuccessfulReturnRefundAmountAsync(Guid ticketId, Guid orderId, CancellationToken cancellationToken = default)
    {
        return _db.Refunds.AsNoTracking().Where(row => row.Type == RefundType.ORDER_RETURN
            && row.ReturnTicketId == ticketId && row.OrderId == orderId && row.Status == TransactionStatus.SUCCESS)
            .SumAsync(row => row.Amount, cancellationToken);
    }
    public Task<bool> IsRepairPaidAsync(Guid ticketId, long amount, CancellationToken cancellationToken = default)
    {
        return _db.Payments.AsNoTracking().AnyAsync(row => row.Type == PaymentType.REPAIR
            && row.RepairRequestId == ticketId && row.Status == TransactionStatus.SUCCESS
            && row.Amount == amount && amount > 0, cancellationToken);
    }
}
