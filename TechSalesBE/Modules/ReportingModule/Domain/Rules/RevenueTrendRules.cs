using ReportingModule.Domain.ValueObjects;

namespace ReportingModule.Domain.Rules;

internal static class RevenueTrendRules
{
    internal static List<RevenueTrendPeriod> Group(RecognizedRevenue revenue, DateOnly from, DateOnly to,
        RevenueGrouping grouping)
    {
        Dictionary<DateOnly, long> sales = TotalsByPeriod(revenue.Sales, grouping);
        Dictionary<DateOnly, long> repairs = TotalsByPeriod(revenue.Repairs, grouping);
        Dictionary<DateOnly, long> refunds = TotalsByPeriod(revenue.Refunds, grouping);

        DateOnly first = StartOfPeriod(from, grouping);
        DateOnly last = StartOfPeriod(to, grouping);
        List<RevenueTrendPeriod> periods = [];
        DateOnly start = first;
        while (true)
        {
            long sale = sales.GetValueOrDefault(start);
            long repair = repairs.GetValueOrDefault(start);
            long refund = refunds.GetValueOrDefault(start);
            long gross = checked(sale + repair);
            periods.Add(new RevenueTrendPeriod(start, sale, repair, gross, refund, gross - refund));
            if (start == last)
            {
                return periods;
            }

            start = grouping switch
            {
                RevenueGrouping.Month => start.AddMonths(1),
                RevenueGrouping.Year => start.AddYears(1),
                _ => start.AddDays(1)
            };
        }
    }

    private static Dictionary<DateOnly, long> TotalsByPeriod(List<RevenueEntry> entries, RevenueGrouping grouping)
    {
        return entries.GroupBy(entry => StartOfPeriod(ReportPeriod.ToVietnamDate(entry.At), grouping))
            .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Amount));
    }

    private static DateOnly StartOfPeriod(DateOnly date, RevenueGrouping grouping)
    {
        return grouping switch
        {
            RevenueGrouping.Month => new DateOnly(date.Year, date.Month, 1),
            RevenueGrouping.Year => new DateOnly(date.Year, 1, 1),
            _ => date
        };
    }
}

internal enum RevenueGrouping
{
    Day,
    Month,
    Year
}

internal sealed record RevenueTrendPeriod(DateOnly PeriodStart, long SalesRevenue, long RepairRevenue,
    long GrossRevenue, long RecognizedRevenueRefundAmount, long NetRevenue);
