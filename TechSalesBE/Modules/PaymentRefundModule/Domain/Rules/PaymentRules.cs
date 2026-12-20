using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Domain.Entities;
using CommonModule.Domain.Exceptions;
using PaymentRefundModule.Domain.Exceptions;

namespace PaymentRefundModule.Domain.Rules;

internal static class PaymentRules
{
    public static bool IsDifferentMethod(Guid currentMethodId, Guid requestedMethodId)
    {
        return currentMethodId != requestedMethodId;
    }
    public static bool CanOpenManagementCheckout(TransactionMethod method)
    {
        return method.Type == TransactionMethodType.ONLINE && IsSupportedMethod(method);
    }
    public static bool CanCheckoutReference(bool isCancelled, long? amount)
    {
        return !isCancelled && amount.HasValue && HasValidAmount(amount.Value);
    }

    public static bool MatchesReferenceAmount(long paymentAmount, long? referenceAmount)
    {
        return referenceAmount.HasValue && paymentAmount == referenceAmount.Value;
    }

    public static bool NeedsCheckoutReconciliation(Payment payment)
    {
        return IsPending(payment.Status) && !string.IsNullOrWhiteSpace(payment.PaymentUrl);
    }

    public static bool CanRenewCheckout(Payment payment)
    {
        return payment.Status == TransactionStatus.FAILED
            && payment.FailureReason == DomainExceptionMessage.PaymentLinkExpired;
    }

    public static bool IsSupportedMethod(TransactionMethod method)
    {
        return method.Type == TransactionMethodType.CASH
            || MatchesGateway(method.Type, method.Code, "VNPAY");
    }

    public static GatewayPaymentStatus VnpayQueryStatus(string status)
    {
        return status switch
        {
            "00" => GatewayPaymentStatus.Success,
            "01" => GatewayPaymentStatus.Pending,
            "02" => GatewayPaymentStatus.Failed,
            _ => GatewayPaymentStatus.Unknown
        };
    }

    public static void EnsureValidPaymentUrl(string paymentUrl)
    {
        if (!Uri.TryCreate(paymentUrl, UriKind.Absolute, out Uri? uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new DomainException(DomainExceptionCode.PaymentUrlInvalid, DomainExceptionMessage.PaymentUrlInvalid);
        }
    }

    public static bool CanRecordOnlineFailure(TransactionMethod? method, TransactionStatus status)
    {
        return method != null && method.Type == TransactionMethodType.ONLINE
            && status == TransactionStatus.PENDING;
    }

    public static bool MatchesNotification(TransactionMethodType methodType, string? methodCode,
        string gatewayCode, long expectedAmount, long receivedAmount)
    {
        return MatchesGateway(methodType, methodCode, gatewayCode) && expectedAmount == receivedAmount;
    }

    public static bool MatchesGateway(TransactionMethodType methodType, string? methodCode, string gatewayCode)
    {
        return methodType == TransactionMethodType.ONLINE
            && !string.IsNullOrWhiteSpace(methodCode)
            && string.Equals(methodCode.Trim(), gatewayCode, StringComparison.OrdinalIgnoreCase);
    }

    public static void EnsureOnlineConfirmationAllowed(TransactionMethod? method,
        TransactionStatus status, string? currentReference, string incomingReference)
    {
        if (method == null || method.Type != TransactionMethodType.ONLINE)
        {
            throw new DomainException(DomainExceptionCode.OnlineMethodRequired, DomainExceptionMessage.OnlineMethodRequired);
        }
        if (string.IsNullOrWhiteSpace(incomingReference)
            || (status == TransactionStatus.SUCCESS && !string.Equals(currentReference, incomingReference, StringComparison.Ordinal)))
        {
            throw new DomainException(DomainExceptionCode.TransactionReferenceMismatch, DomainExceptionMessage.TransactionReferenceMismatch);
        }
        if (status != TransactionStatus.PENDING && status != TransactionStatus.SUCCESS)
        {
            throw new DomainException(DomainExceptionCode.PaymentNotPending, DomainExceptionMessage.PaymentNotPending);
        }
    }

    public static void EnsureCheckoutAllowed(TransactionMethodType methodType, TransactionStatus status)
    {
        if (methodType != TransactionMethodType.ONLINE)
        {
            throw new DomainException(DomainExceptionCode.OnlineMethodRequired, DomainExceptionMessage.OnlineMethodRequired);
        }
        if (!IsPending(status))
        {
            throw new DomainException(DomainExceptionCode.PaymentNotPending, DomainExceptionMessage.CheckoutNotAllowed(status));
        }
    }

    public static bool IsPending(TransactionStatus status) => status == TransactionStatus.PENDING;
    public static bool IsPaid(TransactionStatus status) => status == TransactionStatus.SUCCESS;

    public static void EnsureReplacementAllowed(TransactionStatus status, TransactionMethodType methodType, bool onlineSessionNotIssued = false)
    {
        if (methodType != TransactionMethodType.CASH
            && !(methodType == TransactionMethodType.ONLINE && onlineSessionNotIssued))
        {
            throw new DomainException(DomainExceptionCode.CashMethodRequired, DomainExceptionMessage.CashMethodRequired);
        }
        if (!IsPending(status))
        {
            throw new DomainException(DomainExceptionCode.PaymentNotPending, DomainExceptionMessage.PaymentNotPending);
        }
    }

    public static void EnsureCashConfirmationAllowed(TransactionMethodType methodType, TransactionStatus status)
    {
        if (methodType != TransactionMethodType.CASH)
        {
            throw new DomainException(DomainExceptionCode.CashMethodRequired, DomainExceptionMessage.CashMethodRequired);
        }
        if (status != TransactionStatus.PENDING && status != TransactionStatus.SUCCESS)
        {
            throw new DomainException(DomainExceptionCode.PaymentNotPending, DomainExceptionMessage.PaymentNotPending);
        }
    }

    public static bool ValidType(string? type)
    {
        return Enum.GetNames<PaymentType>().Any(name => string.Equals(name, type?.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static bool ValidStatus(string? status)
    {
        return Enum.GetNames<TransactionStatus>().Any(name => string.Equals(name, status?.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static bool HasValidAmount(long amount)
    {
        return amount > 0;
    }

    public static bool HasValidReference(PaymentType type, Guid refId)
    {
        return Enum.IsDefined(type) && refId != Guid.Empty;
    }
}
