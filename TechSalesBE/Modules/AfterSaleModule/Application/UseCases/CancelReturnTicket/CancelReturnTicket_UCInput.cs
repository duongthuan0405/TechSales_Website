using MediatR;
namespace AfterSaleModule.Application.UseCases.CancelReturnTicket;
internal sealed record CancelReturnTicket_UCInput(Guid ActorId, Guid TicketId, string CancellationReason, bool AllItemsReturned) : IRequest<CancelReturnTicket_UCOutput>;
