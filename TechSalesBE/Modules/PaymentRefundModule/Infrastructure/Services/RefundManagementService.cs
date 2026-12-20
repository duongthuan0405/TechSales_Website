using CommonModule.BusinessExceptions;
using Microsoft.EntityFrameworkCore;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Services;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;
using PaymentRefundModule.Infrastructure.Persistence;
using PaymentRefundModule.Infrastructure.Persistence.Models;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class RefundManagementService : IRefundManagementService
{
    private readonly PaymentRefundDbContext _db;
    private readonly IPaymentLockService _locks;
    private readonly IExecuteAtomically _transaction;
    private readonly IReturnRefundSource _returns;
    public RefundManagementService(PaymentRefundDbContext db, IPaymentLockService locks, IExecuteAtomically transaction,
        IReturnRefundSource returns)
    {
        _db = db;
        _locks = locks;
        _transaction = transaction;
        _returns = returns;
    }

    public async Task<RefundPage> GetPageAsync(int page, int size, Guid? orderId, string? status, CancellationToken cancellationToken)
    {
        IQueryable<RefundDbModel> query = _db.Refunds.AsNoTracking();
        if (orderId.HasValue)
        {
            query = query.Where(row => row.OrderId == orderId.Value);
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            TransactionStatus parsed = Enum.Parse<TransactionStatus>(status, true);
            query = query.Where(row => row.Status == parsed);
        }
        int total = await query.CountAsync(cancellationToken);
        List<RefundDbModel> rows = await query.OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id)
            .Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken);
        return new RefundPage(rows.Select(Map).ToList(), total, page, size);
    }

    public async Task<List<RefundDetails>> GetForOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        List<RefundDbModel> rows = await _db.Refunds.AsNoTracking()
            .Where(row => row.OrderId == orderId)
            .OrderByDescending(row => row.CreatedAt)
            .ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public Task<RefundDetails> ConfirmAsync(Guid id, Guid actorId, string reference, CancellationToken cancellationToken)
    {
        return _transaction.ExecuteAtomicallyAsync(async () =>
        {
            RefundDbModel? snapshot = await _db.Refunds.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
            if (snapshot == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.RefundNotFound);
            }
            if (!snapshot.OrderId.HasValue)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.RefundConfirmationNotAllowed);
            }
            await _locks.LockReferenceAsync(PaymentType.ORDER, snapshot.OrderId.Value, cancellationToken);
            RefundDbModel row = await _db.Refunds.SingleAsync(item => item.Id == id, cancellationToken);
            string receipt = reference.Trim();
            if (CancellationRefundRules.IsConfirmationRetry(row.Status, row.RefundTransactionRef, receipt))
            {
                return Map(row);
            }
            if (!ReturnRefundRules.CanConfirm(row.Type, row.OrderId, row.ReturnTicketId, row.Status))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.RefundConfirmationNotAllowed);
            }
            if (row.Type == RefundType.ORDER_RETURN)
            {
                ReturnRefundSource? source = await _returns.GetAsync(row.ReturnTicketId!.Value, cancellationToken);
                if (source == null || source.TicketId != row.ReturnTicketId.Value || source.OrderId != row.OrderId
                    || !ReturnRefundRules.IsReady(source.Status, source.ApprovedAmount, source.ReadyForRefund)
                    || source.ApprovedAmount != row.Amount)
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.ReturnRefundNotReady);
                }
                long otherReturnRefunds = await _db.Refunds.Where(item => item.Type == RefundType.ORDER_RETURN
                    && item.ReturnTicketId == row.ReturnTicketId && item.Id != row.Id
                    && (item.Status == TransactionStatus.PENDING || item.Status == TransactionStatus.SUCCESS))
                    .SumAsync(item => item.Amount, cancellationToken);
                if (otherReturnRefunds > 0)
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.ReturnRefundSourceChanged);
                }
            }
            long collected = await _db.Payments.Where(item => item.Type == PaymentType.ORDER
                && item.OrderId == row.OrderId && item.Status == TransactionStatus.SUCCESS).SumAsync(item => item.Amount, cancellationToken);
            long reserved = await _db.Refunds.Where(item => item.OrderId == row.OrderId && item.Id != id
                && (item.Status == TransactionStatus.SUCCESS || item.Status == TransactionStatus.PENDING))
                .SumAsync(item => item.Amount, cancellationToken);
            if (!CancellationRefundRules.HasRefundCapacity(row.Amount, collected, reserved))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.RefundAmountExceeded);
            }
            row.Status = TransactionStatus.SUCCESS;
            row.RefundTransactionRef = receipt;
            row.ConfirmedBy = actorId;
            row.CompletedAt = DateTimeOffset.UtcNow;
            row.UpdatedAt = row.CompletedAt.Value;
            return Map(row) with { ConfirmedNow = true };
        }, cancellationToken);
    }

    private static RefundDetails Map(RefundDbModel row)
    {
        return new RefundDetails(row.Id, row.OrderId, row.ReturnTicketId, row.Type?.ToString(), row.Status.ToString(),
            row.Amount, row.RefundTransactionRef, row.ConfirmedBy, row.CompletedAt, row.CreatedAt);
    }
}
