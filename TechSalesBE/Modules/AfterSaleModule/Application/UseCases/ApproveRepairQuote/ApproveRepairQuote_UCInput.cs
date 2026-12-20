using MediatR;

namespace AfterSaleModule.Application.UseCases.ApproveRepairQuote;

internal sealed record ApproveRepairQuote_UCInput(Guid ActorId, Guid RepairTicketId,
    Guid RepairTicketItemId) : IRequest<ApproveRepairQuote_UCOutput>;
