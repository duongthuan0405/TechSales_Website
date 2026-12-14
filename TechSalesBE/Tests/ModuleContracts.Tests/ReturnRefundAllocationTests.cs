using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class ReturnRefundAllocationTests
{
    private static readonly Guid FirstProduct = Guid.Parse("00000001-0000-0000-0000-000000000000");
    private static readonly Guid SecondProduct = Guid.Parse("00000002-0000-0000-0000-000000000000");

    [Fact]
    public void Original_two_units_receive_900000_each_excluding_shipping()
    {
        ReturnOrderPricing order = Order(new ReturnOrderLinePricing(FirstProduct, 1000000, 2, new List<string> { "B", "A" }));
        order = order with { ShippingFee = 30000, DiscountAmount = 200000, ProductDiscountAmount = 200000, TotalAmount = 1830000 };
        List<ReturnUnitAmount> result = Allocate(order);
        Assert.Equal(new[] { "A", "B" }, result.Select(unit => unit.SerialNumber));
        Assert.All(result, unit => Assert.Equal(900000, unit.Amount));
    }

    [Fact]
    public void Discounts_follow_gross_weights_and_largest_fraction_before_serial_division()
    {
        ReturnOrderPricing order = Order(new ReturnOrderLinePricing(FirstProduct, 100, 2, new List<string> { "Z", "A" }),
            new(SecondProduct, 100, 1, new List<string> { "X" }));
        order = order with { DiscountAmount = 2, ProductDiscountAmount = 2, TotalAmount = 298 };
        List<ReturnUnitAmount> units = Allocate(order);
        Assert.Equal(100, units.Single(unit => unit.SerialNumber == "A").Amount);
        Assert.Equal(99, units.Single(unit => unit.SerialNumber == "Z").Amount);
        Assert.Equal(99, units.Single(unit => unit.SerialNumber == "X").Amount);
        Assert.Equal(298, units.Sum(unit => unit.Amount));
    }

    [Fact]
    public void Equal_fractions_break_by_product_id_and_serial_allocation_is_order_independent()
    {
        ReturnOrderPricing order = Order(new ReturnOrderLinePricing(SecondProduct, 5, 2, new List<string> { "Z", "A" }),
            new(FirstProduct, 10, 1, new List<string> { "X" }));
        order = order with { DiscountAmount = 1, ProductDiscountAmount = 1, TotalAmount = 19 };
        List<ReturnUnitAmount> expected = Allocate(order);
        Assert.Equal(9, expected.Single(unit => unit.ProductId == FirstProduct).Amount);
        Assert.Equal(expected, Allocate(order with { Lines = order.Lines.AsEnumerable().Reverse()
            .Select(line => line with { DeliveredSerials = line.DeliveredSerials.AsEnumerable().Reverse().ToList() }).ToList() }));
    }

    [Fact]
    public void Net_line_snapshots_are_used_once_and_shipping_discounts_are_excluded()
    {
        ReturnOrderPricing order = Order(new ReturnOrderLinePricing(FirstProduct, 100, 2, new List<string> { "B", "A" }, 171));
        order = order with { ShippingFee = 30, DiscountAmount = 39, TotalAmount = 191 };
        List<ReturnUnitAmount> units = Allocate(order);
        Assert.Equal(86, units[0].Amount);
        Assert.Equal(85, units[1].Amount);
    }

    [Fact]
    public void Shipping_only_discount_and_legacy_zero_discount_do_not_reduce_product_prices()
    {
        ReturnOrderPricing order = Order(new ReturnOrderLinePricing(FirstProduct, 100, 1, new List<string> { "A" }));
        Assert.Equal(100, Assert.Single(Allocate(order)).Amount);
        Assert.Equal(100, Assert.Single(Allocate(order with
        {
            ShippingFee = 20, DiscountAmount = 20, ProductDiscountAmount = 0, TotalAmount = 100
        })).Amount);
    }

    [Fact]
    public void Missing_discount_attribution_must_not_be_guessed_from_total_discount()
    {
        ReturnOrderPricing order = Order(new ReturnOrderLinePricing(FirstProduct, 100, 1, new List<string> { "A" }));
        AssertMissing(order with { ShippingFee = 20, DiscountAmount = 10, TotalAmount = 110 });
    }

    [Theory]
    [InlineData("missing-unit")]
    [InlineData("duplicate-unit")]
    [InlineData("empty-unit")]
    [InlineData("wrong-owner")]
    [InlineData("wrong-order")]
    [InlineData("not-delivered")]
    [InlineData("wrong-gross")]
    [InlineData("wrong-total")]
    [InlineData("negative-price")]
    [InlineData("discount-over-gross")]
    [InlineData("inconsistent-net")]
    [InlineData("partial-net")]
    public void Incomplete_or_inconsistent_purchase_data_fails_without_guessing(string scenario)
    {
        ReturnOrderPricing order = Order(new ReturnOrderLinePricing(FirstProduct, 100, 2, new List<string> { "A", "B" }));
        ReturnOrderLinePricing line = order.Lines[0];
        switch (scenario)
        {
            case "missing-unit": order = order with { Lines = new() { line with { DeliveredSerials = new() { "A" } } } }; break;
            case "duplicate-unit": order = order with { Lines = new() { line with { DeliveredSerials = new() { "A", " A " } } } }; break;
            case "empty-unit": order = order with { Lines = new() { line with { DeliveredSerials = new() { "A", " " } } } }; break;
            case "wrong-owner": order = order with { CustomerId = Guid.NewGuid() }; break;
            case "wrong-order": order = order with { OrderId = Guid.NewGuid() }; break;
            case "not-delivered": order = order with { OrderStatus = "CANCELLED" }; break;
            case "wrong-gross": order = order with { TotalProductAmount = 201 }; break;
            case "wrong-total": order = order with { TotalAmount = 201 }; break;
            case "negative-price": order = order with { Lines = new() { line with { UnitPrice = -1 } } }; break;
            case "discount-over-gross": order = order with { ShippingFee = 100, DiscountAmount = 250, ProductDiscountAmount = 250, TotalAmount = 50 }; break;
            case "inconsistent-net": order = order with { Lines = new() { line with { NetProductAmount = 199 } }, ProductDiscountAmount = 0 }; break;
            case "partial-net": order = order with { Lines = new() { line with { NetProductAmount = 200 }, new(SecondProduct, 1, 1, new() { "X" }) }, TotalProductAmount = 201, TotalAmount = 201 }; break;
        }
        DomainException error = Assert.Throws<DomainException>(() => ReturnRefundAllocationRules.Allocate(order, OriginalOrder, OriginalCustomer));
        Assert.Equal(DomainExceptionCode.ReturnPricingUnavailable, error.Code);
    }

    [Fact]
    public void Checked_line_overflow_is_reported_but_valid_large_discount_multiplication_does_not_overflow()
    {
        ReturnOrderPricing order = Order(new ReturnOrderLinePricing(FirstProduct, long.MaxValue, 1, new List<string> { "A" }));
        Assert.Equal(1, Assert.Single(Allocate(order with
        {
            DiscountAmount = long.MaxValue - 1, ProductDiscountAmount = long.MaxValue - 1, TotalAmount = 1
        })).Amount);
        DomainException error = Assert.Throws<DomainException>(() => Allocate(order with
        {
            Lines = new() { order.Lines[0] with { Quantity = 2, DeliveredSerials = new() { "A", "B" } } }
        }));
        Assert.Equal(DomainExceptionCode.ReturnAmountOverflow, error.Code);
    }

    [Fact]
    public void Free_products_allocate_zero_without_dividing_by_zero()
    {
        Assert.Equal(0, Assert.Single(Allocate(Order(new ReturnOrderLinePricing(FirstProduct, 0, 1, new List<string> { "FREE" })))).Amount);
    }

    private static readonly Guid OriginalOrder = Guid.NewGuid();
    private static readonly Guid OriginalCustomer = Guid.NewGuid();

    private static ReturnOrderPricing Order(params ReturnOrderLinePricing[] lines)
    {
        long gross = lines.Sum(line => line.UnitPrice * line.Quantity);
        return new ReturnOrderPricing(OriginalOrder, OriginalCustomer, "DELIVERED", gross, 0, 0, gross, null, lines.ToList());
    }

    private static List<ReturnUnitAmount> Allocate(ReturnOrderPricing order)
    {
        return ReturnRefundAllocationRules.Allocate(order, OriginalOrder, OriginalCustomer);
    }

    private static void AssertMissing(ReturnOrderPricing order)
    {
        Assert.Equal(DomainExceptionCode.ReturnPricingUnavailable, Assert.Throws<DomainException>(() => Allocate(order)).Code);
    }
}
