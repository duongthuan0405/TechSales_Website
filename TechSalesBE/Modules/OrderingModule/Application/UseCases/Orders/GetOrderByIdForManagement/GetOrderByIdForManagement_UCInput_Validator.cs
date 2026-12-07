using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetOrderByIdForManagement;

internal sealed class GetOrderByIdForManagement_UCInput_Validator : AbstractValidator<GetOrderByIdForManagement_UCInput>
{
    public GetOrderByIdForManagement_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).Must(OrderReadRules.IsValidId).WithMessage(BusinessExceptionMessage.InvalidOrderId);
    }
}
