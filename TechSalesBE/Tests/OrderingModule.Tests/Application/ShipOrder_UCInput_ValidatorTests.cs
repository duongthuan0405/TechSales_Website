using OrderingModule.Application.UseCases.ShipOrder;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class ShipOrder_UCInput_ValidatorTests
{
    [Fact]
    public void Validate_accepts_non_empty_order_id()
    {
        ShipOrder_UCInput_Validator validator = new ShipOrder_UCInput_Validator();

        Assert.True(validator.Validate(new ShipOrder_UCInput(Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_rejects_empty_order_id()
    {
        ShipOrder_UCInput_Validator validator = new ShipOrder_UCInput_Validator();

        FluentValidation.Results.ValidationResult result = validator.Validate(new ShipOrder_UCInput(Guid.Empty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ShipOrder_UCInput.OrderId));
    }
}
