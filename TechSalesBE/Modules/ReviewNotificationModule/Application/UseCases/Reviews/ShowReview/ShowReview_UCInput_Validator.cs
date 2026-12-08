using FluentValidation;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Application.UseCases.Reviews.ShowReview;

internal sealed class ShowReview_UCInput_Validator : AbstractValidator<ShowReview_UCInput>
{
    public ShowReview_UCInput_Validator()
    {
        RuleFor(input => input.ReviewId).Must(ReviewRules.IsValidId).WithMessage(ReviewStatusMessages.InvalidReviewId);
    }
}
