namespace OrderingModule.Domain.Rules;

internal static class OrderSerialQueryRules
{
    public static bool ValidSerial(string? serialNumber)
    {
        return OrderItemUnitRules.IsValidSerialNumber(serialNumber?.Trim()) && !serialNumber!.Contains('\0');
    }

    public static bool ValidProductFilter(Guid? productId)
    {
        return !productId.HasValue || productId.Value != Guid.Empty;
    }
}
