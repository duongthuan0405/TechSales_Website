using Microsoft.Extensions.Configuration;
using OrderingModule.Application.Ports;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderingPaymentsAdapterTests
{
    [Fact]
    public async Task GetLatestOrderPaymentAsync_returns_complete_fixture_for_order()
    {
        Guid orderId = Guid.NewGuid();
        OrderingPaymentsAdapter adapter = CreateAdapter(new Dictionary<string, string?>
        {
            [FixtureKey(orderId, "PaymentMethod")] = "MOMO",
            [FixtureKey(orderId, "PaymentStatus")] = "SUCCESS"
        });

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(orderId, CancellationToken.None);

        Assert.NotNull(snapshot);
        Assert.Equal("MOMO", snapshot.PaymentMethod);
        Assert.Equal("SUCCESS", snapshot.PaymentStatus);
    }

    [Fact]
    public async Task GetLatestOrderPaymentAsync_returns_null_when_fixture_is_missing()
    {
        OrderingPaymentsAdapter adapter = CreateAdapter(new Dictionary<string, string?>());

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Null(snapshot);
    }

    [Fact]
    public async Task GetLatestOrderPaymentAsync_preserves_null_status_when_only_method_is_configured()
    {
        Guid orderId = Guid.NewGuid();
        OrderingPaymentsAdapter adapter = CreateAdapter(new Dictionary<string, string?>
        {
            [FixtureKey(orderId, "PaymentMethod")] = "VNPAY"
        });

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(orderId, CancellationToken.None);

        Assert.NotNull(snapshot);
        Assert.Equal("VNPAY", snapshot.PaymentMethod);
        Assert.Null(snapshot.PaymentStatus);
    }

    [Fact]
    public async Task GetLatestOrderPaymentAsync_preserves_null_method_when_only_status_is_configured()
    {
        Guid orderId = Guid.NewGuid();
        OrderingPaymentsAdapter adapter = CreateAdapter(new Dictionary<string, string?>
        {
            [FixtureKey(orderId, "PaymentStatus")] = "PENDING"
        });

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(orderId, CancellationToken.None);

        Assert.NotNull(snapshot);
        Assert.Null(snapshot.PaymentMethod);
        Assert.Equal("PENDING", snapshot.PaymentStatus);
    }

    [Fact]
    public async Task GetLatestOrderPaymentAsync_reads_both_values_from_the_requested_order_fixture()
    {
        Guid firstOrderId = Guid.NewGuid();
        Guid secondOrderId = Guid.NewGuid();
        OrderingPaymentsAdapter adapter = CreateAdapter(new Dictionary<string, string?>
        {
            [FixtureKey(firstOrderId, "PaymentMethod")] = "MOMO",
            [FixtureKey(firstOrderId, "PaymentStatus")] = "SUCCESS",
            [FixtureKey(secondOrderId, "PaymentMethod")] = "VNPAY",
            [FixtureKey(secondOrderId, "PaymentStatus")] = "FAILED"
        });

        OrderingPaymentSnapshot? firstSnapshot = await adapter.GetLatestOrderPaymentAsync(firstOrderId, CancellationToken.None);
        OrderingPaymentSnapshot? secondSnapshot = await adapter.GetLatestOrderPaymentAsync(secondOrderId, CancellationToken.None);

        Assert.NotNull(firstSnapshot);
        Assert.Equal("MOMO", firstSnapshot.PaymentMethod);
        Assert.Equal("SUCCESS", firstSnapshot.PaymentStatus);
        Assert.NotNull(secondSnapshot);
        Assert.Equal("VNPAY", secondSnapshot.PaymentMethod);
        Assert.Equal("FAILED", secondSnapshot.PaymentStatus);
    }

    [Fact]
    public async Task GetLatestOrderPaymentAsync_throws_when_cancellation_is_requested()
    {
        OrderingPaymentsAdapter adapter = CreateAdapter(new Dictionary<string, string?>());
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            adapter.GetLatestOrderPaymentAsync(Guid.NewGuid(), cancellation.Token));
    }

    private static OrderingPaymentsAdapter CreateAdapter(Dictionary<string, string?> values)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        return new OrderingPaymentsAdapter(configuration);
    }

    private static string FixtureKey(Guid orderId, string propertyName)
    {
        return $"OrderingPayments:Fixtures:{orderId:D}:{propertyName}";
    }
}
