using FluentValidation;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Application.UseCases.Reviews.HideReview;

internal sealed class HideReview_UCInput_Validator : AbstractValidator<HideReview_UCInput>
{
    public HideReview_UCInput_Validator()
    {
        RuleFor(input => input.ReviewId).Must(ReviewRules.IsValidId).WithMessage(ReviewStatusMessages.InvalidReviewId);
    }
}
