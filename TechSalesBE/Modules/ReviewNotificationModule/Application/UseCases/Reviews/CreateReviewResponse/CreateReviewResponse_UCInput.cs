using MediatR;

namespace ReviewNotificationModule.Application.UseCases.Reviews.CreateReviewResponse;

internal sealed record CreateReviewResponse_UCInput(Guid ReviewId, Guid UserId, string? Content)
    : IRequest<CreateReviewResponse_UCOutput>;
