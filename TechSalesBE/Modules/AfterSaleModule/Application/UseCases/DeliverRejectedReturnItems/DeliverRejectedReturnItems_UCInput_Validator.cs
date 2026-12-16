using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.Exceptions;
using FluentValidation;
namespace AfterSaleModule.Application.UseCases.DeliverRejectedReturnItems;
internal sealed class DeliverRejectedReturnItems_UCInput_Validator : AbstractValidator<DeliverRejectedReturnItems_UCInput>
{
    public DeliverRejectedReturnItems_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.TicketId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidReturnId);
        RuleFor(input => input.ItemIds).Must(ReturnTicketLifecycleRules.ValidHandoverIds).WithMessage(DomainExceptionMessage.InvalidReturnSelection);
    }
}
