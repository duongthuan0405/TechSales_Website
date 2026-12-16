using MediatR;

namespace AfterSaleModule.Application.UseCases.FinishRepairItem;

internal sealed record FinishRepairItem_UCInput(Guid ActorId, Guid RepairTicketId,
    Guid RepairTicketItemId, string? SolutionDescription) : IRequest<FinishRepairItem_UCOutput>;
