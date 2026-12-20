using CommonModule.BusinessExceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class ReturnRefundCreation : IReturnRefundCreation
{
    private readonly PaymentRefundDbContext _db;
    private readonly IReturnRefundSource _returns;
    private readonly IPaymentLockService _locks;
    private readonly IExecuteAtomically _transaction;
    private readonly IPaymentActivityLog? _activityLog;
    private readonly IPaymentNotifications? _notifications;
    private readonly ILogger<ReturnRefundCreation> _logger;
    public ReturnRefundCreation(PaymentRefundDbContext db, IReturnRefundSource returns,
        IPaymentLockService locks, IExecuteAtomically transaction, IPaymentActivityLog? activityLog = null,
        ILogger<ReturnRefundCreation>? logger = null, IPaymentNotifications? notifications = null)
    {
        _db = db;
        _returns = returns;
        _locks = locks;
        _transaction = transaction;
        _activityLog = activityLog;
        _notifications = notifications;
        _logger = logger ?? NullLogger<ReturnRefundCreation>.Instance;
    }

    public async Task<ReturnRefundCreationResult> EnsureAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        ReturnRefundSource source = await LoadAsync(ticketId, cancellationToken);
        ReturnRefundCreationResult result = await _transaction.ExecuteAtomicallyAsync(async () =>
        {
            // Shared with cancellation refunds and manual confirmation, including across API instances.
            await _locks.LockReferenceAsync(PaymentType.ORDER, source.OrderId, cancellationToken);
            ReturnRefundSource current = await LoadAsync(ticketId, cancellationToken);
            if (current.OrderId != source.OrderId || current.TicketId != ticketId)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.ReturnRefundSourceChanged);
            }
            List<RefundDbModel> existing = await _db.Refunds.AsNoTracking()
                .Where(row => row.Type == RefundType.ORDER_RETURN && row.ReturnTicketId == ticketId)
                .ToListAsync(cancellationToken);
            if (existing.Count > 0)
            {
                RefundDbModel refund = existing[0];
                if (existing.Count != 1 || (current.Status != "PROCESSING" && current.Status != "COMPLETED")
                    || !current.ApprovedAmount.HasValue
                    || !ReturnRefundRules.IsMatchingRefund(refund.OrderId, current.OrderId,
                        refund.Amount, current.ApprovedAmount.Value, refund.Status))
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.ReturnRefundSourceChanged);
                }
                // Completed returns can still answer retries; no new financial action is performed.
                return new ReturnRefundCreationResult(ticketId, current.OrderId, refund.Id, refund.Amount, refund.Status.ToString(), false);
            }
            if (!ReturnRefundRules.IsReady(current.Status, current.ApprovedAmount, current.ReadyForRefund))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.ReturnRefundNotReady);
            }
            long amount = current.ApprovedAmount!.Value;
            if (amount == 0)
            {
                return new ReturnRefundCreationResult(ticketId, current.OrderId, null, 0, null, false);
            }
            long collected = await _db.Payments.Where(row => row.Type == PaymentType.ORDER
                && row.OrderId == current.OrderId && row.Status == TransactionStatus.SUCCESS)
                .SumAsync(row => row.Amount, cancellationToken);
            long reserved = await _db.Refunds.Where(row => row.OrderId == current.OrderId
                && (row.Status == TransactionStatus.PENDING || row.Status == TransactionStatus.SUCCESS))
                .SumAsync(row => row.Amount, cancellationToken);
            if (!CancellationRefundRules.HasRefundCapacity(amount, collected, reserved))
            {
                // Do not silently reduce the approved return amount or create a partially funded refund.
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.RefundAmountExceeded);
            }
            DateTimeOffset now = DateTimeOffset.UtcNow;
            RefundDbModel created = new RefundDbModel
            {
                Id = Guid.NewGuid(), Type = RefundType.ORDER_RETURN, ReturnTicketId = ticketId,
                OrderId = current.OrderId, Amount = amount, Status = TransactionStatus.PENDING,
                CreatedAt = now, UpdatedAt = now
            };
            _db.Refunds.Add(created);
            return new ReturnRefundCreationResult(ticketId, current.OrderId, created.Id, amount, "PENDING", true);
        }, cancellationToken);
        if (result.Created && result.RefundId.HasValue)
        {
            await PaymentNotificationDelivery.TryPublishAsync(_notifications, "REFUND_CREATED",
                result.RefundId.Value, null, _logger, cancellationToken);
        }
        if (result.Created && result.RefundId.HasValue && _activityLog is not null)
        {
            try
            {
                await _activityLog.WriteAsync("REFUND_CREATED", "Refund", result.RefundId.Value, "SYSTEM",
                    JsonSerializer.Serialize(new { type = "ORDER_RETURN", orderId = result.OrderId,
                        returnTicketId = ticketId, amount = result.Amount }), cancellationToken);
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(error, "Return refund audit failed for {RefundId}", result.RefundId.Value);
            }
        }
        return result;
    }

    private async Task<ReturnRefundSource> LoadAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        ReturnRefundSource? source = await _returns.GetAsync(ticketId, cancellationToken);
        if (source == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.ReturnRefundSourceNotFound);
        }
        return source;
    }
}
