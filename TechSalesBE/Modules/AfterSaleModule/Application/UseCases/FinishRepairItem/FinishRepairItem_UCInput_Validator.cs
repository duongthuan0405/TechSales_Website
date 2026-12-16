using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.FinishRepairItem;

internal sealed class FinishRepairItem_UCInput_Validator : AbstractValidator<FinishRepairItem_UCInput>
{
    public FinishRepairItem_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.RepairTicketId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.RepairTicketItemId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.SolutionDescription).Must(RepairTicketRules.ValidFinishDescription)
            .WithMessage(BusinessExceptionMessage.InvalidRepairFinish);
    }
}
