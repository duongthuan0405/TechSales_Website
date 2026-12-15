using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.Rules;

internal static class RepairTicketReadRules
{
    public static bool ValidId(Guid id)
    {
        return id != Guid.Empty;
    }

    public static bool ValidOptionalId(Guid? id)
    {
        return !id.HasValue || id.Value != Guid.Empty;
    }

    public static bool ValidPagination(int pageNumber, int pageSize)
    {
        return pageNumber >= RepairReadLimits.DefaultPageNumber && pageSize > 0
            && pageSize <= RepairReadLimits.MaximumPageSize
            && pageNumber <= int.MaxValue / pageSize;
    }

    public static bool ValidTicketStatus(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            || (Enum.TryParse(value.Trim(), true, out RepairTicketStatus status)
                && Enum.IsDefined(status)
                && string.Equals(status.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static bool ValidItemStatus(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            || (Enum.TryParse(value.Trim(), true, out RepairTicketItemStatus status)
                && Enum.IsDefined(status)
                && string.Equals(status.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static RepairTicketStatus? ParseTicketStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        return Enum.Parse<RepairTicketStatus>(value.Trim(), true);
    }

    public static RepairTicketItemStatus? ParseItemStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        return Enum.Parse<RepairTicketItemStatus>(value.Trim(), true);
    }

    public static bool ValidDateRange(DateTimeOffset? from, DateTimeOffset? to)
    {
        return !from.HasValue || !to.HasValue || from.Value <= to.Value;
    }

    public static bool ValidOptionalText(string? value, int maxLength)
    {
        return value == null || (!value.Contains('\0') && value.Trim().Length <= maxLength);
    }
}
