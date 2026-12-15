using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.GetRepairTicketById;

internal sealed class GetRepairTicketById_UCInput_Validator : AbstractValidator<GetRepairTicketById_UCInput>
{
    public GetRepairTicketById_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketReadRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.RepairTicketId).Must(RepairTicketReadRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
    }
}
