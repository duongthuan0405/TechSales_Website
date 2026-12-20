using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.StartRepairItem;

internal sealed class StartRepairItem_UCHandler : IRequestHandler<StartRepairItem_UCInput, StartRepairItem_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;

    public StartRepairItem_UCHandler(IRepairTicketRepository tickets,
        IAfterSaleTicketTransaction transaction, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
    }

    public async Task<StartRepairItem_UCOutput> Handle(StartRepairItem_UCInput input,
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
            RepairTicketItem startedItem;
            try
            {
                startedItem = ticket.StartRepairItem(input.RepairTicketItemId, timestamp, input.ActorId);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.RepairQuoteNotReady
                || error.Code == DomainExceptionCode.RepairStartConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }

            if (!ReferenceEquals(existingItem, startedItem))
            {
                await _tickets.SaveItemProgressAsync(ticket, startedItem.Id, cancellationToken);
            }

            return new StartRepairItem_UCOutput(ticket.Id, startedItem.Id,
                startedItem.Status.ToString(), ticket.Status.ToString(), startedItem.UpdatedAt,
                !ReferenceEquals(existingItem, startedItem));
        }, cancellationToken);
    }
}
