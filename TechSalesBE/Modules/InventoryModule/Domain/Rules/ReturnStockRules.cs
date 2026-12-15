using InventoryModule.Domain.Entities;
using InventoryModule.Domain.Enums;
using InventoryModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;
using InventoryModule.Domain.Exceptions;
namespace InventoryModule.Domain.Rules;
internal static class ReturnStockRules
{
    public const string InvalidCode = DomainExceptionCode.InvalidReturn;
    public const string ConflictCode = DomainExceptionCode.ReturnConflict;
    public const string InvalidMessage = DomainExceptionMessage.InvalidReturn;
    public const string ConflictMessage = DomainExceptionMessage.ReturnConflict;
    public static bool Valid(Guid operationId, Guid productId, string serial, string target)
    {
        return operationId != Guid.Empty && productId != Guid.Empty && ProductUnitRules.IsValidSerialNumber(serial)
            && serial == serial.Trim() && (target == "IN_STOCK" || target == "DAMAGED");
    }
    public static bool IsReplay(ReturnStockReceipt? previous, Guid operationId, Guid productId, string serial, string target)
    {
        if (!Valid(operationId, productId, serial, target))
        {
            throw new DomainException(InvalidCode, InvalidMessage);
        }
        if (previous == null)
        {
            return false;
        }
        if (previous.ProductId != productId || previous.SerialNumber != serial || previous.TargetStatus != target)
        {
            throw new DomainException(ConflictCode, ConflictMessage);
        }
        return true;
    }
    public static void EnsureSold(ProductUnitStatus status, string target)
    {
        if (status != ProductUnitStatus.SOLD || (target != "IN_STOCK" && target != "DAMAGED"))
        {
            throw new DomainException(InvalidCode, InvalidMessage);
        }
    }
}
