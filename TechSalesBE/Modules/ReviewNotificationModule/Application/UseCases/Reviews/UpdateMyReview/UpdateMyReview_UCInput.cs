using MediatR;

namespace ReviewNotificationModule.Application.UseCases.Reviews.UpdateMyReview;

internal sealed record UpdateMyReview_UCInput(Guid UserId, Guid ReviewId, int Rating, string? Comment)
    : IRequest<UpdateMyReview_UCOutput>;
