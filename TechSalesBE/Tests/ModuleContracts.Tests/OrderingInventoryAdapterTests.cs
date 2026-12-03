using Microsoft.Extensions.Logging.Abstractions;
using OrderingModule.Application.Ports;
using TechSalesBE.WebAPI.Integration;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class OrderingInventoryAdapterTests
{
    [Fact]
    public async Task MarkUnitsSoldAsync_throws_when_cancellation_is_requested()
    {
        OrderingInventoryAdapter adapter = CreateAdapter();
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            adapter.MarkUnitsSoldAsync(new List<OrderingProductSerial>(), cancellation.Token));
    }

    [Fact]
    public async Task MarkUnitsSoldAsync_completes_for_empty_list()
    {
        OrderingInventoryAdapter adapter = CreateAdapter();

        await adapter.MarkUnitsSoldAsync(new List<OrderingProductSerial>(), CancellationToken.None);
    }

    [Fact]
    public async Task MarkUnitsSoldAsync_completes_for_units_without_claiming_inventory_was_updated()
    {
        OrderingInventoryAdapter adapter = CreateAdapter();
        List<OrderingProductSerial> units = new List<OrderingProductSerial>
        {
            new OrderingProductSerial(Guid.NewGuid(), "SN-ORDER-1")
        };

        await adapter.MarkUnitsSoldAsync(units, CancellationToken.None);
    }

    private static OrderingInventoryAdapter CreateAdapter()
    {
        return new OrderingInventoryAdapter(NullLogger<OrderingInventoryAdapter>.Instance);
    }
}
