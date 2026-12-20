using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Rules;
using CommonModule.BusinessExceptions;
using MediatR;
namespace AfterSaleModule.Application.UseCases.DeliverRejectedReturnItems;
internal sealed class DeliverRejectedReturnItems_UCHandler : IRequestHandler<DeliverRejectedReturnItems_UCInput, DeliverRejectedReturnItems_UCOutput>
{
    private readonly IReturnTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;
    public DeliverRejectedReturnItems_UCHandler(IReturnTicketRepository tickets, IAfterSaleTicketTransaction transaction, TimeProvider clock)
    {
        _tickets = tickets; _transaction = transaction; _clock = clock;
    }
    public async Task<DeliverRejectedReturnItems_UCOutput> Handle(DeliverRejectedReturnItems_UCInput input, CancellationToken cancellationToken)
    {
        return await _transaction.ExecuteAsync(input.TicketId, async () =>
        {
            ReturnTicket? ticket = await _tickets.GetByIdAsync(input.TicketId, null, cancellationToken);
            if (ticket == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.ReturnTicketNotFound);
            }
            DateTimeOffset now = _clock.GetUtcNow();
            bool changed = ticket.Items.Any(item => input.ItemIds.Contains(item.Id) && !item.ReturnedToCustomerAt.HasValue);
            ticket.DeliverRejectedItems(input.ItemIds, new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero), input.ActorId);
            await _tickets.SaveProgressAsync(ticket, cancellationToken);
            return new DeliverRejectedReturnItems_UCOutput(ticket.Id, ReturnTicketLifecycleRules.RejectedItems(ticket.Items)
                .Select(item => new ReturnHandoverItem(item.Id, item.ReturnedToCustomerAt)).ToList(), changed);
        }, cancellationToken);
    }
}
