using CommonModule.BusinessExceptions;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Application.Services;

internal sealed class PaymentCreationService
{
    private readonly IPaymentRepository _payments;
    private readonly ITransactionMethodRepository _methods;
    private readonly PaymentOwnershipService _ownership;
    private readonly IPaymentAmountPort _amounts;
    private readonly IExecuteAtomically _transaction;
    private readonly IPaymentLockService _paymentLock;
    private readonly IPaymentGatewayFactory _gateways;

    public PaymentCreationService(IPaymentRepository payments, ITransactionMethodRepository methods,
        PaymentOwnershipService ownership, IPaymentAmountPort amounts, IExecuteAtomically transaction,
        IPaymentLockService paymentLock, IPaymentGatewayFactory gateways)
    {
        _payments = payments;
        _methods = methods;
        _ownership = ownership;
        _amounts = amounts;
        _transaction = transaction;
        _paymentLock = paymentLock;
        _gateways = gateways;
    }

    public async Task<(Guid PaymentId, Guid? ReplacedPaymentId)> ExecuteAsync(Guid customerId, string? paymentType,
        Guid refId, Guid transactionMethodId, bool replace, CancellationToken cancellationToken)
    {
        PaymentType type = PaymentInputParser.RequiredType(paymentType);
        CreationOutcome outcome = await _transaction.ExecuteAtomicallyAsync(async () =>
        {
            await _paymentLock.LockReferenceAsync(type, refId, cancellationToken);
            if (!await _ownership.IsOwnedAsync(type, refId, customerId, cancellationToken))
            {
                throw new BusinessException(BusinessExceptionCode.FORBIDDEN, BusinessExceptionMessage.PaymentNotOwned);
            }
            List<Payment> history = await _payments.GetByRefIdAsync(refId, type, cancellationToken);
            if (history.Any(item => PaymentRules.IsPaid(item.Status)))
            {
                return new CreationOutcome(null, null, BusinessExceptionMessage.PaymentAlreadyPaid);
            }
            List<Payment> pending = history.Where(item => PaymentRules.IsPending(item.Status)).ToList();
            EnsurePendingCount(pending, replace);

            TransactionMethod method = await _methods.GetByIdAsync(transactionMethodId, cancellationToken)
                ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.TransactionMethodNotFound);
            if (!PaymentRules.IsSupportedMethod(method))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentGatewayNotConfigured);
            }
            long amount = await _amounts.GetAmountAsync(type, refId, cancellationToken);
            if (!PaymentRules.HasValidAmount(amount))
            {
                throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, BusinessExceptionMessage.PaymentAmountInvalid);
            }

            Payment? original = pending.SingleOrDefault();
            GatewayPaymentResult? result = null;
            if (replace && original != null)
            {
                TransactionMethod previousMethod = await _methods.GetByIdAsync(original.TransactionMethodId, cancellationToken)
                    ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.TransactionMethodNotFound);
                if (!PaymentRules.IsSupportedMethod(previousMethod))
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentGatewayNotConfigured);
                }
                if (previousMethod.Type == TransactionMethodType.ONLINE && !string.IsNullOrWhiteSpace(original.PaymentUrl))
                {
                    // Keep the reference lock but no payment row lock during the network call: IPNs can commit.
                    try
                    {
                        IPaymentGatewayStrategy gateway = await _gateways.GetStrategyAsync(previousMethod.Id, cancellationToken);
                        result = await gateway.QueryAsync(original, cancellationToken);
                    }
                    catch (Exception error) when (error is HttpRequestException || error is System.Text.Json.JsonException
                        || error is InvalidOperationException || error is KeyNotFoundException || error is BusinessException
                        || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested))
                    {
                        result = new GatewayPaymentResult(GatewayPaymentStatus.Unknown);
                    }
                }
            }

            if (replace && original != null && result == null
                && !PaymentRules.IsDifferentMethod(original.TransactionMethodId, transactionMethodId))
            {
                return new CreationOutcome(null, null, BusinessExceptionMessage.PaymentMethodUnchanged);
            }

            // Re-read under row locks after querying so a callback is never overwritten by stale state.
            List<Payment> currentRows = new List<Payment>();
            foreach (Payment item in history.OrderBy(item => item.Id))
            {
                Payment? current = await _payments.GetByIdForUpdateAsync(item.Id, cancellationToken);
                if (current != null)
                {
                    currentRows.Add(current);
                }
            }
            if (currentRows.Any(item => PaymentRules.IsPaid(item.Status)))
            {
                return new CreationOutcome(null, null, BusinessExceptionMessage.PaymentAlreadyPaid);
            }
            pending = currentRows.Where(item => PaymentRules.IsPending(item.Status)).ToList();
            EnsurePendingCount(pending, replace);
            Guid? replacedId = null;
            if (original != null && result != null)
            {
                Payment current = currentRows.Single(item => item.Id == original.Id);
                if (result.Status == GatewayPaymentStatus.Success)
                {
                    current.ConfirmVerifiedOnline(result.TransactionRef);
                    await _payments.UpdateAsync(current, cancellationToken);
                    // Return an outcome so SUCCESS commits before the caller receives HTTP 409.
                    return new CreationOutcome(null, null, BusinessExceptionMessage.PaymentAlreadyPaid);
                }
                if (result.Status != GatewayPaymentStatus.Failed)
                {
                    if (result.Status == GatewayPaymentStatus.Pending)
                    {
                        return new CreationOutcome(null, null, BusinessExceptionMessage.OnlineReplacementUnavailable);
                    }
                    return new CreationOutcome(null, null, BusinessExceptionMessage.PaymentStatusUnconfirmed);
                }
                if (current.Status == TransactionStatus.PENDING)
                {
                    current.FailOnline(result.TransactionRef);
                    await _payments.UpdateAsync(current, cancellationToken);
                }
                replacedId = current.Id;
            }
            else if (pending.Count == 1)
            {
                Payment previous = pending[0];
                TransactionMethod previousMethod = await _methods.GetByIdAsync(previous.TransactionMethodId, cancellationToken)
                    ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.TransactionMethodNotFound);
                previous.CancelForReplacement(previousMethod.Type);
                await _payments.UpdateAsync(previous, cancellationToken);
                replacedId = previous.Id;
            }

            // Cancellation or fee changes can commit while the gateway request is in flight.
            long currentAmount = await _amounts.GetAmountAsync(type, refId, cancellationToken);
            if (!PaymentRules.MatchesReferenceAmount(amount, currentAmount))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentReferenceAmountChanged);
            }
            Payment payment = new Payment(type, refId, method.Id, amount, method);
            await _payments.AddAsync(payment, cancellationToken);
            return new CreationOutcome(payment.Id, replacedId, null);
        }, cancellationToken);

        if (outcome.Error != null)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, outcome.Error);
        }
        return (outcome.PaymentId!.Value, outcome.ReplacedPaymentId);
    }

    private static void EnsurePendingCount(List<Payment> pending, bool replace)
    {
        if (pending.Count > 1)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.MultiplePendingPayments);
        }
        if (!replace && pending.Count > 0)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PendingPaymentExists);
        }
    }

    private sealed record CreationOutcome(Guid? PaymentId, Guid? ReplacedPaymentId, string? Error);
}
