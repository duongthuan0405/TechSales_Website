using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.CreateRepairTicket;

internal sealed class CreateRepairTicket_UCHandler : IRequestHandler<CreateRepairTicket_UCInput, CreateRepairTicket_UCOutput>
{
    private readonly IAfterSaleIntakeTransaction _transaction;
    private readonly AfterSaleSerialLookup _lookup;
    private readonly IRepairTicketRepository _tickets;
    private readonly TimeProvider _clock;

    public CreateRepairTicket_UCHandler(IAfterSaleIntakeTransaction transaction, AfterSaleSerialLookup lookup,
        IRepairTicketRepository tickets, TimeProvider clock)
    {
        _transaction = transaction;
        _lookup = lookup;
        _tickets = tickets;
        _clock = clock;
    }

    public async Task<CreateRepairTicket_UCOutput> Handle(CreateRepairTicket_UCInput input, CancellationToken cancellationToken)
    {
        List<AfterSaleSerialKey> requestedKeys = input.Items == null
            ? new List<AfterSaleSerialKey>()
            : input.Items.Select(item => item == null ? null! : new AfterSaleSerialKey(item.ProductId, item.SerialNumber!)).ToList();
        List<AfterSaleSerialKey> keys = ReturnIntakeRules.NormalizeKeys(requestedKeys);
        Dictionary<(Guid ProductId, string SerialNumber), CreateRepairTicketItemInput> details = input.Items!
            .Select(item => item!)
            .ToDictionary(item => (item.ProductId, item.SerialNumber!.Trim()));

        return await _transaction.ExecuteAsync(keys, async () =>
        {
            List<RepairIntakeItemData> resolvedItems = new List<RepairIntakeItemData>();
            foreach (AfterSaleSerialKey key in keys)
            {
                List<AfterSaleSerialAssessment> assessments = await _lookup.GetAsync(key.SerialNumber, key.ProductId, cancellationToken);
                AfterSaleSerialAssessment? assessment = assessments.SingleOrDefault(item => item.ProductId == key.ProductId);
                RepairIntakeItemData resolved = RepairTicketRules.ResolveUnit(assessment,
                    details[(key.ProductId, key.SerialNumber)].ProblemDescription!,
                    details[(key.ProductId, key.SerialNumber)].ReceivedCondition!);
                resolvedItems.Add(resolved);
            }

            RepairTicket ticket = RepairTicket.Create(input.ActorId, input.ContactName, input.ContactPhone,
                input.ContactNote, input.Note, resolvedItems, _clock.GetUtcNow());
            await _tickets.AddAsync(ticket, cancellationToken);
            List<CreatedRepairTicketItem> outputItems = ticket.Items.Select(item => new CreatedRepairTicketItem(
                item.Id, item.OrderId, item.ProductId, item.SerialNumber, item.Status.ToString(),
                item.ProblemDescription, item.ReceivedCondition)).ToList();
            return new CreateRepairTicket_UCOutput(ticket.Id, ticket.CustomerId, ticket.CreatedBy,
                ticket.ContactName, ticket.ContactPhone, ticket.ContactNote, ticket.Note,
                ticket.Status.ToString(), ticket.CreatedAt, outputItems);
        }, cancellationToken);
    }
}
