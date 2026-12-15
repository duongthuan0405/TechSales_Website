using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.ValueObjects;

namespace AfterSaleModule.Domain.Rules;

internal static class AfterSaleSerialRules
{
    public static bool ValidProductFilter(Guid? productId)
    {
        return !productId.HasValue || productId.Value != Guid.Empty;
    }

    public static AfterSaleCustody DescribeReturn(AfterSaleReturnRecord item)
    {
        bool accepted = item.Decision == ReturnItemDecision.ACCEPTED;
        bool held = !item.ReturnedToCustomer;
        if (accepted)
        {
            held = !item.InventoryProcessed;
        }
        return new AfterSaleCustody(item.TicketId, "RETURN", item.OrderId, item.ProductId,
            item.SerialNumber, held, accepted && item.InventoryProcessed);
    }

    public static AfterSaleCustody DescribeRepair(AfterSaleRepairRecord item)
    {
        // CANCELLED without physical handover still holds the serial.
        return new AfterSaleCustody(item.TicketId, "REPAIR", item.OrderId, item.ProductId,
            item.SerialNumber, !item.DeliveredToCustomer, false);
    }

    public static AfterSaleSerialAssessment Assess(Guid productId, string serialNumber,
        List<AfterSaleSale> sales, List<AfterSaleUnit> units, List<AfterSaleCustody> history)
    {
        // Never filter to DELIVERED before selecting the current sale.
        AfterSaleSale? sale = sales.Where(item => item.ProductId == productId && item.SerialNumber == serialNumber)
            .OrderByDescending(item => item.OrderedAt).ThenByDescending(item => item.OrderId).FirstOrDefault();
        AfterSaleUnit? unit = units.SingleOrDefault(item => item.ProductId == productId && item.SerialNumber == serialNumber);
        List<AfterSaleCustody> records = history.Where(item => item.ProductId == productId && item.SerialNumber == serialNumber).ToList();
        List<AfterSaleCustody> holds = records.Where(item => item.IsHeld)
            .OrderBy(item => item.TicketType, StringComparer.Ordinal).ThenBy(item => item.TicketId).ToList();
        bool returned = sale != null && records.Any(item => item.OrderId == sale.OrderId && item.WasReturned);
        string? code = null;
        string? reason = null;
        if (holds.Count > 0)
        {
            code = AfterSaleSerialBlockCode.HeldByTicket;
            reason = DomainExceptionMessage.SerialHeldByTicket;
        }
        else if (returned)
        {
            code = AfterSaleSerialBlockCode.AlreadyReturned;
            reason = DomainExceptionMessage.SerialAlreadyReturned;
        }
        else if (sale == null)
        {
            code = AfterSaleSerialBlockCode.NoSale;
            reason = DomainExceptionMessage.SerialNoSale;
        }
        else if (sale.OrderStatus != "DELIVERED")
        {
            code = AfterSaleSerialBlockCode.OrderNotDelivered;
            reason = DomainExceptionMessage.SerialOrderNotDelivered;
        }
        else if (unit == null)
        {
            code = AfterSaleSerialBlockCode.UnitNotFound;
            reason = DomainExceptionMessage.SerialUnitNotFound;
        }
        else if (unit.Status != "SOLD")
        {
            code = AfterSaleSerialBlockCode.UnitNotSold;
            reason = DomainExceptionMessage.SerialUnitNotSold;
        }
        bool eligible = code == null;
        return new AfterSaleSerialAssessment(productId, serialNumber, sale, eligible, eligible, code, reason, returned, holds);
    }
}
