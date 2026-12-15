using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.LookupAfterSaleSerial;

internal sealed class LookupAfterSaleSerial_UCInput_Validator : AbstractValidator<LookupAfterSaleSerial_UCInput>
{
    public LookupAfterSaleSerial_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.SerialNumber).Must(ReturnTicketRules.ValidSerial).WithMessage(BusinessExceptionMessage.InvalidSerial);
        RuleFor(input => input.ProductId).Must(AfterSaleSerialRules.ValidProductFilter).WithMessage(BusinessExceptionMessage.InvalidProductId);
    }
}
