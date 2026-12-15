namespace AfterSaleModule.Domain.Rules;

internal static class RepairTicketBillingRules
{
    public static long? GetTotalAmount(List<long?> itemAmounts)
    {
        if (itemAmounts.Count == 0)
        {
            return null;
        }

        long total = 0;
        foreach (long? amount in itemAmounts)
        {
            if (!amount.HasValue || amount.Value < 0)
            {
                return null;
            }
            total = checked(total + amount.Value);
        }
        return total;
    }
}
