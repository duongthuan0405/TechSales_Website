using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Ports;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.DeliverRepairItems;

internal sealed class DeliverRepairItems_UCHandler
    : IRequestHandler<DeliverRepairItems_UCInput, DeliverRepairItems_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;
    private readonly IAfterSaleFinancialStatus _finances;

    public DeliverRepairItems_UCHandler(IRepairTicketRepository tickets,
        IAfterSaleTicketTransaction transaction, TimeProvider clock, IAfterSaleFinancialStatus finances)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
        _finances = finances;
    }

    public async Task<DeliverRepairItems_UCOutput> Handle(DeliverRepairItems_UCInput input,
        CancellationToken cancellationToken)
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

            List<RepairBillingItem> billingItems = ticket.Items.Select(item => new RepairBillingItem(
                item.Status,
                item.RepairType,
                item.CheckingResult,
                item.SolutionDescription,
                item.TotalAmount,
                item.CustomerApprovedAt,
                item.CustomerApprovalRecordedBy,
                item.RepairFinishedAt,
                item.Id)).ToList();
            RepairBillingAssessment assessment = RepairTicketBillingRules.Assess(billingItems);
            bool paid = false;
            if (assessment.AmountPayable.HasValue && assessment.AmountPayable.Value > 0)
            {
                paid = await _finances.IsRepairPaidAsync(ticket.Id, assessment.AmountPayable.Value, cancellationToken);
            }
            try
            {
                RepairTicketDeliveryRules.EnsurePaidOrFreeBilling(assessment, paid);
            }
            catch (DomainException error)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }

            Dictionary<Guid, (RepairTicketItemStatus Status, DateTimeOffset? DeliveredAt)> originalItemStates =
                ticket.Items.ToDictionary(item => item.Id,
                    item => (item.Status, item.DeliveredToCustomerAt));
            DateTimeOffset? originalCompletedAt = ticket.CompletedAt;
            DateTimeOffset now = _clock.GetUtcNow();
            DateTimeOffset timestamp = new DateTimeOffset(
                now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);

            List<RepairTicketItem> deliveredItems;
            try
            {
                deliveredItems = ticket.DeliverItems(itemIds, timestamp, input.ActorId);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.InvalidRepairDelivery)
            {
                throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, error.Message);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.RepairDeliveryConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }

            bool itemChanged = deliveredItems.Any(deliveredItem =>
                originalItemStates[deliveredItem.Id].Status != deliveredItem.Status
                || originalItemStates[deliveredItem.Id].DeliveredAt != deliveredItem.DeliveredToCustomerAt);
            bool completionChanged = originalCompletedAt != ticket.CompletedAt;
            if (itemChanged || completionChanged)
            {
                await _tickets.SaveDeliveryAsync(ticket, itemIds, cancellationToken);
            }

            List<DeliverRepairItemOutput> deliveredOutputs = deliveredItems.Select(item =>
                new DeliverRepairItemOutput(item.Id, item.Status.ToString(), item.DeliveredToCustomerAt)).ToList();
            List<DeliverRepairItemOutput> itemsStillAtShop = ticket.Items
                .Where(item => !item.DeliveredToCustomerAt.HasValue)
                .Select(item => new DeliverRepairItemOutput(item.Id, item.Status.ToString(),
                    item.DeliveredToCustomerAt))
                .ToList();

            return new DeliverRepairItems_UCOutput(ticket.Id, ticket.Status.ToString(),
                deliveredOutputs, itemsStillAtShop, ticket.CompletedAt, itemChanged || completionChanged);
        }, cancellationToken);
    }
}
