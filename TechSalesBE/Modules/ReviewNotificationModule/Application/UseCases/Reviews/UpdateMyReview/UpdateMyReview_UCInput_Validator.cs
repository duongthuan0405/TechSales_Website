using FluentValidation;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Domain.Exceptions;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Application.UseCases.Reviews.UpdateMyReview;

internal sealed class UpdateMyReview_UCInput_Validator : AbstractValidator<UpdateMyReview_UCInput>
{
    public UpdateMyReview_UCInput_Validator()
    {
        RuleFor(input => input.UserId).Must(ReviewRules.IsValidId)
            .WithMessage(DomainExceptionMessage.InvalidId("user"));
        RuleFor(input => input.ReviewId).Must(ReviewRules.IsValidId)
            .WithMessage(UpdateMyReviewMessages.InvalidReviewId);
        RuleFor(input => input.Rating).Must(ReviewRules.IsValidRating).WithMessage(DomainExceptionMessage.InvalidRating);
        RuleFor(input => input.Comment).Must(ReviewRules.IsValidComment).WithMessage(DomainExceptionMessage.InvalidComment);
    }
}
