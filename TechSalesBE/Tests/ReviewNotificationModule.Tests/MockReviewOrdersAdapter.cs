using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Hosting;
using ReviewNotificationModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class MockReviewOrdersAdapter : IReviewOrders
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public MockReviewOrdersAdapter(IConfiguration configuration, IWebHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    public Task<bool> HasDeliveredProductAsync(Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_environment.IsDevelopment())
        {
            return Task.FromResult(false);
        }

        // TODO: Replace development fixtures with the Ordering review eligibility contract.
        // Configured user/product pairs simulate DELIVERED orders; all other pairs are ineligible.
        bool delivered = _configuration.GetSection($"ReviewOrdersMock:DeliveredProducts:{userId:D}").GetChildren()
            .Any(entry => Guid.TryParse(entry.Value, out Guid configuredProduct) && configuredProduct == productId);
        return Task.FromResult(delivered);
    }
}
