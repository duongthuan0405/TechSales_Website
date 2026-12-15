using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.CreateReturnTicket;

internal sealed class CreateReturnTicket_UCInput_Validator : AbstractValidator<CreateReturnTicket_UCInput>
{
    public CreateReturnTicket_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.ContactName).Must(ReturnTicketRules.ValidContactName).WithMessage(BusinessExceptionMessage.InvalidReturnContact);
        RuleFor(input => input.ContactPhone).Must(ReturnTicketRules.ValidContactPhone).WithMessage(BusinessExceptionMessage.InvalidReturnContact);
        RuleFor(input => input.ContactNote).Must(ReturnTicketRules.ValidContactNote).WithMessage(BusinessExceptionMessage.InvalidReturnContactNote);
        RuleFor(input => input.ReasonDescription).Must(ReturnTicketRules.ValidReason).WithMessage(BusinessExceptionMessage.InvalidReturnReason);
        RuleFor(input => input.Items).Must(ReturnIntakeRules.ValidKeys).WithMessage(BusinessExceptionMessage.InvalidReturnItems);
    }
}
