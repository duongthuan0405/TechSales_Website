using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.CheckOrderReviewEligibility;

internal sealed class CheckOrderReviewEligibility_UCInput_Validator
    : AbstractValidator<CheckOrderReviewEligibility_UCInput>
{
    public CheckOrderReviewEligibility_UCInput_Validator()
    {
        RuleFor(input => input.CustomerId)
            .Must(OrderReviewRules.IsValidId)
            .WithMessage(BusinessExceptionMessage.InvalidCustomerId);

        RuleFor(input => input.ProductId)
            .Must(OrderReviewRules.IsValidId)
            .WithMessage(BusinessExceptionMessage.InvalidProductId);
    }
}
