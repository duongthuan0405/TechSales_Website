using MediatR;

namespace AfterSaleModule.Application.UseCases.GetReturnTickets;

internal sealed record GetReturnTickets_UCInput(Guid ActorId, bool IsManagement, Guid? CustomerId,
    string? Status, Guid? OrderId, string? ContactPhone, DateTimeOffset? From, DateTimeOffset? To,
    int PageNumber, int PageSize) : IRequest<GetReturnTickets_UCOutput>;
