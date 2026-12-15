using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Contracts;
using MediatR;
namespace AfterSaleModule.Application.UseCases.GetReturnRefundSummary;
internal sealed class GetReturnRefundSummary_UCHandler : IRequestHandler<GetReturnRefundSummary_UCInput, GetReturnRefundSummary_UCOutput>
{
    private readonly IReturnTicketRepository _tickets;
    public GetReturnRefundSummary_UCHandler(IReturnTicketRepository tickets)
    {
        _tickets = tickets;
    }
    public async Task<GetReturnRefundSummary_UCOutput> Handle(GetReturnRefundSummary_UCInput input, CancellationToken cancellationToken)
    {
        ReturnTicket? ticket = await _tickets.GetByIdAsync(input.TicketId, null, cancellationToken);
        if (ticket == null)
        {
            return new GetReturnRefundSummary_UCOutput(null);
        }
        ReturnRefundSummary summary = new ReturnRefundSummary(ticket.Id, ticket.OrderId, ticket.CustomerId,
            ticket.ContactName, ticket.ContactPhone, ticket.ContactNote, ticket.Status.ToString(),
            ticket.ApprovedRefundAmount, ticket.ReadyForRefund,
            ticket.Items.Select(item => new ReturnRefundItemSummary(item.Id, item.ProductId, item.SerialNumber, item.Decision.ToString(),
                item.RefundAmount, item.InventoryProcessedAt, item.ReturnedToCustomerAt)).ToList(),
            ReturnCompletionRules.RemainingSteps(ticket).Select(step => new ReturnRefundRemainingStep(step.Code, step.ItemId, step.Description)).ToList());
        return new GetReturnRefundSummary_UCOutput(summary);
    }
}
