using AfterSaleModule.Application.Ports;
using OrderingModule.Application.Ports;
using PaymentRefundModule.Application.Ports;
using ReviewNotificationModule.Application.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class OrderNotificationsAdapter : IOrderNotifications
{
    private readonly IServiceProvider _services;
    public OrderNotificationsAdapter(IServiceProvider services) => _services = services;
    public Task PublishAsync(string action, Guid orderId, Guid? actorId, CancellationToken cancellationToken) =>
        _services.GetRequiredService<NotificationEventRouter>().DispatchAsync(action, orderId, actorId, cancellationToken);
}

internal sealed class AfterSaleNotificationsAdapter : IAfterSaleNotifications
{
    private readonly IServiceProvider _services;
    public AfterSaleNotificationsAdapter(IServiceProvider services) => _services = services;
    public Task PublishAsync(string action, Guid ticketId, Guid? actorId, CancellationToken cancellationToken) =>
        _services.GetRequiredService<NotificationEventRouter>().DispatchAsync(action, ticketId, actorId, cancellationToken);
}

internal sealed class PaymentNotificationsAdapter : IPaymentNotifications
{
    private readonly IServiceProvider _services;
    public PaymentNotificationsAdapter(IServiceProvider services) => _services = services;
    public Task PublishAsync(string action, Guid referenceId, Guid? actorId, CancellationToken cancellationToken) =>
        _services.GetRequiredService<NotificationEventRouter>().DispatchAsync(action, referenceId, actorId, cancellationToken);
}

internal sealed class ReviewNotificationsAdapter : IReviewNotifications
{
    private readonly IServiceProvider _services;
    public ReviewNotificationsAdapter(IServiceProvider services) => _services = services;
    public Task PublishAsync(string action, Guid reviewId, Guid? actorId, CancellationToken cancellationToken) =>
        _services.GetRequiredService<NotificationEventRouter>().DispatchAsync(action, reviewId, actorId, cancellationToken);
}
