using CommonModule.BusinessExceptions;
using Microsoft.Extensions.Logging.Abstractions;
using OrderingModule.Application.Ports;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class MockOrderingInventoryAdapterTests
{
    [Fact]
    public async Task ReserveAsync_creates_serial_mapping_by_order_and_product()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);
        Guid orderId = Guid.NewGuid();
        List<string> expectedSerials = data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId]
            .Take(2)
            .ToList();

        await adapter.ReserveAsync(orderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 2)
            }, CancellationToken.None);

        Assert.Equal(expectedSerials,
            data.ReservedSerialsByOrder[orderId][OrderingCheckoutMockData.ProductId]);
        Assert.Equal(8, data.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(8, data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId].Count);
    }

    [Fact]
    public async Task GetReservedUnitsAsync_returns_only_units_for_requested_order()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);
        Guid firstOrderId = Guid.NewGuid();
        Guid secondOrderId = Guid.NewGuid();
        await adapter.ReserveAsync(firstOrderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None);
        await adapter.ReserveAsync(secondOrderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.SecondProductId, 1)
            }, CancellationToken.None);

        List<OrderingProductSerial> firstUnits = await adapter.GetReservedUnitsAsync(firstOrderId, CancellationToken.None);
        List<OrderingProductSerial> secondUnits = await adapter.GetReservedUnitsAsync(secondOrderId, CancellationToken.None);
        List<OrderingProductSerial> missingUnits = await adapter.GetReservedUnitsAsync(Guid.NewGuid(), CancellationToken.None);

        OrderingProductSerial firstUnit = Assert.Single(firstUnits);
        Assert.Equal(OrderingCheckoutMockData.ProductId, firstUnit.ProductId);
        Assert.Equal(data.ReservedSerialsByOrder[firstOrderId][OrderingCheckoutMockData.ProductId][0], firstUnit.SerialNumber);
        OrderingProductSerial secondUnit = Assert.Single(secondUnits);
        Assert.Equal(OrderingCheckoutMockData.SecondProductId, secondUnit.ProductId);
        Assert.Empty(missingUnits);
    }

    [Fact]
    public async Task Two_orders_for_same_product_receive_different_serials()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);
        Guid firstOrderId = Guid.NewGuid();
        Guid secondOrderId = Guid.NewGuid();

        await adapter.ReserveAsync(firstOrderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None);
        await adapter.ReserveAsync(secondOrderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None);

        string firstSerial = Assert.Single(data.ReservedSerialsByOrder[firstOrderId][OrderingCheckoutMockData.ProductId]);
        string secondSerial = Assert.Single(data.ReservedSerialsByOrder[secondOrderId][OrderingCheckoutMockData.ProductId]);

        Assert.NotEqual(firstSerial, secondSerial);
    }

    [Fact]
    public async Task ReserveAsync_fails_without_mutating_stock_or_pool_when_fixture_serials_are_insufficient()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        data.AvailableSerialsByProduct[OrderingCheckoutMockData.SecondProductId] = new List<string>
        {
            "FIXTURE-ONLY-001"
        };
        List<string> firstProductSerials =
            data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId].ToList();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);

        await Assert.ThrowsAsync<BusinessException>(() => adapter.ReserveAsync(Guid.NewGuid(),
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1),
                new OrderingInventoryItem(OrderingCheckoutMockData.SecondProductId, 2)
            }, CancellationToken.None));

        Assert.Equal(10, data.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(20, data.AvailableStock[OrderingCheckoutMockData.SecondProductId]);
        Assert.Equal(firstProductSerials, data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(new List<string> { "FIXTURE-ONLY-001" },
            data.AvailableSerialsByProduct[OrderingCheckoutMockData.SecondProductId]);
        Assert.Empty(data.Reservations);
        Assert.Empty(data.ReservedSerialsByOrder);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ReserveAsync_rejects_empty_serial_fixtures_without_changing_reservation_state(
        string? invalidSerial)
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId] = new List<string>
        {
            invalidSerial!
        };
        int stockBefore = data.AvailableStock[OrderingCheckoutMockData.ProductId];
        List<string> serialsBefore = data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId].ToList();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);

        await Assert.ThrowsAsync<BusinessException>(() => adapter.ReserveAsync(Guid.NewGuid(),
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None));

        Assert.Equal(stockBefore, data.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(serialsBefore, data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId]);
        Assert.Empty(data.Reservations);
        Assert.Empty(data.ReservedSerialsByOrder);
    }

    [Fact]
    public async Task ReserveAsync_rejects_duplicate_serial_fixtures_without_changing_reservation_state()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId] = new List<string>
        {
            "DUPLICATE-SERIAL",
            "DUPLICATE-SERIAL"
        };
        int stockBefore = data.AvailableStock[OrderingCheckoutMockData.ProductId];
        List<string> serialsBefore = data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId].ToList();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);

        await Assert.ThrowsAsync<BusinessException>(() => adapter.ReserveAsync(Guid.NewGuid(),
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None));

        Assert.Equal(stockBefore, data.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(serialsBefore, data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId]);
        Assert.Empty(data.Reservations);
        Assert.Empty(data.ReservedSerialsByOrder);
    }

    [Fact]
    public async Task GetReservedUnitsAsync_rejects_whitespace_in_corrupted_reservation_mapping()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);
        Guid orderId = Guid.NewGuid();
        await adapter.ReserveAsync(orderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None);
        data.ReservedSerialsByOrder[orderId][OrderingCheckoutMockData.ProductId][0] = "   ";

        BusinessException error = await Assert.ThrowsAsync<BusinessException>(
            () => adapter.GetReservedUnitsAsync(orderId, CancellationToken.None));

        Assert.Equal(BusinessExceptionCode.CONFLICT, error.Code);
        Assert.Equal(OrderingMockMessage.InventoryInvalidSerialFixture, error.Message);
    }

    [Fact]
    public async Task ReserveAsync_is_idempotent_for_same_request_and_rejects_mismatched_request()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);
        Guid orderId = Guid.NewGuid();
        List<OrderingInventoryItem> items = new List<OrderingInventoryItem>
        {
            new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 2)
        };
        await adapter.ReserveAsync(orderId, items, CancellationToken.None);
        List<string> serialsBeforeRepeat = data.ReservedSerialsByOrder[orderId][OrderingCheckoutMockData.ProductId].ToList();

        await adapter.ReserveAsync(orderId, items, CancellationToken.None);

        Assert.Equal(8, data.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(serialsBeforeRepeat, data.ReservedSerialsByOrder[orderId][OrderingCheckoutMockData.ProductId]);
        await Assert.ThrowsAsync<BusinessException>(() => adapter.ReserveAsync(orderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None));
        Assert.Equal(8, data.AvailableStock[OrderingCheckoutMockData.ProductId]);
    }

    [Fact]
    public async Task ReleaseAsync_returns_reserved_serials_and_stock_once()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);
        Guid orderId = Guid.NewGuid();
        List<string> initialSerials = data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId].ToList();
        await adapter.ReserveAsync(orderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 2)
            }, CancellationToken.None);

        await adapter.ReleaseAsync(orderId, CancellationToken.None);

        Assert.Equal(10, data.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(initialSerials, data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId]);
        Assert.Empty(data.Reservations);
        Assert.Empty(data.ReservedSerialsByOrder);

        await adapter.ReleaseAsync(orderId, CancellationToken.None);

        Assert.Equal(10, data.AvailableStock[OrderingCheckoutMockData.ProductId]);
        Assert.Equal(initialSerials, data.AvailableSerialsByProduct[OrderingCheckoutMockData.ProductId]);
    }

    [Fact]
    public async Task Concurrent_reservations_cannot_receive_the_same_serial()
    {
        OrderingCheckoutMockData data = new OrderingCheckoutMockData();
        MockOrderingInventoryAdapter adapter = CreateAdapter(data);
        Guid firstOrderId = Guid.NewGuid();
        Guid secondOrderId = Guid.NewGuid();

        Task firstReservation = Task.Run(() => adapter.ReserveAsync(firstOrderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None));
        Task secondReservation = Task.Run(() => adapter.ReserveAsync(secondOrderId,
            new List<OrderingInventoryItem>
            {
                new OrderingInventoryItem(OrderingCheckoutMockData.ProductId, 1)
            }, CancellationToken.None));

        await Task.WhenAll(firstReservation, secondReservation);

        string firstSerial = Assert.Single(data.ReservedSerialsByOrder[firstOrderId][OrderingCheckoutMockData.ProductId]);
        string secondSerial = Assert.Single(data.ReservedSerialsByOrder[secondOrderId][OrderingCheckoutMockData.ProductId]);
        Assert.NotEqual(firstSerial, secondSerial);
    }

    [Fact]
    public async Task MarkUnitsSoldAsync_throws_when_cancellation_is_requested()
    {
        MockOrderingInventoryAdapter adapter = CreateAdapter(new OrderingCheckoutMockData());
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            adapter.MarkUnitsSoldAsync(Guid.NewGuid(), new List<OrderingProductSerial>(), cancellation.Token));
    }

    [Fact]
    public async Task MarkUnitsSoldAsync_completes_for_empty_list()
    {
        MockOrderingInventoryAdapter adapter = CreateAdapter(new OrderingCheckoutMockData());

        await adapter.MarkUnitsSoldAsync(Guid.NewGuid(), new List<OrderingProductSerial>(), CancellationToken.None);
    }

    [Fact]
    public async Task MarkUnitsSoldAsync_completes_for_units_without_claiming_inventory_was_updated()
    {
        MockOrderingInventoryAdapter adapter = CreateAdapter(new OrderingCheckoutMockData());
        List<OrderingProductSerial> units = new List<OrderingProductSerial>
        {
            new OrderingProductSerial(Guid.NewGuid(), "SN-ORDER-1")
        };

        await adapter.MarkUnitsSoldAsync(Guid.NewGuid(), units, CancellationToken.None);
    }

    private static MockOrderingInventoryAdapter CreateAdapter(OrderingCheckoutMockData data)
    {
        return new MockOrderingInventoryAdapter(data, NullLogger<MockOrderingInventoryAdapter>.Instance);
    }
}
