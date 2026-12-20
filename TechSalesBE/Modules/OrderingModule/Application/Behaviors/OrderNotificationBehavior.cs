using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using OrderingModule.Application.Ports;
using OrderingModule.Application.UseCases.ApproveOrder;
using OrderingModule.Application.UseCases.CancelMyOrder;
using OrderingModule.Application.UseCases.CancelOrderForManagement;
using OrderingModule.Application.UseCases.DeliverOrder;
using OrderingModule.Application.UseCases.Orders.CreateOrder;
using OrderingModule.Application.UseCases.ShipOrder;

namespace OrderingModule.Application.Behaviors;

internal sealed class OrderNotificationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IServiceProvider _services;
    private readonly ILogger<OrderNotificationBehavior<TRequest, TResponse>> _logger;

    public OrderNotificationBehavior(ILogger<OrderNotificationBehavior<TRequest, TResponse>> logger,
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
            (CreateOrder_UCInput input, CreateOrder_UCOutput output) => ("ORDER_CREATED", output.OrderId, input.CustomerId),
            (ApproveOrder_UCInput, ApproveOrder_UCOutput output) when output.Changed => ("ORDER_APPROVED", output.OrderId, null),
            (ShipOrder_UCInput, ShipOrder_UCOutput output) when output.Changed => ("ORDER_SHIPPED", output.OrderId, null),
            (DeliverOrder_UCInput, DeliverOrder_UCOutput output) when output.Changed => ("ORDER_DELIVERED", output.OrderId, null),
            (CancelOrderForManagement_UCInput, CancelOrderForManagement_UCOutput output) when output.Changed => ("ORDER_CANCELLED", output.OrderId, null),
            (CancelMyOrder_UCInput input, CancelMyOrder_UCOutput output) when output.Changed => ("ORDER_CANCELLED", output.OrderId, input.CustomerId),
            _ => null
        };
        if (notification.HasValue)
        {
            try
            {
                IOrderNotifications? notifications = _services.GetService<IOrderNotifications>();
                if (notifications != null)
                {
                    await notifications.PublishAsync(notification.Value.Action, notification.Value.Id,
                        notification.Value.Actor, cancellationToken);
                }
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(error, "Order notification failed for {OrderId}", notification.Value.Id);
            }
        }

        return response;
    }
}
