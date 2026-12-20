using Microsoft.Extensions.Logging;
using PaymentRefundModule.Application.Ports;

namespace PaymentRefundModule.Application.Services;

internal static class PaymentNotificationDelivery
{
    public static async Task TryPublishAsync(IPaymentNotifications? notifications, string action,
        Guid referenceId, Guid? actorId, ILogger logger, CancellationToken cancellationToken)
    {
        if (notifications == null)
        {
            return;
        }

        try
        {
            await notifications.PublishAsync(action, referenceId, actorId, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(error, "Payment notification failed for {Action} {ReferenceId}", action, referenceId);
        }
    }
}
