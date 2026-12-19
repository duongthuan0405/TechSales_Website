using CommonModule.BusinessExceptions;
using PaymentRefundModule.Application.Exceptions;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Repositories;
using PaymentRefundModule.Application.Services.Payments;
using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Rules;

namespace PaymentRefundModule.Application.Services;

internal sealed class PaymentCheckoutService
{
    private readonly IPaymentRepository _payments;
    private readonly PaymentOwnershipService _ownership;
    private readonly IPaymentGatewayFactory _gatewayFactory;
    private readonly IExecuteAtomically _transaction;
    private readonly IPaymentLockService _paymentLock;
    private readonly IPaymentAmountPort _amounts;

    public PaymentCheckoutService(IPaymentRepository payments,
        PaymentOwnershipService ownership, IPaymentGatewayFactory gatewayFactory, IExecuteAtomically transaction,
        IPaymentLockService paymentLock, IPaymentAmountPort amounts)
    {
        _payments = payments;
        _ownership = ownership;
        _gatewayFactory = gatewayFactory;
        _transaction = transaction;
        _paymentLock = paymentLock;
        _amounts = amounts;
    }

    public async Task<PaymentCheckoutSession> CheckoutAsync(
        Guid customerId, Guid paymentId, string? clientIpAddress, CancellationToken cancellationToken)
    {
        Payment? payment = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentNotFound);
        }
        if (!await _ownership.IsOwnedAsync(payment, customerId, cancellationToken))
        {
            throw new BusinessException(BusinessExceptionCode.FORBIDDEN, BusinessExceptionMessage.PaymentNotOwned);
        }
        if (payment.TransactionMethod == null || !PaymentRules.IsSupportedMethod(payment.TransactionMethod))
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentGatewayNotConfigured);
        }

        Guid referenceId = payment.OrderId ?? payment.RepairRequestId
            ?? throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, BusinessExceptionMessage.PaymentReferenceInvalid);

        // The provider rejects cancelled orders, including checkout by PaymentId and cached URLs.
        await _amounts.GetAmountAsync(payment.Type, referenceId, cancellationToken);

        if (PaymentRules.NeedsCheckoutReconciliation(payment)
            || PaymentRules.CanRenewCheckout(payment))
        {
            // Commit the verified outcome and replacement BEFORE calling create at the gateway.
            // A failed network call must not restore the old expired payment to PENDING.
            (Guid? preparedId, string? verifiedUrl) = await PrepareCheckoutAsync(payment, referenceId, cancellationToken);
            if (!preparedId.HasValue)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentAlreadyPaid);
            }
            if (verifiedUrl != null)
            {
                return new PaymentCheckoutSession(preparedId.Value, verifiedUrl);
            }
            payment = await _payments.GetByIdAsync(preparedId.Value, cancellationToken)
                ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentNotFound);
        }

        return await _transaction.ExecuteAtomicallyAsync(async () =>
        {
            if (!await _paymentLock.TryLockReferenceAsync(payment.Type, referenceId, cancellationToken))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.CheckoutInProgress);
            }

            Payment latest = await _payments.GetByIdAsync(payment.Id, cancellationToken)
                ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentNotFound);
            TransactionMethod method = latest.TransactionMethod
                ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.TransactionMethodNotFound);
            PaymentRules.EnsureCheckoutAllowed(method.Type, latest.Status);
            if (PaymentRules.NeedsCheckoutReconciliation(latest))
            {
                // Another checkout saved a URL after preparation. Retry through the query path.
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.CheckoutInProgress);
            }

            // Do not lock the payment row during the network call: callbacks can still update its status.
            IPaymentGatewayStrategy strategy = await _gatewayFactory.GetStrategyAsync(method.Id, cancellationToken);
            PaymentCheckoutResult result = await strategy.CheckoutAsync(
                new PaymentCheckoutRequest(latest.Id, latest.Amount, clientIpAddress), cancellationToken);
            // Reload under lock so a callback received during checkout is not overwritten.
            Payment? current = await _payments.GetByIdForUpdateAsync(payment.Id, cancellationToken);
            if (current == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentNotFound);
            }

            current.SetPaymentUrl(result.PaymentUrl);
            await _payments.UpdateAsync(current, cancellationToken);
            return new PaymentCheckoutSession(current.Id, current.PaymentUrl!);
        }, cancellationToken);
    }

    private Task<(Guid? PaymentId, string? VerifiedUrl)> PrepareCheckoutAsync(
        Payment original, Guid referenceId, CancellationToken cancellationToken)
    {
        return _transaction.ExecuteAtomicallyAsync<(Guid?, string?)>(async () =>
        {
            if (!await _paymentLock.TryLockReferenceAsync(original.Type, referenceId, cancellationToken))
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.CheckoutInProgress);
            }

            List<Payment> history = await _payments.GetByRefIdAsync(referenceId, original.Type, cancellationToken);
            if (history.Any(item => PaymentRules.IsPaid(item.Status)))
            {
                return (null, null);
            }
            List<Payment> pending = history.Where(item => PaymentRules.IsPending(item.Status)).ToList();
            if (pending.Count > 1)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.MultiplePendingPayments);
            }

            Payment current = await _payments.GetByIdAsync(original.Id, cancellationToken)
                ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentNotFound);
            if (pending.Count == 1 && pending[0].Id != current.Id)
            {
                if (!PaymentRules.CanRenewCheckout(current)
                    || pending[0].TransactionMethodId != current.TransactionMethodId)
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PendingPaymentChanged);
                }
                current = pending[0];
            }

            if (PaymentRules.NeedsCheckoutReconciliation(current))
            {
                IPaymentGatewayStrategy checkoutStrategy = await _gatewayFactory.GetStrategyAsync(
                    current.TransactionMethodId, cancellationToken);
                if (checkoutStrategy.CanReuseCheckoutUrl(current, DateTimeOffset.UtcNow))
                {
                    // Reopen the same verified, unexpired link. This never creates another transaction.
                    current = await _payments.GetByIdForUpdateAsync(current.Id, cancellationToken)
                        ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentNotFound);
                    if (PaymentRules.IsPaid(current.Status))
                    {
                        return (null, null);
                    }
                    PaymentRules.EnsureCheckoutAllowed(current.TransactionMethod!.Type, current.Status);
                    if (checkoutStrategy.CanReuseCheckoutUrl(current, DateTimeOffset.UtcNow))
                    {
                        return (current.Id, current.PaymentUrl);
                    }
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.CheckoutInProgress);
                }
                // Leave the payment row unlocked while querying: an IPN may arrive meanwhile.
                GatewayPaymentResult result;
                try
                {
                    IPaymentGatewayStrategy strategy = await _gatewayFactory.GetStrategyAsync(
                        current.TransactionMethodId, cancellationToken);
                    result = await strategy.QueryAsync(current, cancellationToken);
                }
                catch (Exception exception) when (exception is HttpRequestException
                    || exception is System.Text.Json.JsonException || exception is InvalidOperationException
                    || exception is KeyNotFoundException
                    || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentStatusUnconfirmed);
                }

                current = await _payments.GetByIdForUpdateAsync(current.Id, cancellationToken)
                    ?? throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.PaymentNotFound);
                if (PaymentRules.IsPaid(current.Status))
                {
                    return (null, null);
                }
                if (result.Status == GatewayPaymentStatus.Success)
                {
                    current.ConfirmOnline(result.TransactionRef);
                    await _payments.UpdateAsync(current, cancellationToken);
                    return (null, null);
                }
                if (result.Status == GatewayPaymentStatus.Pending)
                {
                    PaymentRules.EnsureCheckoutAllowed(current.TransactionMethod!.Type, current.Status);
                    return (current.Id, current.PaymentUrl);
                }
                if (result.Status == GatewayPaymentStatus.Failed)
                {
                    current.RecordExpiredCheckout(result.TransactionRef);
                    await _payments.UpdateAsync(current, cancellationToken);
                }
                else
                {
                    throw new BusinessException(BusinessExceptionCode.CONFLICT, BusinessExceptionMessage.PaymentStatusUnconfirmed);
                }
            }

            if (!PaymentRules.CanRenewCheckout(current))
            {
                PaymentRules.EnsureCheckoutAllowed(current.TransactionMethod!.Type, current.Status);
                return (current.Id, null);
            }

            long amount = await _amounts.GetAmountAsync(current.Type, referenceId, cancellationToken);
            if (!PaymentRules.HasValidAmount(amount))
            {
                throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, BusinessExceptionMessage.PaymentAmountInvalid);
            }
            Payment replacement = new Payment(current.Type, referenceId, current.TransactionMethodId,
                amount, current.TransactionMethod);
            await _payments.AddAsync(replacement, cancellationToken);
            return (replacement.Id, null);
        }, cancellationToken);
    }
}
