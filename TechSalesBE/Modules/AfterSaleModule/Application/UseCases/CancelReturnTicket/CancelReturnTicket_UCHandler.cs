using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;
namespace AfterSaleModule.Application.UseCases.CancelReturnTicket;
internal sealed class CancelReturnTicket_UCHandler : IRequestHandler<CancelReturnTicket_UCInput, CancelReturnTicket_UCOutput>
{
    private readonly IReturnTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;
    public CancelReturnTicket_UCHandler(IReturnTicketRepository tickets, IAfterSaleTicketTransaction transaction, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
    }
    public async Task<CancelReturnTicket_UCOutput> Handle(CancelReturnTicket_UCInput input, CancellationToken cancellationToken)
    {
        return await _transaction.ExecuteAsync(input.TicketId, async () =>
        {
            ReturnTicket? ticket = await _tickets.GetByIdAsync(input.TicketId, null, cancellationToken);
            if (ticket == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.ReturnTicketNotFound);
            }
            DateTimeOffset now = _clock.GetUtcNow();
            DateTimeOffset timestamp = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
            bool changed = ticket.Status != ReturnTicketStatus.CANCELLED;
            try
            {
                ticket.Cancel(input.CancellationReason, input.ActorId, input.AllItemsReturned, timestamp);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.ReturnCancellationConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }
            await _tickets.SaveClosureAsync(ticket, cancellationToken);
            return new CancelReturnTicket_UCOutput(ticket.Id, ticket.Status.ToString(), ticket.CancellationReason, ticket.CancelledBy,
                ticket.CancelledAt, ticket.Items.Select(item => new CancelledReturnItem(item.Id, item.ReturnedToCustomerAt)).ToList(), changed);
        }, cancellationToken);
    }
}
