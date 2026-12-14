using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.GetReturnPricing;

internal sealed class GetReturnPricing_UCInput_Validator : AbstractValidator<GetReturnPricing_UCInput>
{
    public GetReturnPricing_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).Must(OrderRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidOrderId);
    }
}
