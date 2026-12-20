using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.GetRepairBilling;

internal sealed class GetRepairBilling_UCInput_Validator : AbstractValidator<GetRepairBilling_UCInput>
{
    public GetRepairBilling_UCInput_Validator()
    {
        RuleFor(input => input.RepairTicketId)
            .Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
    }
}
