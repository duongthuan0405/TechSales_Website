using FluentValidation;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Application.Exceptions;
namespace AfterSaleModule.Application.UseCases.CompleteReturnTicket;
internal sealed class CompleteReturnTicket_UCInput_Validator : AbstractValidator<CompleteReturnTicket_UCInput>
{
    public CompleteReturnTicket_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.TicketId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidReturnId);

    }
}
