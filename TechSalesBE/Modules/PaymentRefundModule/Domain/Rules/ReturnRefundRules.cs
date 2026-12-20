using PaymentRefundModule.Domain.Enums;

namespace PaymentRefundModule.Domain.Rules;

internal static class ReturnRefundRules
{
    public static bool IsReady(string status, long? amount, bool ready)
    {
        return status == "PROCESSING" && ready && amount.HasValue && amount.Value >= 0;
    }

    public static bool IsMatchingRefund(Guid? savedOrder, Guid order, long savedAmount,
        long approved, TransactionStatus status)
    {
        return savedOrder == order && savedAmount == approved
            && (status == TransactionStatus.PENDING || status == TransactionStatus.SUCCESS);
    }

    public static bool CanConfirm(RefundType? type, Guid? orderId, Guid? ticketId, TransactionStatus status)
    {
        return status == TransactionStatus.PENDING && orderId.HasValue
            && (type == RefundType.ORDER_CANCELATION
                || (type == RefundType.ORDER_RETURN && ticketId.HasValue));
    }
}
