using CommonModule.BusinessExceptions;
using InventoryModule.Contracts;
using OrderingModule.Contracts;
using Xunit;

namespace ModuleContracts.Tests;

public sealed class AfterSaleSerialContractTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\0serial")]
    public async Task Provider_contracts_validate_serials_through_their_own_pipelines(string? serial)
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        await app.WithServiceAsync<IOrderSerialSales, bool>(async orders =>
        {
            BusinessException error = await Assert.ThrowsAsync<BusinessException>(() => orders.GetAsync(serial!, null));
            Assert.Equal("BAD_REQUEST", error.Code);
            return true;
        });
        await app.WithServiceAsync<ISerialUnitQuery, bool>(async inventory =>
        {
            BusinessException error = await Assert.ThrowsAsync<BusinessException>(() => inventory.GetAsync(serial!, null));
            Assert.Equal("BAD_REQUEST", error.Code);
            return true;
        });
    }

    [Fact]
    public async Task Provider_contracts_reject_empty_product_ids_and_overlong_serials()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        await app.WithServiceAsync<IOrderSerialSales, bool>(async orders =>
        {
            await Assert.ThrowsAsync<BusinessException>(() => orders.GetAsync("valid", Guid.Empty));
            await Assert.ThrowsAsync<BusinessException>(() => orders.GetAsync(new string('X', 101), null));
            return true;
        });
        await app.WithServiceAsync<ISerialUnitQuery, bool>(async inventory =>
        {
            await Assert.ThrowsAsync<BusinessException>(() => inventory.GetAsync("valid", Guid.Empty));
            await Assert.ThrowsAsync<BusinessException>(() => inventory.GetAsync(new string('X', 101), null));
            return true;
        });
    }

    [Fact]
    public async Task Provider_contracts_propagate_cancellation_instead_of_reporting_empty_results()
    {
        await using AfterSaleLookupTestApp app = await AfterSaleLookupTestApp.CreateAsync();
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await app.WithServiceAsync<IOrderSerialSales, bool>(async orders =>
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => orders.GetAsync("valid", null, cancellation.Token));
            return true;
        });
        await app.WithServiceAsync<ISerialUnitQuery, bool>(async inventory =>
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => inventory.GetAsync("valid", null, cancellation.Token));
            return true;
        });
    }
}
