using MediatR;

namespace ReviewNotificationModule.Application.UseCases.Reviews.CreateReview;

internal sealed record CreateReview_UCInput(Guid UserId, Guid ProductId, int Rating, string? Comment)
    : IRequest<CreateReview_UCOutput>;
