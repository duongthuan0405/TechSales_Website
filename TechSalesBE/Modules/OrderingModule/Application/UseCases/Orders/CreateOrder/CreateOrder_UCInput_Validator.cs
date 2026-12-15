using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;

namespace OrderingModule.Application.UseCases.Orders.CreateOrder;

internal sealed class CreateOrder_UCInput_Validator : AbstractValidator<CreateOrder_UCInput>
{
    public CreateOrder_UCInput_Validator()
    {
        RuleFor(input => input.CustomerId).Must(CheckoutRules.IsValidId)
            .WithMessage(BusinessExceptionMessage.CheckoutInvalidCustomerId);
        RuleFor(input => input.AddressId).Must(CheckoutRules.IsValidId)
            .WithMessage(BusinessExceptionMessage.CheckoutInvalidAddressId);
        RuleFor(input => input.TransactionMethodId).Must(CheckoutRules.IsValidId)
            .WithMessage(BusinessExceptionMessage.CheckoutInvalidTransactionMethodId);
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
