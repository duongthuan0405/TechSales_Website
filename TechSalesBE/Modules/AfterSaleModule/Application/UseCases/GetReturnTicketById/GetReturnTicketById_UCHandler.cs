using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Rules;
using CommonModule.BusinessExceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.GetReturnTicketById;

internal sealed class GetReturnTicketById_UCHandler : IRequestHandler<GetReturnTicketById_UCInput, GetReturnTicketById_UCOutput>
{
    private readonly IReturnTicketRepository _tickets;

    public GetReturnTicketById_UCHandler(IReturnTicketRepository tickets)
    {
        _tickets = tickets;
    }

    public async Task<GetReturnTicketById_UCOutput> Handle(GetReturnTicketById_UCInput input, CancellationToken cancellationToken)
    {
        Guid? customerId = ReturnTicketReadRules.ResolveCustomerFilter(input.ActorId, input.IsManagement, null);
        ReturnTicket? ticket = await _tickets.GetByIdAsync(input.TicketId, customerId, cancellationToken);
        if (ticket == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.ReturnTicketNotFound);
        }
        List<ReturnTicketDetailItem> items = ticket.Items.Select(item => new ReturnTicketDetailItem(item.Id,
            item.ProductId, item.SerialNumber, item.Decision.ToString(), item.CheckingDescription,
            item.RefundAmount, item.StockDisposition?.ToString(), item.InventoryProcessedAt,
            item.ReturnedToCustomerAt, item.InventoryProcessedBy, item.ReturnedToCustomerBy)).ToList();
        return new GetReturnTicketById_UCOutput(ticket.Id, ticket.OrderId, ticket.CustomerId,
            ticket.ContactName, ticket.ContactPhone, ticket.ContactNote, ticket.CreatedBy, ticket.ReasonDescription,
            ticket.Status.ToString(), ticket.CreatedAt, ticket.UpdatedAt, ticket.ReviewedBy, ticket.ReviewedAt,
            ticket.CompletedAt, ticket.ApprovedRefundAmount, ticket.ReadyForRefund, items,
            ticket.CancellationReason, ticket.CancelledBy, ticket.CancelledAt, ticket.CompletedBy);
    }
}
