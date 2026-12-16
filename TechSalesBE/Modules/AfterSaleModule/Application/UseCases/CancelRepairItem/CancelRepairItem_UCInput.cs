using MediatR;

namespace AfterSaleModule.Application.UseCases.CancelRepairItem;

internal sealed record CancelRepairItem_UCInput(
    Guid ActorId,
    Guid RepairTicketId,
    Guid RepairTicketItemId,
    string? CancellationReason,
    bool ReturnedToCustomer) : IRequest<CancelRepairItem_UCOutput>;
