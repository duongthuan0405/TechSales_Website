using CommonModule.Domain.Exceptions;
using InventoryModule.Domain.Exceptions;

namespace InventoryModule.Domain.Rules;

internal static class ReservationRules
{
    internal const string InvalidMessage = "Thông tin giữ hàng theo đơn không hợp lệ.";
    internal const string ConflictMessage = "Hàng giữ hoặc serial của đơn không còn hợp lệ.";

    public static void EnsureSufficientSuggestions(int available, int requested)
    {
        if (available != requested)
        {
            throw new DomainException(DomainExceptionCode.INSUFFICIENT_AVAILABLE_STOCK, DomainExceptionMessage.InsufficientAvailableSerials);
        }
    }

    public static void Ensure(bool condition)
    {
        if (!condition)
        {
            throw new DomainException(DomainExceptionCode.RESERVATION_CONFLICT, ConflictMessage);
        }
    }
}
