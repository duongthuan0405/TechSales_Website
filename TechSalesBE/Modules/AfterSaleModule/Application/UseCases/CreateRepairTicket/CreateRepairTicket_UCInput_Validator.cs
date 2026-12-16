using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.CreateRepairTicket;

internal sealed class CreateRepairTicket_UCInput_Validator : AbstractValidator<CreateRepairTicket_UCInput>
{
    public CreateRepairTicket_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.ContactName).Must(RepairTicketRules.ValidContactName)
            .WithMessage(BusinessExceptionMessage.InvalidRepairContact);
        RuleFor(input => input.ContactPhone).Must(RepairTicketRules.ValidContactPhone)
            .WithMessage(BusinessExceptionMessage.InvalidRepairContact);
        RuleFor(input => input.ContactNote).Must(RepairTicketRules.ValidOptionalText)
            .WithMessage(BusinessExceptionMessage.InvalidRepairOptionalText);
        RuleFor(input => input.Note).Must(RepairTicketRules.ValidOptionalText)
            .WithMessage(BusinessExceptionMessage.InvalidRepairOptionalText);
        RuleFor(input => input.Items).Must(ValidItems)
            .WithMessage(BusinessExceptionMessage.InvalidRepairItems);
    }

    private static bool ValidItems(List<CreateRepairTicketItemInput?>? items)
    {
        if (items == null || items.Count == 0 || items.Any(item => item == null
            || !RepairTicketRules.ValidItemText(item.ProblemDescription)
            || !RepairTicketRules.ValidItemText(item.ReceivedCondition)))
        {
            return false;
        }
        List<AfterSaleSerialKey> keys = items.Select(item => new AfterSaleSerialKey(item!.ProductId, item.SerialNumber!)).ToList();
        return ReturnIntakeRules.ValidKeys(keys);
    }
}
