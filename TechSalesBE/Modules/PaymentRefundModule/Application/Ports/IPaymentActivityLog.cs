namespace PaymentRefundModule.Application.Ports;

public interface IPaymentActivityLog
{
    Task WriteAsync(string action, string entityType, Guid entityId, string source,
        string? changesJson, CancellationToken cancellationToken);
}
