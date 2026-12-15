using Microsoft.EntityFrameworkCore;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class OrderPaymentStatus : IOrderPaymentStatus
{
    private readonly PaymentRefundDbContext _db;

    public OrderPaymentStatus(PaymentRefundDbContext db)
    {
        _db = db;
    }

    public async Task<OrderPaymentStatusSnapshot?> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        // A settled payment takes precedence over any historical attempt. Otherwise use the latest attempt.
        var payment = await _db.Payments.AsNoTracking().Include(row => row.TransactionMethod)
            .Where(row => row.OrderId == orderId && row.Type == PaymentType.ORDER)
            .OrderByDescending(row => row.Status == TransactionStatus.SUCCESS)
            .ThenByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (payment == null)
        {
            return null;
        }

        return new OrderPaymentStatusSnapshot(payment.Status.ToString(), payment.TransactionMethod.Type.ToString(), payment.TransactionMethod.Code);
    }
}
