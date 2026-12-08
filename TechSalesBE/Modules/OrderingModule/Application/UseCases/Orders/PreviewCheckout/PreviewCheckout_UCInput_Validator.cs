using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.PreviewCheckout;

internal sealed class PreviewCheckout_UCInput_Validator : AbstractValidator<PreviewCheckout_UCInput>
{
    public PreviewCheckout_UCInput_Validator()
    {
        RuleFor(input => input.CustomerId).Must(CheckoutRules.IsValidId)
            .WithMessage(BusinessExceptionMessage.CheckoutInvalidCustomerId);
        RuleFor(input => input.AddressId).Must(CheckoutRules.IsValidId)
            .WithMessage(BusinessExceptionMessage.CheckoutInvalidAddressId);
        RuleFor(input => input.Items).Must(CheckoutRules.HasItems)
            .WithMessage(BusinessExceptionMessage.CheckoutItemsRequired);
        RuleForEach(input => input.Items).ChildRules(item =>
        {
            item.RuleFor(line => line.ProductId).Must(CheckoutRules.IsValidId)
                .WithMessage(BusinessExceptionMessage.CheckoutInvalidProductId);
            item.RuleFor(line => line.Quantity).Must(CheckoutRules.IsPositiveQuantity)
                .WithMessage(BusinessExceptionMessage.CheckoutInvalidQuantity);
        });
    }
}
