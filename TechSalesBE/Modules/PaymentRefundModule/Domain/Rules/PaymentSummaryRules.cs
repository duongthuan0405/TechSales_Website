using PaymentRefundModule.Domain.Entities;
using PaymentRefundModule.Domain.Enums;

namespace PaymentRefundModule.Domain.Rules;

internal static class PaymentSummaryRules
{
    public static string GetOverallStatus(List<Payment> payments)
    {
        if (payments.Any(payment => payment.Status == TransactionStatus.SUCCESS))
        {
            return nameof(TransactionStatus.SUCCESS);
        }
        if (payments.Any(payment => payment.Status == TransactionStatus.PENDING))
        {
            return nameof(TransactionStatus.PENDING);
        }
        return payments.OrderByDescending(payment => payment.CreatedAt).ThenBy(payment => payment.Id)
            .Select(payment => payment.Status.ToString()).FirstOrDefault() ?? "NOT_CREATED";
    }
}
