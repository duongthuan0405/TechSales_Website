using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.CancelRepairItem;

internal sealed class CancelRepairItem_UCInput_Validator
    : AbstractValidator<CancelRepairItem_UCInput>
{
    public CancelRepairItem_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.RepairTicketId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.RepairTicketItemId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.CancellationReason)
            .Must(RepairTicketCancellationRules.ValidCancellationReason)
            .WithMessage(BusinessExceptionMessage.InvalidRepairCancellation);
    }
}
