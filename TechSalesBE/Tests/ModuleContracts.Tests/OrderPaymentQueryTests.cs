using CommonModule.BusinessExceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderingModule.Application.Repositories;
using OrderingModule.Contracts;
using OrderingModule.Domain.Entities;
using Xunit;
using OrderingRegistration = OrderingModule.Presentation.ModuleRegistration.ModuleRegistration;

namespace ModuleContracts.Tests;

public sealed class OrderPaymentQueryTests
{
    [Theory]
    [InlineData("PENDING", OrderPaymentState.Pending)]
    [InlineData("APPROVED", OrderPaymentState.Approved)]
    [InlineData("SHIPPING", OrderPaymentState.Shipping)]
    [InlineData("DELIVERED", OrderPaymentState.Delivered)]
    [InlineData("CANCELLED", OrderPaymentState.Cancelled)]
    public async Task Owned_order_returns_real_amount_and_independent_contract_state(string status, OrderPaymentState state)
    {
        Order order = OrderQueryRepositoryFake.Purchase(status, new List<string> { "PRIVATE-SERIAL" });
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake { StoredOrder = order };
        await using ServiceProvider provider = CreateProvider(repository);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IOrderPaymentQuery query = scope.ServiceProvider.GetRequiredService<IOrderPaymentQuery>();

        OrderPaymentQueryResult result = await query.CheckAsync(order.Id, order.UserId);

        Assert.Equal(OrderPaymentQueryStatus.Found, result.Status);
        OrderPaymentSnapshot snapshot = Assert.IsType<OrderPaymentSnapshot>(result.Order);
        Assert.Equal(order.Id, snapshot.Id);
        Assert.Equal(order.UserId, snapshot.CustomerId);
        Assert.Equal(420_000, snapshot.TotalAmount);
        Assert.Equal(state, snapshot.State);
        long? amount = await query.GetAmountAsync(order.Id);
        Assert.Equal(status == "CANCELLED" ? null : (long?)420_000, amount);
    }

    [Fact]
    public async Task Missing_and_foreign_orders_have_distinct_results_and_no_snapshot()
    {
        Order order = OrderQueryRepositoryFake.Purchase("DELIVERED");
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake { StoredOrder = order };
        await using ServiceProvider provider = CreateProvider(repository);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IOrderPaymentQuery query = scope.ServiceProvider.GetRequiredService<IOrderPaymentQuery>();

        OrderPaymentQueryResult missing = await query.CheckAsync(Guid.NewGuid(), order.UserId);
        OrderPaymentQueryResult foreign = await query.CheckAsync(order.Id, Guid.NewGuid());

        Assert.Equal(OrderPaymentQueryStatus.NotFound, missing.Status);
        Assert.Null(missing.Order);
        Assert.Equal(OrderPaymentQueryStatus.NotOwned, foreign.Status);
        Assert.Null(foreign.Order);
    }

    [Fact]
    public async Task Invalid_ids_are_rejected_before_repository_access()
    {
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake();
        await using ServiceProvider provider = CreateProvider(repository);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IOrderPaymentQuery query = scope.ServiceProvider.GetRequiredService<IOrderPaymentQuery>();

        BusinessException error = await Assert.ThrowsAsync<BusinessException>(
            () => query.CheckAsync(Guid.Empty, Guid.Empty));

        Assert.Equal(BusinessExceptionCode.BAD_REQUEST, error.Code);
        Assert.Contains("OrderId", error.Errors.Keys);
        Assert.Contains("CustomerId", error.Errors.Keys);
        Assert.Equal(0, repository.Reads);
    }

    [Fact]
    public async Task Persistence_failure_is_propagated_instead_of_becoming_not_found()
    {
        InvalidOperationException failure = new InvalidOperationException("database failure");
        OrderQueryRepositoryFake repository = new OrderQueryRepositoryFake { ReadFailure = failure };
        await using ServiceProvider provider = CreateProvider(repository);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IOrderPaymentQuery query = scope.ServiceProvider.GetRequiredService<IOrderPaymentQuery>();

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => query.CheckAsync(Guid.NewGuid(), Guid.NewGuid()));

        Assert.Same(failure, error);
    }

    private static ServiceProvider CreateProvider(OrderQueryRepositoryFake repository)
    {
        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ORDERING:DbConnectionString"] = "Host=unused;Database=unused" }).Build();
        OrderingRegistration.RegisterModule(services, configuration);
        services.AddSingleton<IOrderRepository>(repository);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
