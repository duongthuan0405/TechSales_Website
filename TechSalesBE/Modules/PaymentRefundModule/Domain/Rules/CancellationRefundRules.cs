using PaymentRefundModule.Domain.Enums;

namespace PaymentRefundModule.Domain.Rules;

internal static class CancellationRefundRules
{
    public static long GetOutstandingAmount(long collected, long successfulRefunds, long pendingRefunds)
    {
        return Math.Max(0, checked(checked(collected - successfulRefunds) - pendingRefunds));
    }

    public static bool CanCancelUnpaid(TransactionStatus status)
    {
        return status == TransactionStatus.PENDING;
    }

    public static bool IsConfirmationRetry(TransactionStatus status, string? savedReference, string reference)
    {
        return status == TransactionStatus.SUCCESS && string.Equals(savedReference, reference, StringComparison.Ordinal);
    }

    public static bool HasRefundCapacity(long amount, long collected, long reserved)
    {
        return amount > 0 && amount <= checked(collected - reserved);
    }
}
