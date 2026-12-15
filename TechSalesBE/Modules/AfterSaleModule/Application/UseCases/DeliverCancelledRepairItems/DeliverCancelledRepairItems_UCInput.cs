using MediatR;

namespace AfterSaleModule.Application.UseCases.DeliverCancelledRepairItems;

internal sealed record DeliverCancelledRepairItems_UCInput(
    Guid ActorId,
    Guid RepairTicketId,
    List<Guid>? RepairTicketItemIds) : IRequest<DeliverCancelledRepairItems_UCOutput>;
