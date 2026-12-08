using Microsoft.Extensions.Configuration;
using OrderingModule.Application.Ports;

namespace TechSalesBE.WebAPI.Integration;

internal sealed class MockOrderingPaymentsAdapter : IOrderingPayments
{
    private readonly IConfiguration _configuration;

    public MockOrderingPaymentsAdapter(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public Task<OrderingPaymentSnapshot?> GetLatestOrderPaymentAsync(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IConfigurationSection fixture = _configuration.GetSection($"OrderingPayments:Fixtures:{orderId:D}");
        if (!fixture.Exists())
        {
            return Task.FromResult<OrderingPaymentSnapshot?>(null);
        }

        var snapshot = new OrderingPaymentSnapshot(
            fixture["PaymentStatus"],
            fixture["TransactionMethodType"],
            fixture["TransactionMethodCode"]);

        return Task.FromResult<OrderingPaymentSnapshot?>(snapshot);
    }
}
