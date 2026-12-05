using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetMyOrderById;

internal sealed class GetMyOrderById_UCInput_Validator : AbstractValidator<GetMyOrderById_UCInput>
{
    public GetMyOrderById_UCInput_Validator()
    {
        RuleFor(input => input.CustomerId).Must(OrderReadRules.IsValidId).WithMessage(BusinessExceptionMessage.InvalidCustomerId);
        RuleFor(input => input.OrderId).Must(OrderReadRules.IsValidId).WithMessage(BusinessExceptionMessage.InvalidOrderId);
    }
}
