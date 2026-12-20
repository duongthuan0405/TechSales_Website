using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Ports;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Rules;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;
namespace AfterSaleModule.Application.UseCases.CompleteReturnTicket;
internal sealed class CompleteReturnTicket_UCHandler : IRequestHandler<CompleteReturnTicket_UCInput, CompleteReturnTicket_UCOutput>
{
    private readonly IReturnTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;
    private readonly IAfterSaleFinancialStatus _finances;
    public CompleteReturnTicket_UCHandler(IReturnTicketRepository tickets, IAfterSaleTicketTransaction transaction, TimeProvider clock,
        IAfterSaleFinancialStatus finances)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
        _finances = finances;
    }
    public async Task<CompleteReturnTicket_UCOutput> Handle(CompleteReturnTicket_UCInput input, CancellationToken cancellationToken)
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
            long refunded = 0;
            if (ticket.Status != ReturnTicketStatus.COMPLETED && ticket.ApprovedRefundAmount.HasValue
                && ticket.ApprovedRefundAmount.Value > 0)
            {
                refunded = await _finances.GetSuccessfulReturnRefundAmountAsync(ticket.Id, ticket.OrderId, cancellationToken);
            }
            bool wasCompleted = ticket.Status == ReturnTicketStatus.COMPLETED;
            ticket.TryComplete(timestamp, refunded, input.ActorId);
            await _tickets.SaveClosureAsync(ticket, cancellationToken);
            return new CompleteReturnTicket_UCOutput(ticket.Id, ticket.Status.ToString(), ticket.CompletedAt, ticket.ApprovedRefundAmount,
                ReturnCompletionRules.RemainingSteps(ticket, refunded), !wasCompleted && ticket.Status == ReturnTicketStatus.COMPLETED);
        }, cancellationToken);
    }
}
