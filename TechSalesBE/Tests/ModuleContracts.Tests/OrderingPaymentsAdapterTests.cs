using Microsoft.Extensions.Configuration;
using OrderingModule.Application.Ports;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class MockOrderingPaymentsAdapterTests
{
    [Fact]
    public async Task GetLatestOrderPaymentAsync_returns_complete_fixture_for_order()
    {
        Guid orderId = Guid.NewGuid();
        MockOrderingPaymentsAdapter adapter = CreateAdapter(CreateFixture(
            orderId,
            "SUCCESS",
            "ONLINE",
            "SAMPLE_ONLINE_CODE"));

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(orderId, CancellationToken.None);

        Assert.NotNull(snapshot);
        Assert.Equal("SUCCESS", snapshot.PaymentStatus);
        Assert.Equal("ONLINE", snapshot.TransactionMethodType);
        Assert.Equal("SAMPLE_ONLINE_CODE", snapshot.TransactionMethodCode);
    }

    [Fact]
    public async Task GetLatestOrderPaymentAsync_returns_null_when_payment_fixture_is_missing()
    {
        MockOrderingPaymentsAdapter adapter = CreateAdapter(new Dictionary<string, string?>());

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Null(snapshot);
    }

    [Theory]
    [InlineData("SUCCESS")]
    [InlineData("PENDING")]
    [InlineData("FAILED")]
    public async Task GetLatestOrderPaymentAsync_preserves_online_payment_status(string paymentStatus)
    {
        Guid orderId = Guid.NewGuid();
        MockOrderingPaymentsAdapter adapter = CreateAdapter(CreateFixture(
            orderId,
            paymentStatus,
            "ONLINE",
            "SAMPLE_ONLINE_CODE"));

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(orderId, CancellationToken.None);

        Assert.NotNull(snapshot);
        Assert.Equal(paymentStatus, snapshot.PaymentStatus);
        Assert.Equal("ONLINE", snapshot.TransactionMethodType);
        Assert.Equal("SAMPLE_ONLINE_CODE", snapshot.TransactionMethodCode);
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("SUCCESS")]
    public async Task GetLatestOrderPaymentAsync_preserves_cash_type_and_status_without_interpreting_code(string paymentStatus)
    {
        Guid orderId = Guid.NewGuid();
        MockOrderingPaymentsAdapter adapter = CreateAdapter(CreateFixture(
            orderId,
            paymentStatus,
            "CASH",
            "UNMAPPED_CASH_METHOD_FIXTURE"));

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(orderId, CancellationToken.None);

        Assert.NotNull(snapshot);
        Assert.Equal(paymentStatus, snapshot.PaymentStatus);
        Assert.Equal("CASH", snapshot.TransactionMethodType);
        Assert.Equal("UNMAPPED_CASH_METHOD_FIXTURE", snapshot.TransactionMethodCode);
    }

    [Theory]
    [InlineData("PaymentStatus")]
    [InlineData("TransactionMethodType")]
    [InlineData("TransactionMethodCode")]
    public async Task GetLatestOrderPaymentAsync_preserves_missing_snapshot_field(string missingProperty)
    {
        Guid orderId = Guid.NewGuid();
        Dictionary<string, string?> fixture = CreateFixture(
            orderId,
            "SUCCESS",
            "ONLINE",
            "SAMPLE_ONLINE_CODE");
        fixture.Remove(FixtureKey(orderId, missingProperty));
        MockOrderingPaymentsAdapter adapter = CreateAdapter(fixture);

        OrderingPaymentSnapshot? snapshot = await adapter.GetLatestOrderPaymentAsync(orderId, CancellationToken.None);

        Assert.NotNull(snapshot);
        if (missingProperty == "PaymentStatus")
        {
            Assert.Null(snapshot.PaymentStatus);
        }
        else
        {
            Assert.Equal("SUCCESS", snapshot.PaymentStatus);
        }

        if (missingProperty == "TransactionMethodType")
        {
            Assert.Null(snapshot.TransactionMethodType);
        }
        else
        {
            Assert.Equal("ONLINE", snapshot.TransactionMethodType);
        }

        if (missingProperty == "TransactionMethodCode")
        {
            Assert.Null(snapshot.TransactionMethodCode);
        }
        else
        {
            Assert.Equal("SAMPLE_ONLINE_CODE", snapshot.TransactionMethodCode);
        }
    }

    [Fact]
    public async Task GetLatestOrderPaymentAsync_reads_all_fields_from_requested_order_fixture()
    {
        Guid firstOrderId = Guid.NewGuid();
        Guid secondOrderId = Guid.NewGuid();
        Dictionary<string, string?> fixture = CreateFixture(
            firstOrderId,
            "SUCCESS",
            "ONLINE",
            "SAMPLE_FIRST_CODE");
        foreach (KeyValuePair<string, string?> item in CreateFixture(
            secondOrderId,
            "FAILED",
            "CASH",
            "SAMPLE_SECOND_CODE"))
        {
            fixture.Add(item.Key, item.Value);
        }

        MockOrderingPaymentsAdapter adapter = CreateAdapter(fixture);

        OrderingPaymentSnapshot? firstSnapshot = await adapter.GetLatestOrderPaymentAsync(firstOrderId, CancellationToken.None);
        OrderingPaymentSnapshot? secondSnapshot = await adapter.GetLatestOrderPaymentAsync(secondOrderId, CancellationToken.None);

        Assert.NotNull(firstSnapshot);
        Assert.Equal("SUCCESS", firstSnapshot.PaymentStatus);
        Assert.Equal("ONLINE", firstSnapshot.TransactionMethodType);
        Assert.Equal("SAMPLE_FIRST_CODE", firstSnapshot.TransactionMethodCode);
        Assert.NotNull(secondSnapshot);
        Assert.Equal("FAILED", secondSnapshot.PaymentStatus);
        Assert.Equal("CASH", secondSnapshot.TransactionMethodType);
        Assert.Equal("SAMPLE_SECOND_CODE", secondSnapshot.TransactionMethodCode);
    }

    [Fact]
    public async Task GetLatestOrderPaymentAsync_throws_when_cancellation_is_requested()
    {
        MockOrderingPaymentsAdapter adapter = CreateAdapter(new Dictionary<string, string?>());
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            adapter.GetLatestOrderPaymentAsync(Guid.NewGuid(), cancellation.Token));
    }

    private static MockOrderingPaymentsAdapter CreateAdapter(Dictionary<string, string?> values)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        return new MockOrderingPaymentsAdapter(configuration);
    }

    private static Dictionary<string, string?> CreateFixture(
        Guid orderId,
        string? paymentStatus,
        string? transactionMethodType,
        string? transactionMethodCode)
    {
        Dictionary<string, string?> fixture = new Dictionary<string, string?>
        {
            [FixtureKey(orderId, "PaymentStatus")] = paymentStatus,
            [FixtureKey(orderId, "TransactionMethodType")] = transactionMethodType,
            [FixtureKey(orderId, "TransactionMethodCode")] = transactionMethodCode
        };

        return fixture;
    }

    private static string FixtureKey(Guid orderId, string propertyName)
    {
        return $"OrderingPayments:Fixtures:{orderId:D}:{propertyName}";
    }
}
