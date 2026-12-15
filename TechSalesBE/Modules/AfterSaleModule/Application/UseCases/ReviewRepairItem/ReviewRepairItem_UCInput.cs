using MediatR;

namespace AfterSaleModule.Application.UseCases.ReviewRepairItem;

internal sealed record ReviewRepairItem_UCInput(Guid ActorId, Guid RepairTicketId,
    Guid RepairTicketItemId, string? RepairType, string? CheckingResult,
    string? SolutionDescription, long? TotalAmount) : IRequest<ReviewRepairItem_UCOutput>;
