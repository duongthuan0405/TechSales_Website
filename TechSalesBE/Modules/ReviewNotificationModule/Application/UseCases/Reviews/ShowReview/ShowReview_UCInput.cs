using MediatR;

namespace ReviewNotificationModule.Application.UseCases.Reviews.ShowReview;

internal sealed record ShowReview_UCInput(Guid ReviewId) : IRequest<ShowReview_UCOutput>;
