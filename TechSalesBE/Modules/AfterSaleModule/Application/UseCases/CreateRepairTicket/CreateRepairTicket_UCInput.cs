using MediatR;

namespace AfterSaleModule.Application.UseCases.CreateRepairTicket;

internal sealed record CreateRepairTicket_UCInput(Guid ActorId, string? ContactName, string? ContactPhone,
    string? ContactNote, string? Note, List<CreateRepairTicketItemInput?>? Items)
    : IRequest<CreateRepairTicket_UCOutput>;

internal sealed record CreateRepairTicketItemInput(Guid ProductId, string? SerialNumber,
    string? ProblemDescription, string? ReceivedCondition);
