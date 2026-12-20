using MediatR;

namespace AfterSaleModule.Application.UseCases.GetRepairTickets;

internal sealed record GetRepairTickets_UCInput(
    Guid ActorId,
    bool IsManagement,
    int PageNumber,
    int PageSize,
    string? Status,
    string? ItemStatus,
    Guid? CustomerId,
    string? ContactPhone,
    string? SerialNumber,
    DateTimeOffset? From,
    DateTimeOffset? To) : IRequest<GetRepairTickets_UCOutput>;
