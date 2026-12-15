using OrderingModule.Application.UseCases.CancelOrderForManagement;
using Xunit;

namespace OrderingModule.Tests.Application;

public sealed class CancelOrderForManagement_UCInput_ValidatorTests
{
    [Fact]
    public void Validate_accepts_non_empty_order_id()
    {
        CancelOrderForManagement_UCInput_Validator validator = new CancelOrderForManagement_UCInput_Validator();

        Assert.True(validator.Validate(new CancelOrderForManagement_UCInput(Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_rejects_empty_order_id()
    {
        CancelOrderForManagement_UCInput_Validator validator = new CancelOrderForManagement_UCInput_Validator();

        FluentValidation.Results.ValidationResult result = validator.Validate(new CancelOrderForManagement_UCInput(Guid.Empty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CancelOrderForManagement_UCInput.OrderId));
    }
}
