namespace PaymentRefundModule.Application.Ports;

public interface IReturnRefundSource
{
    Task<ReturnRefundSource?> GetAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<List<Guid>> GetCandidateIdsAsync(int offset, int limit, CancellationToken cancellationToken = default);
}

public sealed record ReturnRefundSource(Guid TicketId, Guid OrderId, string Status,
    long? ApprovedAmount, bool ReadyForRefund);
