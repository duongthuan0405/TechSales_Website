using FluentValidation;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Application.Exceptions;
namespace AfterSaleModule.Application.UseCases.CancelReturnTicket;
internal sealed class CancelReturnTicket_UCInput_Validator : AbstractValidator<CancelReturnTicket_UCInput>
{
    public CancelReturnTicket_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.TicketId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidReturnId);
        RuleFor(input => input.CancellationReason).Must(ReturnTicketRules.ValidReason).WithMessage(DomainExceptionMessage.InvalidReturnReason);
        RuleFor(input => input.AllItemsReturned).Equal(true).WithMessage(DomainExceptionMessage.ReturnHandoverRequired);
    }
}
