using MediatR;
namespace AfterSaleModule.Application.UseCases.ProcessReturnInventory;
internal sealed record ProcessReturnInventory_UCInput(Guid ActorId, Guid TicketId) : IRequest<ProcessReturnInventory_UCOutput>;
