using FluentValidation;
using OrderingModule.Application.Exceptions;
using OrderingModule.Domain.Rules;
using OrderingModule.Domain.Exceptions;

namespace OrderingModule.Application.UseCases.ShipOrder;

internal sealed class ShipOrder_UCInput_Validator : AbstractValidator<ShipOrder_UCInput>
{
    public ShipOrder_UCInput_Validator()
    {
        RuleFor(input => input.OrderId).NotEmpty().WithMessage(BusinessExceptionMessage.InvalidOrderId);
        RuleFor(input => input.ShippingNote)
            .Must(note => note == null || note.Trim().Length <= OrderRules.ShippingNoteMaxLength)
            .WithMessage(DomainExceptionMessage.InvalidShippingNote);
    }
}
