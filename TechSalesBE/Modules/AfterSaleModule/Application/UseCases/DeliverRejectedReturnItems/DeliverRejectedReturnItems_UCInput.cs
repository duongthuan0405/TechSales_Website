using MediatR;
namespace AfterSaleModule.Application.UseCases.DeliverRejectedReturnItems;
internal sealed record DeliverRejectedReturnItems_UCInput(Guid ActorId, Guid TicketId, List<Guid> ItemIds) : IRequest<DeliverRejectedReturnItems_UCOutput>;
