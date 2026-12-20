using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PaymentRefundModule.Application.Ports;
using PaymentRefundModule.Application.Services;

namespace PaymentRefundModule.Infrastructure.Services;

internal sealed class ReturnRefundWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ReturnRefundWorker> _logger;
    public ReturnRefundWorker(IServiceScopeFactory scopes, ILogger<ReturnRefundWorker> logger)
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
                int offset = 0;
                while (!stoppingToken.IsCancellationRequested)
                {
                    List<Guid> ids;
                    using (IServiceScope scope = _scopes.CreateScope())
                    {
                        ids = await scope.ServiceProvider.GetRequiredService<IReturnRefundSource>()
                            .GetCandidateIdsAsync(offset, 100, stoppingToken);
                    }
                    foreach (Guid id in ids)
                    {
                        try
                        {
                            using IServiceScope scope = _scopes.CreateScope();
                            IReturnRefundSource returns = scope.ServiceProvider.GetRequiredService<IReturnRefundSource>();
                            ReturnRefundSource? source = await returns.GetAsync(id, stoppingToken);
                            if (source != null && source.ReadyForRefund && source.ApprovedAmount.HasValue
                                && source.ApprovedAmount.Value > 0)
                            {
                                await scope.ServiceProvider.GetRequiredService<IReturnRefundCreation>().EnsureAsync(id, stoppingToken);
                            }
                        }
                        catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                        {
                            _logger.LogWarning(error, "Return refund {TicketId} will be retried next cycle.", id);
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
                _logger.LogError(error, "Return refund scan failed; retrying next cycle.");
            }
        }
    }
}
