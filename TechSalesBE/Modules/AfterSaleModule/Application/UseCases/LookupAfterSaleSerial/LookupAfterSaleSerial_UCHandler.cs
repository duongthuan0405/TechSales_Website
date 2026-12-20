using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.ValueObjects;
using MediatR;

namespace AfterSaleModule.Application.UseCases.LookupAfterSaleSerial;

internal sealed class LookupAfterSaleSerial_UCHandler : IRequestHandler<LookupAfterSaleSerial_UCInput, LookupAfterSaleSerial_UCOutput>
{
    private readonly AfterSaleSerialLookup _lookup;

    public LookupAfterSaleSerial_UCHandler(AfterSaleSerialLookup lookup)
    {
        _lookup = lookup;
    }

    public async Task<LookupAfterSaleSerial_UCOutput> Handle(LookupAfterSaleSerial_UCInput input, CancellationToken cancellationToken)
    {
        List<AfterSaleSerialAssessment> assessments = await _lookup.GetAsync(input.SerialNumber, input.ProductId, cancellationToken);
        List<AfterSaleSerialItem> items = assessments.Select(item => new AfterSaleSerialItem(item.ProductId,
            item.SerialNumber, item.Sale?.OrderId, item.Sale?.CustomerId, item.Sale?.OrderStatus,
            item.CanReturn, item.CanRepair, item.BlockingCode, item.BlockingReason,
            item.HoldingTickets.Select(ticket => new AfterSaleHoldingTicket(ticket.TicketId, ticket.TicketType)).ToList(),
            item.Sale?.OrderedAt)).ToList();
        return new LookupAfterSaleSerial_UCOutput(items);
    }
}
