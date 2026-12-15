using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Rules;
using FluentValidation;

namespace AfterSaleModule.Application.UseCases.ReviewReturnTicket;

internal sealed class ReviewReturnTicket_UCInput_Validator : AbstractValidator<ReviewReturnTicket_UCInput>
{
    public ReviewReturnTicket_UCInput_Validator()
    {
        RuleFor(input => input.ActorId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidActorId);
        RuleFor(input => input.TicketId).Must(ReturnTicketRules.ValidId).WithMessage(BusinessExceptionMessage.InvalidReturnId);
        RuleFor(input => input.Items).Must(ReturnReviewRules.ValidItems).WithMessage(DomainExceptionMessage.InvalidReturnReview);
    }
}
