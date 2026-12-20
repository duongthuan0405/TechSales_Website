using MediatR;

namespace AfterSaleModule.Application.UseCases.StartRepairItem;

internal sealed record StartRepairItem_UCInput(Guid ActorId, Guid RepairTicketId,
    Guid RepairTicketItemId) : IRequest<StartRepairItem_UCOutput>;
