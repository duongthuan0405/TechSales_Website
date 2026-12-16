using MediatR;
namespace AfterSaleModule.Application.UseCases.CompleteReturnTicket;
internal sealed record CompleteReturnTicket_UCInput(Guid ActorId, Guid TicketId) : IRequest<CompleteReturnTicket_UCOutput>;
