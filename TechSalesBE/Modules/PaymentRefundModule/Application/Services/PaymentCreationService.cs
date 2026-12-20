using CommonModule.BusinessExceptions;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;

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
    private readonly IPaymentActivityLog? _activityLog;
    private readonly IPaymentNotifications? _notifications;
    private readonly ILogger<PaymentCreationService> _logger;

    public PaymentCreationService(IPaymentRepository payments, ITransactionMethodRepository methods,
        PaymentOwnershipService ownership, IPaymentAmountPort amounts, IExecuteAtomically transaction,
        IPaymentLockService paymentLock, IPaymentGatewayFactory gateways,
        IPaymentActivityLog? activityLog = null, ILogger<PaymentCreationService>? logger = null,
        IPaymentNotifications? notifications = null)
    {
        _payments = payments;
        _methods = methods;
        _ownership = ownership;
        _amounts = amounts;
        _transaction = transaction;
        _paymentLock = paymentLock;
        _gateways = gateways;
        _activityLog = activityLog;
        _notifications = notifications;
        _logger = logger ?? NullLogger<PaymentCreationService>.Instance;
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
            string? gatewayAction = null;
            Guid? gatewayPaymentId = null;
            if (original != null && result != null)
            {
                Payment current = currentRows.Single(item => item.Id == original.Id);
                if (result.Status == GatewayPaymentStatus.Success)
                {
                    bool changed = current.ConfirmVerifiedOnline(result.TransactionRef);
                    if (changed) await _payments.UpdateAsync(current, cancellationToken);
                    // Return an outcome so SUCCESS commits before the caller receives HTTP 409.
                    return new CreationOutcome(null, null, BusinessExceptionMessage.PaymentAlreadyPaid,
                        changed ? "PAYMENT_GATEWAY_SUCCEEDED" : null, changed ? current.Id : null);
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
                    if (current.FailOnline(result.TransactionRef))
                    {
                        await _payments.UpdateAsync(current, cancellationToken);
                        gatewayAction = "PAYMENT_GATEWAY_FAILED";
                        gatewayPaymentId = current.Id;
                    }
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
            return new CreationOutcome(payment.Id, replacedId, null, gatewayAction, gatewayPaymentId,
                replacedId.HasValue && result is null);
        }, cancellationToken);

        if (outcome.GatewayAction is not null && outcome.GatewayPaymentId.HasValue)
            await RecordEventAsync(outcome.GatewayAction, outcome.GatewayPaymentId.Value, "GATEWAY", null, cancellationToken);
        if (outcome.Error != null)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, outcome.Error);
        }
        Guid createdId = outcome.PaymentId!.Value;
        await RecordEventAsync("PAYMENT_CREATED", createdId, "USER",
            JsonSerializer.Serialize(new { type = type.ToString(), refId, transactionMethodId }), cancellationToken);
        if (outcome.ReplacedPaymentId.HasValue)
        {
            await RecordEventAsync("PAYMENT_METHOD_CHANGED", createdId, "USER",
                JsonSerializer.Serialize(new { type = type.ToString(), refId, transactionMethodId,
                    replacedPaymentId = outcome.ReplacedPaymentId.Value }), cancellationToken);
            if (outcome.ReplacedWasCancelled)
                await RecordEventAsync("PAYMENT_CANCELLED", outcome.ReplacedPaymentId.Value, "USER",
                    JsonSerializer.Serialize(new { replacementPaymentId = createdId }), cancellationToken);
        }
        return (createdId, outcome.ReplacedPaymentId);
    }

    private async Task RecordEventAsync(string action, Guid paymentId, string source, string? changes,
        CancellationToken cancellationToken)
    {
        await PaymentNotificationDelivery.TryPublishAsync(_notifications, action, paymentId, null,
            _logger, cancellationToken);
        if (_activityLog is null) return;
        try
        {
            await _activityLog.WriteAsync(action, "Payment", paymentId, source, changes, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(error, "Payment creation audit failed for {Action} {PaymentId}", action, paymentId);
        }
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

    private sealed record CreationOutcome(Guid? PaymentId, Guid? ReplacedPaymentId, string? Error,
        string? GatewayAction = null, Guid? GatewayPaymentId = null, bool ReplacedWasCancelled = false);
}
