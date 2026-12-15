using MediatR;

namespace ReviewNotificationModule.Application.UseCases.Reviews.DeleteReview;

internal sealed record DeleteReview_UCInput(Guid ReviewId) : IRequest<DeleteReview_UCOutput>;
