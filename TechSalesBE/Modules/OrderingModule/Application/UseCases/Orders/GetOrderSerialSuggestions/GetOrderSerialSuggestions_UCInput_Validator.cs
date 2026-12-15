using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetOrderSerialSuggestions;

internal sealed class GetOrderSerialSuggestions_UCInput_Validator : AbstractValidator<GetOrderSerialSuggestions_UCInput>
{
    public GetOrderSerialSuggestions_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).Must(OrderReadRules.IsValidId).WithMessage(BusinessExceptionMessage.InvalidOrderId);
    }
}
