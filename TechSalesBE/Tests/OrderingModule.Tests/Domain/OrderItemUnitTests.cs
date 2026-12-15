using CommonModule.Domain.Exceptions;
using OrderingModule.Domain.Entities;
using OrderingModule.Domain.Enums;
using OrderingModule.Domain.Exceptions;
using Xunit;

namespace OrderingModule.Tests.Domain;

public sealed class OrderItemUnitTests
{
    [Fact]
    public void Create_sets_identity_serial_and_status()
    {
        Guid orderId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();

        OrderItemUnit unit = OrderItemUnit.Create(orderId, productId, "SN-001", OrderItemStatus.SOLD);

        Assert.Equal(orderId, unit.OrderId);
        Assert.Equal(productId, unit.ProductId);
        Assert.Equal("SN-001", unit.SerialNumber);
        Assert.Equal(OrderItemStatus.SOLD, unit.Status);
    }

    [Fact]
    public void Constructor_sets_identity_serial_and_status()
    {
        Guid orderId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();

        OrderItemUnit unit = new OrderItemUnit(orderId, productId, "SN-002", OrderItemStatus.RETURNED);

        Assert.Equal(orderId, unit.OrderId);
        Assert.Equal(productId, unit.ProductId);
        Assert.Equal("SN-002", unit.SerialNumber);
        Assert.Equal(OrderItemStatus.RETURNED, unit.Status);
    }

    [Fact]
    public void Create_accepts_null_status()
    {
        OrderItemUnit unit = OrderItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), "SN-003", null);

        Assert.Null(unit.Status);
    }

    [Fact]
    public void Constructor_accepts_null_status()
    {
        OrderItemUnit unit = new OrderItemUnit(Guid.NewGuid(), Guid.NewGuid(), "SN-004", null);

        Assert.Null(unit.Status);
    }

    [Fact]
    public void Create_rejects_empty_order_id()
    {
        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnit.Create(Guid.Empty, Guid.NewGuid(), "SN-005", null));

        AssertInvalidUnit(exception);
    }

    [Fact]
    public void Constructor_rejects_empty_product_id()
    {
        DomainException exception = Assert.Throws<DomainException>(() =>
            new OrderItemUnit(Guid.NewGuid(), Guid.Empty, "SN-006", null));

        AssertInvalidUnit(exception);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void Create_rejects_missing_or_whitespace_serial_number(string? serialNumber)
    {
        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), serialNumber, null));

        AssertInvalidUnit(exception);
    }

    [Fact]
    public void Create_accepts_serial_number_with_100_characters()
    {
        string serialNumber = new string('S', 100);

        OrderItemUnit unit = OrderItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), serialNumber, null);

        Assert.Equal(serialNumber, unit.SerialNumber);
    }

    [Fact]
    public void Create_rejects_serial_number_longer_than_100_characters()
    {
        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), new string('S', 101), null));

        AssertInvalidUnit(exception);
    }

    [Fact]
    public void Create_rejects_undefined_status()
    {
        OrderItemStatus invalidStatus = (OrderItemStatus)int.MaxValue;

        DomainException exception = Assert.Throws<DomainException>(() =>
            OrderItemUnit.Create(Guid.NewGuid(), Guid.NewGuid(), "SN-007", invalidStatus));

        Assert.Equal(DomainExceptionCode.INVALID_ORDER_ITEM_UNIT_STATUS, exception.Code);
        Assert.Equal(DomainExceptionMessage.InvalidOrderItemUnitStatus, exception.Message);
    }

    private static void AssertInvalidUnit(DomainException exception)
    {
        Assert.Equal(DomainExceptionCode.INVALID_ORDER_ITEM_UNIT, exception.Code);
        Assert.Equal(DomainExceptionMessage.InvalidOrderItemUnit, exception.Message);
    }
}
