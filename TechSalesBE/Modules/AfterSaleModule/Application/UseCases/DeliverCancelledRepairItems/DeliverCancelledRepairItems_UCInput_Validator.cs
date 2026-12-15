using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.DeliverCancelledRepairItems;

internal sealed class DeliverCancelledRepairItems_UCInput_Validator
    : AbstractValidator<DeliverCancelledRepairItems_UCInput>
{
    public DeliverCancelledRepairItems_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.RepairTicketId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.RepairTicketItemIds)
            .Must(RepairTicketDeliveryRules.ValidItemIds)
            .WithMessage(BusinessExceptionMessage.InvalidCancelledRepairHandover);
    }
}
