using AfterSaleModule.Domain.ValueObjects;
using MediatR;

namespace AfterSaleModule.Application.UseCases.CreateReturnTicket;

internal sealed record CreateReturnTicket_UCInput(Guid ActorId, string ReasonDescription, string ContactName,
    string ContactPhone, string? ContactNote, List<AfterSaleSerialKey> Items) : IRequest<CreateReturnTicket_UCOutput>;
