using PaymentRefundModule.Application.Ports;
using ReportingModule.Contracts;
using System.Security.Claims;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class PaymentActivityLogAdapter : IPaymentActivityLog
{
    private readonly IActivityLogWriter _writer;
    private readonly IHttpContextAccessor _http;

    public PaymentActivityLogAdapter(IActivityLogWriter writer, IHttpContextAccessor http)
    {
        _writer = writer;
        _http = http;
    }

    public async Task WriteAsync(string action, string entityType, Guid entityId, string source,
        string? changesJson, CancellationToken cancellationToken)
    {
        ClaimsPrincipal? user = _http.HttpContext?.User;
        string? actorText = user?.FindFirstValue(ClaimTypes.NameIdentifier) ?? user?.FindFirstValue("sub");
        Guid? actorId = Guid.TryParse(actorText, out Guid id) && id != Guid.Empty ? id : null;
        string actualSource = source == "USER" && !actorId.HasValue ? "SYSTEM" : source;
        await _writer.WriteAsync(new ActivityLogEntry(
            actualSource == "USER" ? actorId : null,
            actualSource == "USER" ? user?.FindFirstValue("name") ?? user?.FindFirstValue(ClaimTypes.Name) : null,
            actualSource == "USER" ? user?.FindFirstValue("role") ?? user?.FindFirstValue(ClaimTypes.Role) : null,
            actualSource,
            action.StartsWith("REFUND_", StringComparison.Ordinal) ? "REFUND" : "PAYMENT",
            action, entityType, entityId,
            action == "PAYMENT_GATEWAY_FAILED" ? "FAILED" : "SUCCESS", changesJson,
            TraceId: _http.HttpContext?.TraceIdentifier), cancellationToken);
    }
}
