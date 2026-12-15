using MediatR;

namespace AfterSaleModule.Application.UseCases.GetRepairBilling;

internal sealed record GetRepairBilling_UCInput(Guid RepairTicketId)
    : IRequest<GetRepairBilling_UCOutput>;
