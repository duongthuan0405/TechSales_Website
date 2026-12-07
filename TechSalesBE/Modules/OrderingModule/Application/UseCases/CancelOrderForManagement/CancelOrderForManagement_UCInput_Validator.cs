using FluentValidation;

namespace OrderingModule.Application.UseCases.CancelOrderForManagement;

internal sealed class CancelOrderForManagement_UCInput_Validator : AbstractValidator<CancelOrderForManagement_UCInput>
{
    public CancelOrderForManagement_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).NotEmpty();
    }
}
