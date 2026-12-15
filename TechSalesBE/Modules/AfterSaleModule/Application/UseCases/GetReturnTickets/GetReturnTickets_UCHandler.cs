using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using MediatR;

namespace AfterSaleModule.Application.UseCases.GetReturnTickets;

internal sealed class GetReturnTickets_UCHandler : IRequestHandler<GetReturnTickets_UCInput, GetReturnTickets_UCOutput>
{
    private readonly IReturnTicketRepository _tickets;

    public GetReturnTickets_UCHandler(IReturnTicketRepository tickets)
    {
        _tickets = tickets;
    }

    public async Task<GetReturnTickets_UCOutput> Handle(GetReturnTickets_UCInput input, CancellationToken cancellationToken)
    {
        Guid? customerId = ReturnTicketReadRules.ResolveCustomerFilter(input.ActorId, input.IsManagement, input.CustomerId);
        ReturnTicketFilter filter = new ReturnTicketFilter(customerId, ReturnTicketReadRules.ParseStatus(input.Status),
            input.OrderId, ReturnTicketRules.NormalizeOptionalText(input.ContactPhone), input.From?.ToUniversalTime(),
            input.To?.ToUniversalTime(), input.PageNumber, input.PageSize);
        (List<ReturnTicket> tickets, int totalCount) = await _tickets.GetPageAsync(filter, cancellationToken);
        List<ReturnTicketListItem> items = tickets.Select(ticket => new ReturnTicketListItem(ticket.Id,
            ticket.OrderId, ticket.CustomerId, ticket.ContactName, ticket.ContactPhone, ticket.Status.ToString(),
            ticket.CreatedAt, ticket.UpdatedAt, ticket.Items.Count, ticket.ApprovedRefundAmount)).ToList();
        return new GetReturnTickets_UCOutput(items, totalCount, input.PageNumber, input.PageSize);
    }
}
