using MediatR;

namespace ReportingModule.Application.UseCases.ActivityLogs.GetActivityLogs;

internal sealed record GetActivityLogs_UCInput(
    Guid? ActorUserId, string? Source, string? Module, string? Action,
    string? EntityType, Guid? EntityId, string? Result,
    DateTimeOffset? From, DateTimeOffset? To, int PageNumber, int PageSize)
    : IRequest<GetActivityLogs_UCOutput>;
