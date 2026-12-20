using MediatR;

namespace AfterSaleModule.Application.UseCases.DeliverRepairItems;

internal sealed record DeliverRepairItems_UCInput(
    Guid ActorId,
    Guid RepairTicketId,
    List<Guid>? RepairTicketItemIds) : IRequest<DeliverRepairItems_UCOutput>;
