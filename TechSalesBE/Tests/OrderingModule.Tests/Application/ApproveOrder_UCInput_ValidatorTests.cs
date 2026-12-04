using OrderingModule.Application.UseCases.ApproveOrder;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class ApproveOrder_UCInput_ValidatorTests
{
    [Fact]
    public void Validate_accepts_non_empty_order_id()
    {
        ApproveOrder_UCInput_Validator validator = new ApproveOrder_UCInput_Validator();

        FluentValidation.Results.ValidationResult result = validator.Validate(
            new ApproveOrder_UCInput(Guid.NewGuid()));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_rejects_empty_order_id()
    {
        ApproveOrder_UCInput_Validator validator = new ApproveOrder_UCInput_Validator();

        FluentValidation.Results.ValidationResult result = validator.Validate(
            new ApproveOrder_UCInput(Guid.Empty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ApproveOrder_UCInput.OrderId));
    }
}
