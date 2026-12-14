using MediatR;

namespace AfterSaleModule.Application.UseCases.GetReturnTicketById;

internal sealed record GetReturnTicketById_UCInput(Guid ActorId, bool IsManagement, Guid TicketId)
    : IRequest<GetReturnTicketById_UCOutput>;
