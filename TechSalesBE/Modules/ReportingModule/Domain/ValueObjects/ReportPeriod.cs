using System.Globalization;

namespace ReportingModule.Domain.ValueObjects;

internal sealed class ReportPeriod
{
    private const string DateFormat = "yyyy-MM-dd";
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    internal ReportPeriod(DateOnly fromDate, DateOnly toDate)
    {
        DateTimeOffset firstMidnightUtc = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        FromInclusive = fromDate == DateOnly.MinValue
            ? DateTimeOffset.MinValue
            : firstMidnightUtc.Subtract(VietnamOffset);

        DateTimeOffset lastMidnightUtc = toDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        ToExclusive = lastMidnightUtc.Add(TimeSpan.FromDays(1) - VietnamOffset);
    }

    internal DateTimeOffset FromInclusive { get; }
    internal DateTimeOffset ToExclusive { get; }

    internal bool Contains(DateTimeOffset completedAt)
    {
        return completedAt >= FromInclusive && completedAt < ToExclusive;
    }

    internal static DateOnly ToVietnamDate(DateTimeOffset timestamp)
    {
        return DateOnly.FromDateTime(timestamp.ToOffset(VietnamOffset).DateTime);
    }

    internal static bool TryParseDate(string? text, out DateOnly date)
    {
        return DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    internal static DateOnly ParseDate(string? text)
    {
        return DateOnly.ParseExact(text!, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None);
    }

    internal static bool HasOrderedDates(string? from, string? to)
    {
        return !TryParseDate(from, out DateOnly first) || !TryParseDate(to, out DateOnly last) || first <= last;
    }
}
