using AfterSaleModule.Application.Exceptions;
using AfterSaleModule.Application.Ports;
using AfterSaleModule.Application.Repositories;
using AfterSaleModule.Application.Services;
using AfterSaleModule.Domain.Entities;
using AfterSaleModule.Domain.Exceptions;
using AfterSaleModule.Domain.Enums;
using AfterSaleModule.Domain.Rules;
using AfterSaleModule.Domain.ValueObjects;
using CommonModule.BusinessExceptions;
using CommonModule.Domain.Exceptions;
using MediatR;

namespace AfterSaleModule.Application.UseCases.ReviewReturnTicket;

internal sealed class ReviewReturnTicket_UCHandler : IRequestHandler<ReviewReturnTicket_UCInput, ReviewReturnTicket_UCOutput>
{
    private readonly IReturnTicketRepository _tickets;
    private readonly IAfterSaleTicketTransaction _transaction;
    private readonly IReturnOrderPricing _pricing;
    private readonly TimeProvider _clock;

    public ReviewReturnTicket_UCHandler(IReturnTicketRepository tickets, IAfterSaleTicketTransaction transaction,
        IReturnOrderPricing pricing, TimeProvider clock)
    {
        _tickets = tickets;
        _transaction = transaction;
        _pricing = pricing;
        _clock = clock;
    }

    public async Task<ReviewReturnTicket_UCOutput> Handle(ReviewReturnTicket_UCInput input, CancellationToken cancellationToken)
    {
        return await _transaction.ExecuteAsync(input.TicketId, async () =>
        {
            ReturnTicket? ticket = await _tickets.GetByIdAsync(input.TicketId, null, cancellationToken);
            if (ticket == null)
            {
                throw new BusinessException(BusinessExceptionCode.NOT_FOUND, BusinessExceptionMessage.ReturnTicketNotFound);
            }
            ReturnReviewRules.EnsureRequest(ticket, input.Items);
            ReturnOrderPricing? pricing = null;
            if (ReturnReviewRules.RequiresPricing(ticket, input.Items))
            {
                pricing = await _pricing.GetAsync(ticket.OrderId, cancellationToken);
            }
            List<ReturnItemReview> reviews = ReturnReviewRules.BuildReviews(ticket, input.Items, pricing);
            bool changed = ticket.Status == ReturnTicketStatus.CHECKING;
            try
            {
                // PostgreSQL persists microseconds; keep the first response identical to a later retry's audit.
                DateTimeOffset now = _clock.GetUtcNow();
                DateTimeOffset reviewedAt = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
                ticket.Review(reviews, input.ActorId, reviewedAt);
            }
            catch (DomainException error) when (error.Code == DomainExceptionCode.ReturnReviewConflict)
            {
                throw new BusinessException(BusinessExceptionCode.CONFLICT, error.Message);
            }
            await _tickets.SaveReviewAsync(ticket, cancellationToken);
            List<ReviewedReturnItem> items = ticket.Items.Select(item => new ReviewedReturnItem(item.Id,
                item.ProductId, item.SerialNumber, item.Decision.ToString(), item.CheckingDescription,
                item.StockDisposition?.ToString(), item.RefundAmount)).ToList();
            return new ReviewReturnTicket_UCOutput(ticket.Id, ticket.Status.ToString(), ticket.ReviewedBy,
                ticket.ReviewedAt, ticket.UpdatedAt, ticket.ApprovedRefundAmount, items, changed);
        }, cancellationToken);
    }
}
