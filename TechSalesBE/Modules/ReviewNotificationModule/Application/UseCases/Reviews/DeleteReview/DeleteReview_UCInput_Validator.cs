using FluentValidation;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Application.UseCases.Reviews.DeleteReview;

internal sealed class DeleteReview_UCInput_Validator : AbstractValidator<DeleteReview_UCInput>
{
    public DeleteReview_UCInput_Validator()
    {
        RuleFor(input => input.ReviewId).Must(ReviewRules.IsValidId).WithMessage(ReviewStatusMessages.InvalidReviewId);
    }
}
