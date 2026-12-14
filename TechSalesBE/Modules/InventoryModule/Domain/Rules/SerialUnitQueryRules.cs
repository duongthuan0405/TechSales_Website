namespace InventoryModule.Domain.Rules;

internal static class SerialUnitQueryRules
{
    public static bool ValidSerial(string? serialNumber)
    {
        return ProductUnitRules.IsValidSerialNumber(serialNumber?.Trim());
    }

    public static bool ValidProductFilter(Guid? productId)
    {
        return !productId.HasValue || InventoryRules.IsValidProductId(productId.Value);
    }
}
