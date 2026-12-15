using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.StartRepairItem;

internal sealed class StartRepairItem_UCInput_Validator : AbstractValidator<StartRepairItem_UCInput>
{
    public StartRepairItem_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.RepairTicketId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.RepairTicketItemId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
    }
}
