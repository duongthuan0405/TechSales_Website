using FluentValidation;
using ReviewNotificationModule.Application.Constants;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Domain.Exceptions;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Application.UseCases.Reviews.GetReviewsForManagement;

internal sealed class GetReviewsForManagement_UCInput_Validator : AbstractValidator<GetReviewsForManagement_UCInput>
{
    public GetReviewsForManagement_UCInput_Validator()
    {
        RuleFor(input => input.ProductId).Must(productId => !productId.HasValue || ReviewRules.IsValidId(productId.Value))
            .WithMessage(ReviewListMessages.InvalidProductId);
        RuleFor(input => input.Status).Must(ReviewRules.IsManagementStatusFilter)
            .WithMessage(GetReviewsForManagementMessages.InvalidStatus);
        RuleFor(input => input.Rating).Must(rating => !rating.HasValue || ReviewRules.IsValidRating(rating.Value))
            .WithMessage(DomainExceptionMessage.InvalidRating);
        RuleFor(input => input.PageNumber).InclusiveBetween(1, ReviewPagination.MaximumPageNumber)
            .WithMessage(ReviewListMessages.InvalidPagination);
        RuleFor(input => input.PageSize).InclusiveBetween(1, ReviewPagination.MaximumPageSize)
            .WithMessage(ReviewListMessages.InvalidPagination);
    }
}
