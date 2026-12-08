using OrderingModule.Domain.Constants;
using OrderingModule.Domain.Enums;

namespace OrderingModule.Domain.Rules;

internal static class OrderReadRules
{
    public static bool CanTakePayment(OrderStatus status)
    {
        return status != OrderStatus.CANCELLED;
    }

    public static bool IsValidId(Guid id)
    {
        return id != Guid.Empty;
    }

    public static bool IsValidOptionalId(Guid? id)
    {
        return !id.HasValue || IsValidId(id.Value);
    }

    public static bool IsValidPageNumber(int pageNumber)
    {
        return pageNumber > 0;
    }

    public static bool IsValidPageSize(int pageSize)
    {
        return pageSize > 0 && pageSize <= OrderQueryLimits.MaximumPageSize;
    }

    public static bool IsValidPagination(int pageNumber, int pageSize)
    {
        return IsValidPageNumber(pageNumber) && IsValidPageSize(pageSize)
            && ((long)pageNumber - 1) * pageSize <= int.MaxValue;
    }

    public static bool IsValidRange(DateTimeOffset? from, DateTimeOffset? to)
    {
        return !from.HasValue || !to.HasValue || from.Value <= to.Value;
    }

    public static bool IsValidStatus(string? status)
    {
        if (status == null)
        {
            return true;
        }

        foreach (string name in Enum.GetNames<OrderStatus>())
        {
            if (string.Equals(name, status, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static OrderStatus? ParseStatus(string? status)
    {
        if (status == null)
        {
            return null;
        }

        return Enum.Parse<OrderStatus>(status, ignoreCase: true);
    }

    public static bool IsOwnedBy(Guid ownerId, Guid actorId)
    {
        return IsValidId(actorId) && ownerId == actorId;
    }

    public static bool CanCustomerViewSerials(OrderStatus status)
    {
        return status == OrderStatus.SHIPPING || status == OrderStatus.DELIVERED;
    }
}
