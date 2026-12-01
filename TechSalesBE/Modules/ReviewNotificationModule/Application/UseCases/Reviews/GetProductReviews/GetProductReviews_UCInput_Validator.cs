using FluentValidation;
using ReviewNotificationModule.Application.Constants;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Application.UseCases.Reviews.GetProductReviews;

internal sealed class GetProductReviews_UCInput_Validator : AbstractValidator<GetProductReviews_UCInput>
{
    public GetProductReviews_UCInput_Validator()
    {
        RuleFor(input => input.ProductId).Must(ReviewRules.IsValidId)
            .WithMessage(GetProductReviewsMessages.InvalidProductId);
        RuleFor(input => input.PageNumber).InclusiveBetween(1, ReviewPagination.MaximumPageNumber)
            .WithMessage(GetProductReviewsMessages.InvalidPagination);
        RuleFor(input => input.PageSize).InclusiveBetween(1, ReviewPagination.MaximumPageSize)
            .WithMessage(GetProductReviewsMessages.InvalidPagination);
    }
}
