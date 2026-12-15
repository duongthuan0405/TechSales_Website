using FluentValidation;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Domain.Exceptions;
using ReviewNotificationModule.Domain.Rules;

namespace ReviewNotificationModule.Application.UseCases.Reviews.CreateReviewResponse;

internal sealed class CreateReviewResponse_UCInput_Validator : AbstractValidator<CreateReviewResponse_UCInput>
{
    public CreateReviewResponse_UCInput_Validator()
    {
        RuleFor(input => input.ReviewId).Must(ReviewRules.IsValidId).WithMessage(ReviewStatusMessages.InvalidReviewId);
        RuleFor(input => input.UserId).Must(ReviewRules.IsValidId).WithMessage(DomainExceptionMessage.InvalidId("user"));
        RuleFor(input => input.Content).Must(ReviewRules.IsValidResponseContent)
            .WithMessage(DomainExceptionMessage.InvalidResponseContent);
    }
}
