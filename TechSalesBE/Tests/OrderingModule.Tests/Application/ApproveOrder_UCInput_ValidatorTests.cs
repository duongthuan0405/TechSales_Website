using OrderingModule.Application.Ports;
using OrderingModule.Application.UseCases.ApproveOrder;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class ApproveOrder_UCInput_ValidatorTests
{
    [Fact]
    public void Validate_rejects_missing_or_empty_serial_list()
    {
        var validator = new ApproveOrder_UCInput_Validator();
        Assert.False(validator.Validate(new ApproveOrder_UCInput(Guid.NewGuid(), null!)).IsValid);
        Assert.False(validator.Validate(new ApproveOrder_UCInput(Guid.NewGuid(), new List<OrderingProductSerial>())).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_rejects_blank_manual_serial(string serial)
    {
        var input = new ApproveOrder_UCInput(Guid.NewGuid(), new List<OrderingProductSerial> { new OrderingProductSerial(Guid.NewGuid(), serial) });
        Assert.False(new ApproveOrder_UCInput_Validator().Validate(input).IsValid);
    }

    [Fact]
    public void Validate_accepts_non_empty_order_id()
    {
        ApproveOrder_UCInput_Validator validator = new ApproveOrder_UCInput_Validator();

        FluentValidation.Results.ValidationResult result = validator.Validate(
            new ApproveOrder_UCInput(Guid.NewGuid(), new List<OrderingProductSerial> { new OrderingProductSerial(Guid.NewGuid(), "HAND-INPUT-001") }));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_rejects_empty_order_id()
    {
        ApproveOrder_UCInput_Validator validator = new ApproveOrder_UCInput_Validator();

        FluentValidation.Results.ValidationResult result = validator.Validate(
            new ApproveOrder_UCInput(Guid.Empty, new List<OrderingProductSerial> { new OrderingProductSerial(Guid.NewGuid(), "HAND-INPUT-001") }));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ApproveOrder_UCInput.OrderId));
    }
}
