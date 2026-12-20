using FluentValidation;

namespace OrderingModule.Application.UseCases.CancelMyOrder;

internal sealed class CancelMyOrder_UCInput_Validator : AbstractValidator<CancelMyOrder_UCInput>
{
    public CancelMyOrder_UCInput_Validator()
    {
        RuleFor(input => input.CustomerId).NotEmpty();
        RuleFor(input => input.OrderId).NotEmpty();
    }
}
