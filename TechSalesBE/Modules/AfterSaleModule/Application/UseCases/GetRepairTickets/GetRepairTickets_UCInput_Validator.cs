using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.GetRepairTickets;

internal sealed class GetRepairTickets_UCInput_Validator : AbstractValidator<GetRepairTickets_UCInput>
{
    public GetRepairTickets_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketReadRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input).Must(input => RepairTicketReadRules.ValidPagination(input.PageNumber, input.PageSize))
            .WithMessage(BusinessExceptionMessage.InvalidRepairTicketPage);
        RuleFor(input => input.Status).Must(RepairTicketReadRules.ValidTicketStatus)
            .WithMessage(BusinessExceptionMessage.InvalidRepairTicketFilter);
        RuleFor(input => input.ItemStatus).Must(RepairTicketReadRules.ValidItemStatus)
            .WithMessage(BusinessExceptionMessage.InvalidRepairTicketFilter);
        RuleFor(input => input.CustomerId).Must(RepairTicketReadRules.ValidOptionalId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.ContactPhone).Must(value => RepairTicketReadRules.ValidOptionalText(value, 30))
            .WithMessage(BusinessExceptionMessage.InvalidRepairTicketFilter);
        RuleFor(input => input.SerialNumber).Must(value => RepairTicketReadRules.ValidOptionalText(value, 100))
            .WithMessage(BusinessExceptionMessage.InvalidRepairTicketFilter);
        RuleFor(input => input).Must(input => RepairTicketReadRules.ValidDateRange(input.From, input.To))
            .WithMessage(BusinessExceptionMessage.InvalidRepairTicketFilter);
    }
}
