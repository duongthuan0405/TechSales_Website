using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;

namespace AfterSaleModule.Domain.Rules;

internal static class ReturnTicketReadRules
{
    public static bool ValidIdFilter(Guid? id)
    {
        return !id.HasValue || ReturnTicketRules.ValidId(id.Value);
    }

    public static bool ValidPagination(int pageNumber, int pageSize)
    {
        return pageNumber >= ReturnReadLimits.DefaultPageNumber && pageSize > 0
            && pageSize <= ReturnReadLimits.MaximumPageSize && pageNumber <= int.MaxValue / pageSize;
    }

    public static bool ValidStatus(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            || (Enum.TryParse(value.Trim(), ignoreCase: true, out ReturnTicketStatus status)
                && Enum.IsDefined(status) && string.Equals(status.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static ReturnTicketStatus? ParseStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        return Enum.Parse<ReturnTicketStatus>(value.Trim(), ignoreCase: true);
    }

    public static bool ValidDateRange(DateTimeOffset? from, DateTimeOffset? to)
    {
        return !from.HasValue || !to.HasValue || from.Value <= to.Value;
    }

    public static bool ValidContactFilter(string? value)
    {
        return value == null || (!value.Contains('\0')
            && value.Trim().EnumerateRunes().Count() <= AfterSaleFieldLimits.ContactPhoneLength);
    }

    public static Guid? ResolveCustomerFilter(Guid actorId, bool isManagement, Guid? customerId)
    {
        if (!isManagement)
        {
            return actorId;
        }
        return customerId;
    }
}
