using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.ReviewRepairItem;

internal sealed class ReviewRepairItem_UCInput_Validator : AbstractValidator<ReviewRepairItem_UCInput>
{
    public ReviewRepairItem_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.RepairTicketId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input.RepairTicketItemId).Must(RepairTicketRules.ValidId)
            .WithMessage(BusinessExceptionMessage.InvalidRepairId);
        RuleFor(input => input).Must(input => RepairTicketRules.ValidReviewInput(input.RepairType,
                input.CheckingResult, input.SolutionDescription, input.TotalAmount))
            .WithMessage(BusinessExceptionMessage.InvalidRepairReview);
    }
}
