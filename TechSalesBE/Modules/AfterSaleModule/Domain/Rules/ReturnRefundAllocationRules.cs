using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Constants;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;

namespace AfterSaleModule.Domain.Rules;

internal static class ReturnRefundAllocationRules
{
    public static List<ReturnUnitAmount> Allocate(ReturnOrderPricing? snapshot, Guid orderId, Guid customerId)
    {
        Ensure(snapshot != null && snapshot.OrderId == orderId && snapshot.CustomerId == customerId
            && snapshot.OrderStatus == "DELIVERED" && snapshot.Lines != null && snapshot.Lines.Count >= ReturnTicketLimits.MinimumItemCount);
        ReturnOrderPricing order = snapshot!;
        Ensure(order.TotalProductAmount >= 0 && order.ShippingFee >= 0 && order.DiscountAmount >= 0 && order.TotalAmount >= 0);
        try
        {
            HashSet<Guid> products = new HashSet<Guid>();
            Dictionary<Guid, long> gross = new Dictionary<Guid, long>();
            long totalGross = 0;
            foreach (ReturnOrderLinePricing line in order.Lines)
            {
                Ensure(line != null && line.ProductId != Guid.Empty && products.Add(line.ProductId)
                    && line.UnitPrice >= 0 && line.Quantity > 0 && line.DeliveredSerials != null
                    && line.DeliveredSerials.Count == line.Quantity);
                Ensure(line!.DeliveredSerials.All(ReturnTicketRules.ValidSerial));
                Ensure(line.DeliveredSerials.Select(serial => serial.Trim()).Distinct(StringComparer.Ordinal).Count() == line.Quantity);
                long amount = checked(line.UnitPrice * line.Quantity);
                gross.Add(line.ProductId, amount);
                totalGross = checked(totalGross + amount);
            }
            Ensure(totalGross == order.TotalProductAmount);
            Ensure((BigInteger)totalGross + order.ShippingFee - order.DiscountAmount == order.TotalAmount);

            bool anyNet = order.Lines.Any(line => line.NetProductAmount.HasValue);
            bool allNet = order.Lines.All(line => line.NetProductAmount.HasValue);
            Ensure(!anyNet || allNet);
            long? productDiscount = order.ProductDiscountAmount;
            Dictionary<Guid, long> net = new Dictionary<Guid, long>();
            if (allNet)
            {
                long totalNet = 0;
                foreach (ReturnOrderLinePricing line in order.Lines)
                {
                    long amount = line.NetProductAmount!.Value;
                    Ensure(amount >= 0 && amount <= gross[line.ProductId]);
                    net.Add(line.ProductId, amount);
                    totalNet = checked(totalNet + amount);
                }
                long inferredDiscount = checked(totalGross - totalNet);
                Ensure(!productDiscount.HasValue || productDiscount.Value == inferredDiscount);
                productDiscount = inferredDiscount;
            }
            else if (!productDiscount.HasValue && order.DiscountAmount == 0)
            {
                productDiscount = 0;
            }
            Ensure(productDiscount.HasValue && productDiscount.Value >= 0 && productDiscount.Value <= totalGross
                && productDiscount.Value <= order.DiscountAmount
                && order.DiscountAmount - productDiscount.Value <= order.ShippingFee);

            if (!allNet)
            {
                net = AllocateLineDiscounts(gross, totalGross, productDiscount!.Value);
            }
            List<ReturnUnitAmount> amounts = new List<ReturnUnitAmount>();
            foreach (ReturnOrderLinePricing line in order.Lines.OrderBy(line => line.ProductId))
            {
                long baseAmount = net[line.ProductId] / line.Quantity;
                long remainder = net[line.ProductId] % line.Quantity;
                List<string> serials = line.DeliveredSerials.Select(serial => serial.Trim()).OrderBy(serial => serial, StringComparer.Ordinal).ToList();
                for (int index = 0; index < serials.Count; index++)
                {
                    long amount = baseAmount;
                    if (index < remainder)
                    {
                        amount = checked(amount + 1);
                    }
                    amounts.Add(new ReturnUnitAmount(line.ProductId, serials[index], amount));
                }
            }
            return amounts;
        }
        catch (OverflowException error)
        {
            throw new DomainException(DomainExceptionCode.ReturnAmountOverflow, DomainExceptionMessage.ReturnAmountOverflow, error);
        }
    }

    private static Dictionary<Guid, long> AllocateLineDiscounts(Dictionary<Guid, long> gross, long totalGross, long discount)
    {
        Dictionary<Guid, long> discounts = new Dictionary<Guid, long>();
        List<(Guid ProductId, BigInteger Remainder)> fractions = new List<(Guid ProductId, BigInteger Remainder)>();
        long assigned = 0;
        foreach ((Guid productId, long amount) in gross)
        {
            long share = 0;
            BigInteger remainder = 0;
            if (totalGross > 0)
            {
                BigInteger numerator = (BigInteger)amount * discount;
                share = (long)(numerator / totalGross);
                remainder = numerator % totalGross;
            }
            discounts.Add(productId, share);
            assigned = checked(assigned + share);
            fractions.Add((productId, remainder));
        }
        long left = checked(discount - assigned);
        List<(Guid ProductId, BigInteger Remainder)> ordered = fractions
            .OrderByDescending(item => item.Remainder).ThenBy(item => item.ProductId).ToList();
        for (int index = 0; index < left; index++)
        {
            discounts[ordered[index].ProductId] = checked(discounts[ordered[index].ProductId] + 1);
        }
        return gross.ToDictionary(item => item.Key, item => checked(item.Value - discounts[item.Key]));
    }

    private static void Ensure([DoesNotReturnIf(false)] bool condition)
    {
        if (!condition)
        {
            throw new DomainException(DomainExceptionCode.ReturnPricingUnavailable, DomainExceptionMessage.ReturnPricingUnavailable);
        }
    }
}
