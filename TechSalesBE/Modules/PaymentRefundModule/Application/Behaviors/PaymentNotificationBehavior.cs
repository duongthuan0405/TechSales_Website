using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.UseCases.ConfirmCashPayment;
using PaymentRefundModule.Application.UseCases.ConfirmManualRefund;

namespace PaymentRefundModule.Application.Behaviors;

internal sealed class PaymentNotificationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IServiceProvider _services;
    private readonly ILogger<PaymentNotificationBehavior<TRequest, TResponse>> _logger;

    public PaymentNotificationBehavior(ILogger<PaymentNotificationBehavior<TRequest, TResponse>> logger,
        IServiceProvider services)
    {
        _logger = logger;
        _services = services;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        TResponse response = await next(cancellationToken);
        (string Action, Guid Id, Guid? Actor)? notification = (request, response) switch
        {
            (ConfirmCashPayment_UCInput, ConfirmCashPayment_UCOutput output) when output.Changed => ("PAYMENT_CASH_CONFIRMED", output.Id, null),
            (ConfirmManualRefund_UCInput input, ConfirmManualRefund_UCOutput output) when output.Changed => ("REFUND_CONFIRMED", output.Refund.Id, input.ActorId),
            _ => null
        };
        if (notification.HasValue)
        {
            try
            {
                IPaymentNotifications? notifications = _services.GetService<IPaymentNotifications>();
                if (notifications != null)
                {
                    await notifications.PublishAsync(notification.Value.Action, notification.Value.Id,
                        notification.Value.Actor, cancellationToken);
                }
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(error, "Payment notification failed for {ReferenceId}", notification.Value.Id);
            }
        }

        return response;
    }
}
