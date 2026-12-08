using FluentValidation;
using OrderingModule.Application.Exceptions;

namespace OrderingModule.Application.UseCases.ShipOrder;

internal sealed class ShipOrder_UCInput_Validator : AbstractValidator<ShipOrder_UCInput>
{
    public ShipOrder_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).NotEmpty().WithMessage(BusinessExceptionMessage.InvalidOrderId);
    }
}
