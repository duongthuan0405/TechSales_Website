using FluentValidation;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Application.UseCases.Reviews.CreateReview;

internal sealed class CreateReview_UCInput_Validator : AbstractValidator<CreateReview_UCInput>
{
    public CreateReview_UCInput_Validator()
    {
        RuleFor(input => input.UserId).Must(ReviewRules.IsValidId).WithMessage(CreateReviewMessages.InvalidUserId);
        RuleFor(input => input.ProductId).Must(ReviewRules.IsValidId).WithMessage(CreateReviewMessages.InvalidProductId);
        RuleFor(input => input.Rating).Must(ReviewRules.IsValidRating).WithMessage(CreateReviewMessages.InvalidRating);
        RuleFor(input => input.Comment).Must(ReviewRules.IsValidComment).WithMessage(CreateReviewMessages.InvalidComment);
    }
}
