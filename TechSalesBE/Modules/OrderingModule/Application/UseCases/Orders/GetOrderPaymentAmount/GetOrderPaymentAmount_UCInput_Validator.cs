using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetOrderPaymentAmount;

internal sealed class GetOrderPaymentAmount_UCInput_Validator : AbstractValidator<GetOrderPaymentAmount_UCInput>
{
    public GetOrderPaymentAmount_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).Must(OrderReadRules.IsValidId).WithMessage(BusinessExceptionMessage.InvalidOrderId);
    }
}
