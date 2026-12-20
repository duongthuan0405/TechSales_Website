using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Enums;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.ApproveRepairQuote;

internal sealed class ApproveRepairQuote_UCHandler : IRequestHandler<ApproveRepairQuote_UCInput, ApproveRepairQuote_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;

    public ApproveRepairQuote_UCHandler(IRepairTicketRepository tickets,
        IAfterSaleTicketTransaction transaction, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
    }

    public async Task<ApproveRepairQuote_UCOutput> Handle(ApproveRepairQuote_UCInput input,
        CancellationToken cancellationToken)
    {
        return await _transaction.ExecuteRepairAsync(input.RepairTicketId, async () =>
        {
            RepairTicket? ticket = await _tickets.GetByIdAsync(input.RepairTicketId, cancellationToken);
            if (ticket == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.RepairTicketNotFound);
            }

            RepairTicketItem? existingItem = ticket.Items.SingleOrDefault(
                item => item.Id == input.RepairTicketItemId);
            if (existingItem == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.RepairTicketItemNotFound);
            }

            DateTimeOffset now = _clock.GetUtcNow();
            DateTimeOffset timestamp = new DateTimeOffset(
                now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
            RepairTicketItem approvedItem;
            try
            {
                approvedItem = ticket.ApproveQuote(input.RepairTicketItemId, input.ActorId, timestamp);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.RepairQuoteNotReady
                || error.Code == DomainExceptionCode.RepairApprovalConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }

            if (!ReferenceEquals(existingItem, approvedItem))
            {
                await _tickets.SaveApprovalAsync(ticket, approvedItem.Id, cancellationToken);
            }

            DateTimeOffset approvedAt = approvedItem.CustomerApprovedAt
                ?? throw new InvalidOperationException("Approved repair quote is missing its approval timestamp.");
            Guid recordedBy = approvedItem.CustomerApprovalRecordedBy
                ?? throw new InvalidOperationException("Approved repair quote is missing its actor.");
            string repairType = approvedItem.RepairType?.ToString()
                ?? throw new InvalidOperationException("Approved repair quote is missing its repair type.");
            string checkingResult = approvedItem.CheckingResult
                ?? throw new InvalidOperationException("Approved repair quote is missing its checking result.");
            string solutionDescription = approvedItem.SolutionDescription
                ?? throw new InvalidOperationException("Approved repair quote is missing its solution description.");
            long totalAmount = approvedItem.TotalAmount
                ?? throw new InvalidOperationException("Approved repair quote is missing its amount.");

            return new ApproveRepairQuote_UCOutput(ticket.Id, approvedItem.Id, repairType,
                checkingResult, solutionDescription, totalAmount, approvedAt, recordedBy,
                approvedItem.Status.ToString(), ticket.Status.ToString(), !ReferenceEquals(existingItem, approvedItem));
        }, cancellationToken);
    }
}
