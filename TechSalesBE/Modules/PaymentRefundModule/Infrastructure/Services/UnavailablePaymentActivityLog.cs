using PaymentRefundModule.Application.Ports;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class UnavailablePaymentActivityLog : IPaymentActivityLog
{
    public Task WriteAsync(string action, string entityType, Guid entityId, string source,
        string? changesJson, CancellationToken cancellationToken) => Task.CompletedTask;
}
