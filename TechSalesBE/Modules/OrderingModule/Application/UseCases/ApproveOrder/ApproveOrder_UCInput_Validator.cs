using FluentValidation;

namespace OrderingModule.Application.UseCases.ApproveOrder;

internal sealed class ApproveOrder_UCInput_Validator : AbstractValidator<ApproveOrder_UCInput>
{
    public ApproveOrder_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).NotEmpty();
    }
}
