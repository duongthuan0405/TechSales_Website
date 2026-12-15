using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using MediatR;

namespace AfterSaleModule.Application.UseCases.GetRepairTickets;

internal sealed class GetRepairTickets_UCHandler : IRequestHandler<GetRepairTickets_UCInput, GetRepairTickets_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;

    public GetRepairTickets_UCHandler(IRepairTicketRepository tickets)
    {
        _tickets = tickets;
    }

    public async Task<GetRepairTickets_UCOutput> Handle(GetRepairTickets_UCInput input,
        CancellationToken cancellationToken)
    {
        Guid? customerId = input.IsManagement ? input.CustomerId : input.ActorId;
        string? contactPhone = input.IsManagement ? input.ContactPhone?.Trim() : null;
        RepairTicketReadFilter filter = new RepairTicketReadFilter(customerId,
            RepairTicketReadRules.ParseTicketStatus(input.Status),
            RepairTicketReadRules.ParseItemStatus(input.ItemStatus), contactPhone,
            string.IsNullOrWhiteSpace(input.SerialNumber) ? null : input.SerialNumber.Trim(),
            input.From?.ToUniversalTime(), input.To?.ToUniversalTime(), input.PageNumber, input.PageSize);
        (List<RepairTicket> tickets, int totalCount) = await _tickets.GetPageAsync(filter, cancellationToken);

        List<RepairTicketListItem> items = tickets.Select(ticket => new RepairTicketListItem(
            ticket.Id, ticket.CustomerId, ticket.ContactName, ticket.ContactPhone, ticket.ContactNote,
            ticket.Note, ticket.Status.ToString(), ticket.CreatedAt, ticket.UpdatedAt, ticket.CompletedAt,
            ticket.Items.Count, ticket.Items.Select(item => new RepairTicketListDevice(item.Id, item.OrderId,
                item.ProductId, item.SerialNumber, item.Status.ToString(), item.TotalAmount)).ToList())).ToList();
        return new GetRepairTickets_UCOutput(items, totalCount, input.PageNumber, input.PageSize);
    }
}
