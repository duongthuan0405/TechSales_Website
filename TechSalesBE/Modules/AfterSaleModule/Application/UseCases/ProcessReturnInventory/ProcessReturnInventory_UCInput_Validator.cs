using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Application.Exceptions;
using FluentValidation;
namespace AfterSaleModule.Application.UseCases.ProcessReturnInventory;
internal sealed class ProcessReturnInventory_UCInput_Validator : AbstractValidator<ProcessReturnInventory_UCInput>
{
    public ProcessReturnInventory_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.TicketId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidReturnId);
    }
}
