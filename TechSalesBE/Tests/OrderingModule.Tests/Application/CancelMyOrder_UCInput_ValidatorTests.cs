using OrderingModule.Application.UseCases.CancelMyOrder;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class CancelMyOrder_UCInput_ValidatorTests
{
    [Fact]
    public void Validate_accepts_non_empty_order_id()
    {
        CancelMyOrder_UCInput_Validator validator = new CancelMyOrder_UCInput_Validator();

        Assert.True(validator.Validate(new CancelMyOrder_UCInput(Guid.NewGuid(), Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_rejects_empty_order_id()
    {
        CancelMyOrder_UCInput_Validator validator = new CancelMyOrder_UCInput_Validator();

        FluentValidation.Results.ValidationResult result = validator.Validate(
            new CancelMyOrder_UCInput(Guid.NewGuid(), Guid.Empty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CancelMyOrder_UCInput.OrderId));
    }
}
