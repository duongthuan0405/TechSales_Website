using Microsoft.EntityFrameworkCore;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class PaymentRefundWorkCountsQuery : IPaymentRefundWorkCounts
{
    private readonly PaymentRefundDbContext _db;

    public PaymentRefundWorkCountsQuery(PaymentRefundDbContext db)
    {
        _db = db;
    }

    public async Task<PaymentRefundWorkCounts> GetAsync(CancellationToken cancellationToken = default)
    {
        int pendingPayments = await _db.Payments.AsNoTracking()
            .CountAsync(payment => payment.Status == TransactionStatus.PENDING, cancellationToken);
        int pendingRefunds = await _db.Refunds.AsNoTracking()
            .CountAsync(refund => refund.Status == TransactionStatus.PENDING, cancellationToken);
        return new PaymentRefundWorkCounts(pendingPayments, pendingRefunds);
    }
}
