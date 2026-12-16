using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.DeliverRepairItems;

internal sealed class DeliverRepairItems_UCInput_Validator
    : AbstractValidator<DeliverRepairItems_UCInput>
{
    public DeliverRepairItems_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.RepairTicketId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.RepairTicketItemIds)
            .Must(RepairTicketDeliveryRules.ValidItemIds)
            .WithMessage(BusinessExceptionMessage.InvalidRepairDelivery);
    }
}
