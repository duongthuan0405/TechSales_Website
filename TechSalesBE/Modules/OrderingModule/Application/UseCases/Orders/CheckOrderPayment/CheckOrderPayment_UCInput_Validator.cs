using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.CheckOrderPayment;

internal sealed class CheckOrderPayment_UCInput_Validator : AbstractValidator<CheckOrderPayment_UCInput>
{
    public CheckOrderPayment_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).Must(OrderReadRules.IsValidId).WithMessage(BusinessExceptionMessage.InvalidOrderId);
        RuleFor(input => input.CustomerId).Must(OrderReadRules.IsValidId).WithMessage(BusinessExceptionMessage.InvalidCustomerId);
    }
}
