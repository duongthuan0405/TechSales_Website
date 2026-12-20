using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.DeliverCancelledRepairItems;

internal sealed class DeliverCancelledRepairItems_UCHandler
    : IRequestHandler<DeliverCancelledRepairItems_UCInput, DeliverCancelledRepairItems_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;

    public DeliverCancelledRepairItems_UCHandler(IRepairTicketRepository tickets,
        IAfterSaleTicketTransaction transaction, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
    }

    public async Task<DeliverCancelledRepairItems_UCOutput> Handle(
        DeliverCancelledRepairItems_UCInput input, CancellationToken cancellationToken)
    {
        return await _transaction.ExecuteRepairAsync(input.RepairTicketId, async () =>
        {
            RepairTicket? ticket = await _tickets.GetByIdAsync(input.RepairTicketId, cancellationToken);
            if (ticket == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.RepairTicketNotFound);
            }

            List<Guid> itemIds = input.RepairTicketItemIds!;
            HashSet<Guid> ticketItemIds = ticket.Items.Select(item => item.Id).ToHashSet();
            bool containsForeignItem = itemIds.Any(itemId => !ticketItemIds.Contains(itemId));
            if (containsForeignItem)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.RepairTicketItemNotFound);
            }

            Dictionary<Guid, (RepairTicketItemStatus Status, DateTimeOffset? DeliveredAt)> originalStates =
                ticket.Items.ToDictionary(item => item.Id,
                    item => (item.Status, item.DeliveredToCustomerAt));
            DateTimeOffset? originalCompletedAt = ticket.CompletedAt;
            DateTimeOffset now = _clock.GetUtcNow();
            DateTimeOffset timestamp = new DateTimeOffset(
                now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);

            List<RepairTicketItem> deliveredItems;
            try
            {
                deliveredItems = ticket.DeliverCancelledItems(itemIds, timestamp, input.ActorId);
            }
            catch (DomainException error) when (
                error.Code == DomainExceptionCode.InvalidRepairDelivery
                || error.Code == DomainExceptionCode.InvalidCancelledRepairHandover)
            {
                throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, error.Message);
            }
            catch (DomainException error) when (
                error.Code == DomainExceptionCode.CancelledRepairHandoverConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }

            bool itemChanged = deliveredItems.Any(item =>
                originalStates[item.Id].Status != item.Status
                || originalStates[item.Id].DeliveredAt != item.DeliveredToCustomerAt);
            bool completionChanged = originalCompletedAt != ticket.CompletedAt;
            if (itemChanged || completionChanged)
            {
                await _tickets.SaveCancelledDeliveryAsync(ticket, itemIds, cancellationToken);
            }

            List<DeliverCancelledRepairItemOutput> deliveredOutputs = deliveredItems.Select(item =>
                new DeliverCancelledRepairItemOutput(item.Id, item.Status.ToString(),
                    item.DeliveredToCustomerAt)).ToList();
            List<DeliverCancelledRepairItemOutput> itemsStillAtShop = ticket.Items
                .Where(item => item.Status == RepairTicketItemStatus.CANCELLED
                    && !item.DeliveredToCustomerAt.HasValue)
                .Select(item => new DeliverCancelledRepairItemOutput(item.Id, item.Status.ToString(),
                    item.DeliveredToCustomerAt))
                .ToList();

            return new DeliverCancelledRepairItems_UCOutput(ticket.Id, ticket.Status.ToString(),
                deliveredOutputs, itemsStillAtShop, ticket.CompletedAt, itemChanged || completionChanged);
        }, cancellationToken);
    }
}
