using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.ReviewRepairItem;

internal sealed class ReviewRepairItem_UCHandler : IRequestHandler<ReviewRepairItem_UCInput, ReviewRepairItem_UCOutput>
{
    private readonly IRepairTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly TimeProvider _clock;

    public ReviewRepairItem_UCHandler(IRepairTicketRepository tickets,
        IAfterSaleTicketTransaction transaction, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _clock = clock;
    }

    public async Task<ReviewRepairItem_UCOutput> Handle(ReviewRepairItem_UCInput input,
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

            RepairTicketItem? existingItem = ticket.Items.SingleOrDefault(item => item.Id == input.RepairTicketItemId);
            if (existingItem == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND,
                    BusinessExceptionMessage.RepairTicketItemNotFound);
            }

            DateTimeOffset now = _clock.GetUtcNow();
            DateTimeOffset timestamp = new DateTimeOffset(
                now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
            RepairItemReview review = new RepairItemReview(
                RepairTicketRules.ParseRepairType(input.RepairType), input.CheckingResult,
                input.SolutionDescription, input.TotalAmount);

            RepairTicketItem item;
            try
            {
                item = ticket.ReviewItem(input.RepairTicketItemId, review, timestamp, input.ActorId);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.RepairReviewConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }

            await _tickets.SaveReviewAsync(ticket, item.Id, cancellationToken);
            return new ReviewRepairItem_UCOutput(ticket.Id, item.Id, item.OrderId, item.ProductId,
                item.SerialNumber, item.RepairType!.Value.ToString(), item.CheckingResult!,
                item.SolutionDescription!, item.TotalAmount!.Value, item.Status.ToString(),
                ticket.Status.ToString(), item.UpdatedAt, !ReferenceEquals(existingItem, item));
        }, cancellationToken);
    }
}
