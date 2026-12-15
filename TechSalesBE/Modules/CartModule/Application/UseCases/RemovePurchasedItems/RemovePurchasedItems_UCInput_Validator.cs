using FluentValidation;

namespace CartModule.Application.UseCases.RemovePurchasedItems;

internal sealed class RemovePurchasedItems_UCInput_Validator : AbstractValidator<RemovePurchasedItems_UCInput>
{
    public RemovePurchasedItems_UCInput_Validator()
    {
        RuleFor(input => input.CustomerId).NotEmpty().WithMessage(CartModule.Application.Exceptions.PurchasedItemsMessage.Invalid);
        RuleFor(input => input.Items).NotNull().WithMessage(CartModule.Application.Exceptions.PurchasedItemsMessage.Invalid);
        RuleForEach(input => input.Items).Must(item => item != null && item.ProductId != Guid.Empty && item.Quantity > 0)
            .WithMessage(CartModule.Application.Exceptions.PurchasedItemsMessage.Invalid);
    }
}
