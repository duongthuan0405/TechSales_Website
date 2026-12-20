using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.CancelRepairItem;

internal sealed class CancelRepairItem_UCHandler
    : IRequestHandler<CancelRepairItem_UCInput, CancelRepairItem_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;

    public CancelRepairItem_UCHandler(IRepairTicketRepository tickets,
        IAfterSaleTicketTransaction transaction, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
    }

    public async Task<CancelRepairItem_UCOutput> Handle(CancelRepairItem_UCInput input,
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

            RepairTicketItem? existingItem = ticket.Items.SingleOrDefault(
                item => item.Id == input.RepairTicketItemId);
            if (existingItem == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.RepairTicketItemNotFound);
            }

            DateTimeOffset now = _clock.GetUtcNow();
            DateTimeOffset timestamp = new DateTimeOffset(
                now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
            RepairTicketItem cancelledItem;
            try
            {
                cancelledItem = ticket.CancelRepairItem(input.RepairTicketItemId,
                    input.CancellationReason, input.ActorId, input.ReturnedToCustomer, timestamp);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.InvalidRepairCancellation)
            {
                throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, error.Message);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.RepairCancellationConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }

            if (!ReferenceEquals(existingItem, cancelledItem))
            {
                await _tickets.SaveCancellationAsync(ticket, cancelledItem.Id, cancellationToken);
            }

            string cancellationReason = cancelledItem.CancellationReason
                ?? throw new InvalidOperationException("Cancelled repair item has no cancellation reason.");
            Guid cancelledBy = cancelledItem.CancelledBy
                ?? throw new InvalidOperationException("Cancelled repair item has no cancelling actor.");
            DateTimeOffset cancelledAt = cancelledItem.CancelledAt
                ?? throw new InvalidOperationException("Cancelled repair item has no cancellation timestamp.");

            return new CancelRepairItem_UCOutput(ticket.Id, cancelledItem.Id,
                cancellationReason, cancelledBy, cancelledAt, cancelledItem.DeliveredToCustomerAt,
                cancelledItem.TotalAmount, cancelledItem.Status.ToString(), ticket.Status.ToString(),
                ticket.CompletedAt, !ReferenceEquals(existingItem, cancelledItem));
        }, cancellationToken);
    }
}
