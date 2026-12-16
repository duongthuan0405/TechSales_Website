using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PaymentRefundModule.Contracts;
using PaymentRefundModule.Domain.Enums;
using PaymentRefundModule.Infrastructure.Persistence;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class CancelledOrderPaymentWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<CancelledOrderPaymentWorker> _logger;
    public CancelledOrderPaymentWorker(IServiceScopeFactory scopes, ILogger<CancelledOrderPaymentWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                // Scan persisted references, not an in-memory queue: restarts and lost responses are recoverable.
                int offset = 0;
                while (!stoppingToken.IsCancellationRequested)
                {
                    List<Guid> ids;
                    using (IServiceScope scope = _scopes.CreateScope())
                    {
                        PaymentRefundDbContext db = scope.ServiceProvider.GetRequiredService<PaymentRefundDbContext>();
                        ids = await db.Payments.AsNoTracking().Where(row => row.Type == PaymentType.ORDER && row.OrderId != null)
                            .Select(row => row.OrderId!.Value).Distinct().OrderBy(id => id)
                            .Skip(offset).Take(100).ToListAsync(stoppingToken);
                    }
                    foreach (Guid orderId in ids)
                    {
                        try
                        {
                            using IServiceScope scope = _scopes.CreateScope();
                            await scope.ServiceProvider.GetRequiredService<IOrderCancellationPayments>()
                                .ReconcileAsync(orderId, stoppingToken);
                        }
                        catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                        {
                            _logger.LogError(error, "Cancelled order payment reconciliation failed for {OrderId}.", orderId);
                        }
                    }
                    if (ids.Count < 100)
                    {
                        break;
                    }
                    offset += ids.Count;
                }
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(error, "Cancelled order payment scan failed; retrying next cycle.");
            }
        }
    }
}
