using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using ReviewNotificationModule.Application.Ports;
using ReviewNotificationModule.Application.UseCases.Reviews.CreateReviewResponse;

namespace ReviewNotificationModule.Application.Behaviors;

internal sealed class ReviewNotificationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IServiceProvider _services;
    private readonly ILogger<ReviewNotificationBehavior<TRequest, TResponse>> _logger;

    public ReviewNotificationBehavior(ILogger<ReviewNotificationBehavior<TRequest, TResponse>> logger,
        IServiceProvider services)
    {
        _logger = logger;
        _services = services;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        TResponse response = await next(cancellationToken);
        if (request is CreateReviewResponse_UCInput input && response is CreateReviewResponse_UCOutput output)
        {
            try
            {
                IReviewNotifications? notifications = _services.GetService<IReviewNotifications>();
                if (notifications != null)
                {
                    await notifications.PublishAsync("REVIEW_RESPONSE_CREATED", output.ReviewId,
                        input.UserId, cancellationToken);
                }
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(error, "Review notification failed for {ReviewId}", output.ReviewId);
            }
        }

        return response;
    }
}
