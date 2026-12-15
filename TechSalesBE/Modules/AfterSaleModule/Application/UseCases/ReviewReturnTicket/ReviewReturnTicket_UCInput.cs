using AfterSaleModule.Domain.ValueObjects;
using MediatR;

namespace AfterSaleModule.Application.UseCases.ReviewReturnTicket;

internal sealed record ReviewReturnTicket_UCInput(Guid ActorId, Guid TicketId, List<ReturnReviewRequestItem> Items)
    : IRequest<ReviewReturnTicket_UCOutput>;
