using MediatR;

namespace AfterSaleModule.Application.UseCases.GetRepairTicketById;

internal sealed record GetRepairTicketById_UCInput(Guid ActorId, bool IsManagement, Guid RepairTicketId)
    : IRequest<GetRepairTicketById_UCOutput>;
