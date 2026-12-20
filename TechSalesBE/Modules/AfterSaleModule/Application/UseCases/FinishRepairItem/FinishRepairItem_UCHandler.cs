using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.FinishRepairItem;

internal sealed class FinishRepairItem_UCHandler : IRequestHandler<FinishRepairItem_UCInput, FinishRepairItem_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;

    public FinishRepairItem_UCHandler(IRepairTicketRepository tickets,
        IAfterSaleTicketTransaction transaction, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
    }

    public async Task<FinishRepairItem_UCOutput> Handle(FinishRepairItem_UCInput input,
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
            RepairTicketItem finishedItem;
            try
            {
                finishedItem = ticket.FinishRepairItem(input.RepairTicketItemId,
                    input.SolutionDescription, timestamp, input.ActorId);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.RepairFinishConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.InvalidRepairFinish)
            {
                throw new BusinessException(BusinessExceptionCode.BAD_REQUEST, error.Message);
            }

            if (!ReferenceEquals(existingItem, finishedItem))
            {
                await _tickets.SaveFinishAsync(ticket, finishedItem.Id, cancellationToken);
            }

            DateTimeOffset repairFinishedAt = finishedItem.RepairFinishedAt
                ?? throw new InvalidOperationException("Finished repair item is missing its completion timestamp.");
            string solutionDescription = finishedItem.SolutionDescription
                ?? throw new InvalidOperationException("Finished repair item is missing its work description.");

            return new FinishRepairItem_UCOutput(ticket.Id, finishedItem.Id, solutionDescription,
                finishedItem.Status.ToString(), ticket.Status.ToString(), repairFinishedAt,
                finishedItem.UpdatedAt, !ReferenceEquals(existingItem, finishedItem));
        }, cancellationToken);
    }
}
