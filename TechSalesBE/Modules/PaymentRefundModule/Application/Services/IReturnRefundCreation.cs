namespace PaymentRefundModule.Application.Services;

internal interface IReturnRefundCreation
{
    Task<ReturnRefundCreationResult> EnsureAsync(Guid ticketId, CancellationToken cancellationToken = default);
}

public sealed record ReturnRefundCreationResult(Guid ReturnTicketId, Guid OrderId, Guid? RefundId,
    long Amount, string? Status, bool Created);
