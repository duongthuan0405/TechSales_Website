using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class PaymentRefundReportingQuery : IPaymentRefundReportingQuery
{
    private static readonly Expression<Func<PaymentDbModel, ReportingPaymentTransaction>> PaymentRow =
        payment => new ReportingPaymentTransaction(payment.Id, payment.Type.HasValue ? payment.Type.Value.ToString() : null,
            payment.OrderId, payment.RepairRequestId, payment.Amount, payment.CompletedAt);

    private static readonly Expression<Func<RefundDbModel, ReportingRefundTransaction>> RefundRow =
        refund => new ReportingRefundTransaction(refund.Id, refund.Type.HasValue ? refund.Type.Value.ToString() : null,
            refund.OrderId, refund.ReturnTicketId, refund.Status.ToString(), refund.Amount, refund.CreatedAt,
            refund.CompletedAt);

    private readonly PaymentRefundDbContext _db;

    public PaymentRefundReportingQuery(PaymentRefundDbContext db)
    {
        _db = db;
    }

    public Task<List<ReportingPaymentTransaction>> GetSuccessfulPaymentsInPeriodAsync(DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive, CancellationToken cancellationToken)
    {
        return _db.Payments.AsNoTracking()
            .Where(payment => payment.Status == TransactionStatus.SUCCESS && (!payment.CompletedAt.HasValue
                || (payment.CompletedAt >= fromInclusive && payment.CompletedAt < toExclusive)))
            .Select(PaymentRow)
            .ToListAsync(cancellationToken);
    }

    public Task<List<ReportingPaymentTransaction>> GetSuccessfulPaymentsBySourcesAsync(List<Guid> orderIds,
        List<Guid> repairTicketIds, CancellationToken cancellationToken)
    {
        if (orderIds.Count == 0 && repairTicketIds.Count == 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new List<ReportingPaymentTransaction>());
        }

        return _db.Payments.AsNoTracking()
            .Where(payment => payment.Status == TransactionStatus.SUCCESS
                && ((payment.OrderId.HasValue && orderIds.Contains(payment.OrderId.Value))
                    || (payment.RepairRequestId.HasValue && repairTicketIds.Contains(payment.RepairRequestId.Value))))
            .Select(PaymentRow)
            .ToListAsync(cancellationToken);
    }

    public Task<List<ReportingRefundTransaction>> GetSuccessfulRefundsInPeriodAsync(DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive, CancellationToken cancellationToken)
    {
        return _db.Refunds.AsNoTracking()
            .Where(refund => refund.Status == TransactionStatus.SUCCESS && (!refund.CompletedAt.HasValue
                || (refund.CompletedAt >= fromInclusive && refund.CompletedAt < toExclusive)))
            .Select(RefundRow)
            .ToListAsync(cancellationToken);
    }

    public Task<List<ReportingRefundTransaction>> GetNonSuccessfulRefundsCreatedInPeriodAsync(
        DateTimeOffset fromInclusive, DateTimeOffset toExclusive, CancellationToken cancellationToken)
    {
        return _db.Refunds.AsNoTracking()
            .Where(refund => (refund.Status == TransactionStatus.PENDING || refund.Status == TransactionStatus.FAILED
                || refund.Status == TransactionStatus.CANCELLED)
                && refund.CreatedAt >= fromInclusive && refund.CreatedAt < toExclusive)
            .Select(RefundRow)
            .ToListAsync(cancellationToken);
    }
}
