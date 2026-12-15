using MediatR;

namespace ReviewNotificationModule.Application.UseCases.Reviews.HideReview;

internal sealed record HideReview_UCInput(Guid ReviewId) : IRequest<HideReview_UCOutput>;
