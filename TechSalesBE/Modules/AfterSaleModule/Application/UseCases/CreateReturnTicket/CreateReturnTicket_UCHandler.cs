using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using MediatR;

namespace AfterSaleModule.Application.UseCases.CreateReturnTicket;

internal sealed class CreateReturnTicket_UCHandler : IRequestHandler<CreateReturnTicket_UCInput, CreateReturnTicket_UCOutput>
{
    private readonly IAfterSaleIntakeTransaction _transaction;
    private readonly AfterSaleSerialLookup _lookup;
    private readonly IReturnTicketRepository _tickets;
    private readonly TimeProvider _clock;

    public CreateReturnTicket_UCHandler(IAfterSaleIntakeTransaction transaction, AfterSaleSerialLookup lookup,
        IReturnTicketRepository tickets, TimeProvider clock)
    {
        _transaction = transaction;
        _lookup = lookup;
        _tickets = tickets;
        _clock = clock;
    }

    public async Task<CreateReturnTicket_UCOutput> Handle(CreateReturnTicket_UCInput input, CancellationToken cancellationToken)
    {
        List<AfterSaleSerialKey> keys = ReturnIntakeRules.NormalizeKeys(input.Items);
        return await _transaction.ExecuteAsync(keys, async () =>
        {
            List<ReturnIntakeUnit> units = new List<ReturnIntakeUnit>();
            foreach (AfterSaleSerialKey key in keys)
            {
                List<AfterSaleSerialAssessment> matches = await _lookup.GetAsync(key.SerialNumber, key.ProductId, cancellationToken);
                AfterSaleSerialAssessment? match = matches.SingleOrDefault(item => item.ProductId == key.ProductId);
                units.Add(ReturnIntakeRules.ResolveUnit(match));
            }
            ReturnIntakeUnit owner = units[0];
            ReturnTicket ticket = ReturnTicket.Create(owner.OrderId, owner.CustomerId, input.ActorId,
                input.ReasonDescription, input.ContactName, input.ContactPhone, input.ContactNote, units, _clock.GetUtcNow());
            await _tickets.AddAsync(ticket, cancellationToken);
            List<CreatedReturnTicketItem> items = ticket.Items.Select(item => new CreatedReturnTicketItem(
                item.Id, item.ProductId, item.SerialNumber, item.Decision.ToString(), item.RefundAmount, item.StockDisposition?.ToString())).ToList();
            return new CreateReturnTicket_UCOutput(ticket.Id, ticket.OrderId, ticket.CustomerId, ticket.CreatedBy,
                ticket.ReasonDescription, ticket.ContactName, ticket.ContactPhone, ticket.ContactNote,
                ticket.Status.ToString(), ticket.CreatedAt, items);
        }, cancellationToken);
    }
}
