using MediatR;

namespace ReviewNotificationModule.Application.UseCases.Reviews.GetProductReviews;

internal sealed record GetProductReviews_UCInput(Guid ProductId, Guid? ViewerId, int PageNumber, int PageSize)
    : IRequest<GetProductReviews_UCOutput>;
