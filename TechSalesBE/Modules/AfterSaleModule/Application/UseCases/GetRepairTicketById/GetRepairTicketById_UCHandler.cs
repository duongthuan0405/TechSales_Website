using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Domain.Entities;
using CommonModule.BusinessExceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.GetRepairTicketById;

internal sealed class GetRepairTicketById_UCHandler : IRequestHandler<GetRepairTicketById_UCInput, GetRepairTicketById_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;

    public GetRepairTicketById_UCHandler(IRepairTicketRepository tickets)
    {
        _tickets = tickets;
    }

    public async Task<GetRepairTicketById_UCOutput> Handle(GetRepairTicketById_UCInput input,
        CancellationToken cancellationToken)
    {
        Guid? customerId = input.IsManagement ? null : input.ActorId;
        RepairTicket? ticket = await _tickets.GetReadByIdAsync(input.RepairTicketId, customerId, cancellationToken);
        if (ticket == null)
        {
            throw new BusinessException(BusinessExceptionCode.NOT_FOUND,
                BusinessExceptionMessage.RepairTicketNotFound);
        }

        List<RepairTicketDetailItem> items = ticket.Items.Select(item => new RepairTicketDetailItem(
            item.Id, item.OrderId, item.ProductId, item.SerialNumber, item.Status.ToString(),
            item.ProblemDescription, item.ReceivedCondition, item.RepairType?.ToString(),
            item.CheckingResult, item.SolutionDescription, item.TotalAmount, item.CustomerApprovedAt,
            item.CustomerApprovalRecordedBy, item.RepairFinishedAt, item.DeliveredToCustomerAt,
            item.CancellationReason, item.CancelledBy, item.CancelledAt, item.UpdatedAt,
            item.ReviewedBy, item.StartedBy, item.FinishedBy, item.DeliveredBy,
            item.ReviewedAt, item.StartedAt)).ToList();
        return new GetRepairTicketById_UCOutput(ticket.Id, ticket.CustomerId, ticket.ContactName,
            ticket.ContactPhone, ticket.ContactNote, ticket.CreatedBy, ticket.Note,
            ticket.Status.ToString(), ticket.CreatedAt, ticket.UpdatedAt, ticket.CompletedAt, items);
    }
}
