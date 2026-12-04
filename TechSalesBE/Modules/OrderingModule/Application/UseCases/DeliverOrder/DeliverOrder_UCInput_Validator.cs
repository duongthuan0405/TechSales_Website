using FluentValidation;

namespace OrderingModule.Application.UseCases.DeliverOrder;

internal sealed class DeliverOrder_UCInput_Validator : AbstractValidator<DeliverOrder_UCInput>
{
    public DeliverOrder_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).NotEmpty();
    }
}
