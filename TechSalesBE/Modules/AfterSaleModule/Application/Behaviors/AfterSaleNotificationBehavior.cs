using AfterSaleModule.Application.Ports;
using AfterSaleModule.Application.UseCases.ApproveRepairQuote;
using AfterSaleModule.Application.UseCases.CancelRepairItem;
using AfterSaleModule.Application.UseCases.CancelReturnTicket;
using AfterSaleModule.Application.UseCases.CompleteReturnTicket;
using AfterSaleModule.Application.UseCases.CreateRepairTicket;
using AfterSaleModule.Application.UseCases.CreateReturnTicket;
using AfterSaleModule.Application.UseCases.DeliverRepairItems;
using AfterSaleModule.Application.UseCases.FinishRepairItem;
using AfterSaleModule.Application.UseCases.ReviewRepairItem;
using AfterSaleModule.Application.UseCases.ReviewReturnTicket;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace AfterSaleModule.Application.Behaviors;

internal sealed class AfterSaleNotificationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IServiceProvider _services;
    private readonly ILogger<AfterSaleNotificationBehavior<TRequest, TResponse>> _logger;

    public AfterSaleNotificationBehavior(ILogger<AfterSaleNotificationBehavior<TRequest, TResponse>> logger,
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
            (CreateReturnTicket_UCInput, CreateReturnTicket_UCOutput output) => ("RETURN_CREATED", output.Id, output.CreatedBy),
            (CreateRepairTicket_UCInput, CreateRepairTicket_UCOutput output) => ("REPAIR_CREATED", output.Id, output.CreatedBy),
            (ReviewReturnTicket_UCInput, ReviewReturnTicket_UCOutput output) when output.Changed => ("RETURN_REVIEWED", output.Id, output.ReviewedBy),
            (CompleteReturnTicket_UCInput input, CompleteReturnTicket_UCOutput output) when output.Changed => ("RETURN_COMPLETED", output.Id, input.ActorId),
            (CancelReturnTicket_UCInput input, CancelReturnTicket_UCOutput output) when output.Changed => ("RETURN_CANCELLED", output.Id, input.ActorId),
            (ReviewRepairItem_UCInput input, ReviewRepairItem_UCOutput output) when output.Changed => ("REPAIR_ITEM_REVIEWED", output.RepairTicketId, input.ActorId),
            (ApproveRepairQuote_UCInput input, ApproveRepairQuote_UCOutput output) when output.Changed => ("REPAIR_QUOTE_APPROVED", output.RepairTicketId, input.ActorId),
            (FinishRepairItem_UCInput input, FinishRepairItem_UCOutput output) when output.Changed => ("REPAIR_ITEM_FINISHED", output.RepairTicketId, input.ActorId),
            (DeliverRepairItems_UCInput input, DeliverRepairItems_UCOutput output) when output.Changed => ("REPAIR_ITEMS_DELIVERED", output.RepairTicketId, input.ActorId),
            (CancelRepairItem_UCInput input, CancelRepairItem_UCOutput output) when output.Changed => ("REPAIR_ITEM_CANCELLED", output.RepairTicketId, input.ActorId),
            _ => null
        };
        if (notification.HasValue)
        {
            try
            {
                IAfterSaleNotifications? notifications = _services.GetService<IAfterSaleNotifications>();
                if (notifications != null)
                {
                    await notifications.PublishAsync(notification.Value.Action, notification.Value.Id,
                        notification.Value.Actor, cancellationToken);
                }
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(error, "After-sale notification failed for {TicketId}", notification.Value.Id);
            }
        }

        return response;
    }
}
