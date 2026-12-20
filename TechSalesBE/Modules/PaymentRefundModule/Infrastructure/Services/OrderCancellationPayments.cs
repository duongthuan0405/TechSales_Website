using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class OrderCancellationPayments : IOrderCancellationPayments
{
    private readonly PaymentRefundDbContext _db;
    private readonly ICancelledOrderQuery _orders;
    private readonly IPaymentRepository _payments;
    private readonly IPaymentGatewayFactory _gateways;
    private readonly IPaymentLockService _locks;
    private readonly IExecuteAtomically _transaction;
    private readonly ILogger<OrderCancellationPayments> _logger;
    private readonly IPaymentActivityLog? _activityLog;
    private readonly IPaymentNotifications? _notifications;

    public OrderCancellationPayments(PaymentRefundDbContext db, ICancelledOrderQuery orders,
        IPaymentRepository payments, IPaymentGatewayFactory gateways, IPaymentLockService locks,
        IExecuteAtomically transaction, ILogger<OrderCancellationPayments> logger,
        IPaymentActivityLog? activityLog = null, IPaymentNotifications? notifications = null)
    {
        _db = db;
        _orders = orders;
        _payments = payments;
        _gateways = gateways;
        _locks = locks;
        _transaction = transaction;
        _logger = logger;
        _activityLog = activityLog;
        _notifications = notifications;
    }

    public async Task ReconcileAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        // Only committed cancellations qualify. Order cancellation must not depend on gateway availability.
        if (!await _orders.IsCancelledAsync(orderId, cancellationToken))
        {
            return;
        }
        // Commit local cancellation before network reconciliation. Gateway failures must not
        // leave an unpaid order payment pending or roll back its local cancellation.
        List<Guid> cancelledPayments = await _transaction.ExecuteAtomicallyAsync(async () =>
        {
            await _locks.LockReferenceAsync(PaymentType.ORDER, orderId, cancellationToken);
            List<Guid> ids = await _db.Payments.AsNoTracking()
                .Where(row => row.Type == PaymentType.ORDER && row.OrderId == orderId
                    && row.Status == TransactionStatus.PENDING)
                .OrderBy(row => row.Id).Select(row => row.Id).ToListAsync(cancellationToken);
            List<Guid> changedIds = new();
            foreach (Guid id in ids)
            {
                PaymentDbModel row = await LockPaymentAsync(id, cancellationToken);
                if (CancellationRefundRules.CanCancelUnpaid(row.Status))
                {
                    row.Status = TransactionStatus.CANCELLED;
                    row.UpdatedAt = DateTimeOffset.UtcNow;
                    changedIds.Add(id);
                }
            }
            return changedIds;
        }, cancellationToken);
        foreach (Guid id in cancelledPayments)
        {
            await RecordEventAsync("PAYMENT_CANCELLED", "Payment", id, "SYSTEM",
                JsonSerializer.Serialize(new { orderId }), cancellationToken);
        }

        List<(string Action, string EntityType, Guid EntityId, string? Changes)> events =
            await _transaction.ExecuteAtomicallyAsync(async () =>
        {
            List<(string Action, string EntityType, Guid EntityId, string? Changes)> committed = new();
            await _locks.LockReferenceAsync(PaymentType.ORDER, orderId, cancellationToken);
            List<Payment> history = await _payments.GetByRefIdAsync(orderId, PaymentType.ORDER, cancellationToken);
            foreach (Payment payment in history)
            {
                if (payment.Status == TransactionStatus.SUCCESS || payment.TransactionMethod == null)
                {
                    continue;
                }
                if (payment.TransactionMethod.Type != TransactionMethodType.ONLINE || string.IsNullOrWhiteSpace(payment.PaymentUrl))
                {
                    continue;
                }

                GatewayPaymentResult result;
                try
                {
                    IPaymentGatewayStrategy gateway = await _gateways.GetStrategyAsync(payment.TransactionMethodId, cancellationToken);
                    result = await gateway.QueryAsync(payment, cancellationToken);
                }
                catch (Exception error) when (!cancellationToken.IsCancellationRequested)
                {
                    // An unavailable gateway must not prevent refunding another already-successful attempt.
                    _logger.LogWarning(error, "Unconfirmed cancelled order payment {PaymentId}; retrying later.", payment.Id);
                    continue;
                }
                Payment? current = await _payments.GetByIdForUpdateAsync(payment.Id, cancellationToken);
                if (current == null || current.Status == TransactionStatus.SUCCESS)
                {
                    continue;
                }
                if (result.Status == GatewayPaymentStatus.Success)
                {
                    if (current.ConfirmVerifiedOnline(result.TransactionRef))
                    {
                        await _payments.UpdateAsync(current, cancellationToken);
                        committed.Add(("PAYMENT_GATEWAY_SUCCEEDED", "Payment", current.Id, null));
                    }
                }
                else if (result.Status == GatewayPaymentStatus.Failed)
                {
                    if (current.FailOnline(result.TransactionRef))
                    {
                        await _payments.UpdateAsync(current, cancellationToken);
                        committed.Add(("PAYMENT_GATEWAY_FAILED", "Payment", current.Id, null));
                    }
                }
                // Pending/Unknown keep local CANCELLED. The issued URL may still collect money,
                // so callbacks and subsequent reconciliation continue to recognize real receipts.
            }
            await _db.SaveChangesAsync(cancellationToken);
            long collected = await _db.Payments.Where(row => row.Type == PaymentType.ORDER
                && row.OrderId == orderId && row.Status == TransactionStatus.SUCCESS)
                .SumAsync(row => row.Amount, cancellationToken);
            List<RefundDbModel> refunds = await _db.Refunds.Where(row => row.OrderId == orderId).ToListAsync(cancellationToken);
            long successful = refunds.Where(row => row.Status == TransactionStatus.SUCCESS).Sum(row => row.Amount);
            long pending = refunds.Where(row => row.Status == TransactionStatus.PENDING).Sum(row => row.Amount);
            long amount = CancellationRefundRules.GetOutstandingAmount(collected, successful, pending);
            if (amount > 0)
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;
                RefundDbModel refund = new RefundDbModel
                {
                    Id = Guid.NewGuid(), OrderId = orderId, Type = RefundType.ORDER_CANCELATION,
                    Status = TransactionStatus.PENDING, Amount = amount, CreatedAt = now, UpdatedAt = now
                };
                _db.Refunds.Add(refund);
                committed.Add(("REFUND_CREATED", "Refund", refund.Id,
                    JsonSerializer.Serialize(new { type = "ORDER_CANCELATION", orderId, amount })));
            }
            return committed;
        }, cancellationToken);
        foreach (var entry in events)
        {
            await RecordEventAsync(entry.Action, entry.EntityType, entry.EntityId, "SYSTEM",
                entry.Changes, cancellationToken);
        }
    }

    private async Task RecordEventAsync(string action, string entityType, Guid entityId, string source,
        string? changes, CancellationToken cancellationToken)
    {
        await PaymentNotificationDelivery.TryPublishAsync(_notifications, action, entityId, null,
            _logger, cancellationToken);
        if (_activityLog is null) return;
        try
        {
            await _activityLog.WriteAsync(action, entityType, entityId, source, changes, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(error, "Cancellation audit failed for {Action} {EntityId}", action, entityId);
        }
    }

    private async Task<PaymentDbModel> LockPaymentAsync(Guid id, CancellationToken cancellationToken)
    {
        PaymentDbModel row;
        if (_db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            // SQLite transaction locking is used by integration tests; production uses PostgreSQL row locks.
            row = await _db.Payments.SingleAsync(row => row.Id == id, cancellationToken);
        }
        else
        {
            row = await _db.Payments.FromSqlInterpolated(
                $"SELECT * FROM payment_refund.\"Payment\" WHERE \"Id\" = {id} FOR UPDATE")
                .SingleAsync(cancellationToken);
        }
        // A callback may have committed after this context originally tracked the payment.
        await _db.Entry(row).ReloadAsync(cancellationToken);
        return row;
    }
}
