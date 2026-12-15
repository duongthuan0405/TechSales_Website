using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;
using ReviewNotificationModule.Application.Messages;
using ReviewNotificationModule.Application.Repositories;
using ReviewNotificationModule.Domain.Entities;
using ReviewNotificationModule.Domain.Exceptions;

namespace ReviewNotificationModule.Application.UseCases.Reviews.CreateReviewResponse;

internal sealed class CreateReviewResponse_UCHandler : IRequestHandler<CreateReviewResponse_UCInput, CreateReviewResponse_UCOutput>
{
    private readonly IReviewRepository _reviews;
    private readonly IReviewUnitOfWork _unitOfWork;

    public CreateReviewResponse_UCHandler(IReviewRepository reviews, IReviewUnitOfWork unitOfWork)
    {
        _reviews = reviews;
        _unitOfWork = unitOfWork;
    }

    public async Task<CreateReviewResponse_UCOutput> Handle(CreateReviewResponse_UCInput input, CancellationToken cancellationToken)
    {
        await using IReviewTransaction transaction = await _unitOfWork.BeginAsync(cancellationToken);
        Review? review = await _reviews.FindForResponseAsync(input.ReviewId, cancellationToken);
        if (review == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, ReviewStatusMessages.NotFound);
        }

        ReviewResponse response;
        try
        {
            response = review.CreateResponse(input.UserId, input.Content!, DateTimeOffset.UtcNow);
        }
        catch (DomainException exception) when (exception.Code == DomainExceptionCode.REVIEW_NOT_RESPONDABLE)
        {
            throw new BusinessException(BusinessExceptionCode.CONFLICT, exception.Message);
        }

        _reviews.AddResponse(response);
        await transaction.CommitAsync(cancellationToken);
        return new CreateReviewResponse_UCOutput(response.Id, response.ReviewId, response.UserId, response.Content,
            response.CreatedAt, response.UpdatedAt);
    }
}
