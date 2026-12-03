using CommonModule.Domain.Exceptions;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Exceptions;
using OrderingModule.Domain.Rules;
using Xunit;

namespace OrderingModule.Tests.Domain;

public sealed class OrderItemUnitRulesTests
{
    [Fact]
    public void EnsureProductMatches_accepts_matching_product_id()
    {
        Guid productId = Guid.NewGuid();
        OrderItemUnit unit = CreateUnit(productId, "SN-101");

        OrderItemUnitRules.EnsureProductMatches(productId, unit);
    }

    [Fact]
    public void EnsureProductMatches_rejects_different_product_id()
    {
        OrderItemUnit unit = CreateUnit(Guid.NewGuid(), "SN-102");

        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnitRules.EnsureProductMatches(Guid.NewGuid(), unit));

        Assert.Equal(DomainExceptionCode.ORDER_ITEM_UNIT_PRODUCT_MISMATCH, exception.Code);
        Assert.Equal(DomainExceptionMessage.OrderItemUnitProductMismatch, exception.Message);
    }

    [Fact]
    public void EnsureProductMatches_rejects_empty_expected_product_id()
    {
        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnitRules.EnsureProductMatches(Guid.Empty, CreateUnit(Guid.NewGuid(), "SN-103")));

        AssertInvalidUnit(exception);
    }

    [Fact]
    public void EnsureProductMatches_rejects_null_unit()
    {
        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnitRules.EnsureProductMatches(Guid.NewGuid(), null));

        AssertInvalidUnit(exception);
    }

    [Fact]
    public void EnsureAssignedCountMatches_accepts_equal_non_negative_counts()
    {
        OrderItemUnitRules.EnsureAssignedCountMatches(2, 2);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void EnsureAssignedCountMatches_rejects_unequal_or_negative_counts(int quantity, int assignedCount)
    {
        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnitRules.EnsureAssignedCountMatches(quantity, assignedCount));

        Assert.Equal(DomainExceptionCode.ORDER_ITEM_UNIT_COUNT_MISMATCH, exception.Code);
        Assert.Equal(DomainExceptionMessage.OrderItemUnitCountMismatch, exception.Message);
    }

    [Fact]
    public void EnsureNoDuplicateSerials_accepts_empty_list()
    {
        OrderItemUnitRules.EnsureNoDuplicateSerials(new List<OrderItemUnit>());
    }

    [Fact]
    public void EnsureNoDuplicateSerials_accepts_distinct_units()
    {
        List<OrderItemUnit> units = new List<OrderItemUnit>
        {
            CreateUnit(Guid.NewGuid(), "SN-104"),
            CreateUnit(Guid.NewGuid(), "SN-104"),
            CreateUnit(Guid.NewGuid(), "SN-105")
        };

        OrderItemUnitRules.EnsureNoDuplicateSerials(units);
    }

    [Fact]
    public void EnsureNoDuplicateSerials_rejects_duplicate_product_and_serial_pair()
    {
        Guid productId = Guid.NewGuid();
        List<OrderItemUnit> units = new List<OrderItemUnit>
        {
            CreateUnit(productId, "SN-106"),
            CreateUnit(productId, "SN-106")
        };

        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnitRules.EnsureNoDuplicateSerials(units));

        Assert.Equal(DomainExceptionCode.DUPLICATE_ORDER_ITEM_UNIT_SERIAL, exception.Code);
        Assert.Equal(DomainExceptionMessage.DuplicateOrderItemUnitSerial, exception.Message);
    }

    [Fact]
    public void EnsureNoDuplicateSerials_rejects_null_list()
    {
        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnitRules.EnsureNoDuplicateSerials(null));

        AssertInvalidUnit(exception);
    }

    [Fact]
    public void EnsureNoDuplicateSerials_rejects_null_element()
    {
        List<OrderItemUnit> units = new List<OrderItemUnit> { null! };

        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnitRules.EnsureNoDuplicateSerials(units));

        AssertInvalidUnit(exception);
    }

    private static OrderItemUnit CreateUnit(Guid productId, string serialNumber)
    {
        return OrderItemUnit.Create(Guid.NewGuid(), productId, serialNumber, null);
    }

    private static void AssertInvalidUnit(DomainException exception)
    {
        Assert.Equal(DomainExceptionCode.INVALID_ORDER_ITEM_UNIT, exception.Code);
        Assert.Equal(DomainExceptionMessage.InvalidOrderItemUnit, exception.Message);
    }
}
