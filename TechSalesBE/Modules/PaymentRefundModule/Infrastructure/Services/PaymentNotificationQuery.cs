using Microsoft.EntityFrameworkCore;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Infrastructure.Persistence;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class PaymentNotificationQuery : IPaymentNotificationQuery
{
    private readonly PaymentRefundDbContext _db;

    public PaymentNotificationQuery(PaymentRefundDbContext db)
    {
        _db = db;
    }

    public async Task<PaymentNotificationReference?> GetPaymentAsync(Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await _db.Payments.AsNoTracking().Where(item => item.Id == paymentId)
            .Select(item => new { item.OrderId, item.RepairRequestId, item.Type })
            .SingleOrDefaultAsync(cancellationToken);
        if (payment == null)
        {
            return null;
        }

        return new PaymentNotificationReference(payment.OrderId ?? payment.RepairRequestId ?? Guid.Empty,
            payment.Type?.ToString() ?? string.Empty);
    }

    public Task<RefundNotificationReference?> GetRefundAsync(Guid refundId,
        CancellationToken cancellationToken = default)
    {
        return _db.Refunds.AsNoTracking().Where(refund => refund.Id == refundId && refund.OrderId.HasValue)
            .Select(refund => new RefundNotificationReference(refund.OrderId!.Value, refund.ReturnTicketId))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
