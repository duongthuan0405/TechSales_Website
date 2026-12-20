using MediatR;

namespace ReviewNotificationModule.Application.UseCases.Reviews.GetReviewsForManagement;

internal sealed record GetReviewsForManagement_UCInput(Guid? ProductId, string? Status, int? Rating,
    int PageNumber, int PageSize) : IRequest<GetReviewsForManagement_UCOutput>;
